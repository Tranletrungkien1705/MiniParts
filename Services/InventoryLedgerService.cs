using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;

namespace MiniParts.Services;

public sealed record StockApplyResult(
    Part Part,
    PartBinBalance BinBalance,
    StockMovement Movement,
    int WarehouseAvailableQty);

public sealed record ResolvedPrice(
    string PriceListCode,
    decimal ListPrice,
    decimal DiscountPct,
    decimal NetPrice);

public interface IInventoryLedgerService
{
    Task<string> NextSequenceAsync(string docType, DateTime? at = null, CancellationToken ct = default);
    Task EnsurePeriodOpenAsync(DateTime at, CancellationToken ct = default);
    Task EnsureWarehouseScopeAsync(string warehouseCode, bool requireApprove = false, decimal overrideAmount = 0m, CancellationToken ct = default);
    Task<string> ResolveLatestSkuAsync(string sku, CancellationToken ct = default);
    Task<ResolvedPrice> ResolveEffectivePriceAsync(string sku, string? dealerCode, int qty, string? priceListCode = null, CancellationToken ct = default);
    Task<int> GetWarehouseAvailableQtyAsync(string sku, string warehouseCode, CancellationToken ct = default);
    Task SyncPartTotalsFromBinsAsync(Part part, CancellationToken ct = default);
    Task EnsurePartSeededInBinAsync(Part part, string? preferredWarehouse = null, string? preferredBin = null, CancellationToken ct = default);
    Task<StockApplyResult> ApplyStockAsync(
        Part part,
        string warehouseCode,
        string? binCode,
        string lotNo,
        string stockCondition,
        int qtyDelta,
        int reservedDelta,
        string movementType,
        decimal unitCost,
        string refNo,
        string? note = null,
        bool bypassBinLock = false,
        CancellationToken ct = default);
    Task<InventoryJournalEntry> PostJournalAsync(
        string refType,
        string refNo,
        string debitAccount,
        string creditAccount,
        decimal amount,
        string description,
        DateTime? at = null,
        CancellationToken ct = default);
    Task<int> AllocateBackordersOnReceiptAsync(string sku, string warehouseCode, int newlyAvailableQty, string grnNo, CancellationToken ct = default);
}

public sealed class InventoryLedgerService(
    AppDbContext db,
    ITenantContext tenant,
    IActorContext actor) : IInventoryLedgerService
{
    public async Task<string> NextSequenceAsync(string docType, DateTime? at = null, CancellationToken ct = default)
    {
        var dt = at ?? DateTime.Now;
        var ym = dt.ToString("yyyyMM");
        var code = docType.Trim().ToUpperInvariant();
        var seq = await db.DocumentSequences.FirstOrDefaultAsync(
            s => s.OrgId == tenant.OrgId && s.DocType == code && s.PeriodYm == ym, ct);
        if (seq is null)
        {
            seq = new DocumentSequence { OrgId = tenant.OrgId, DocType = code, PeriodYm = ym, LastNumber = 0 };
            db.DocumentSequences.Add(seq);
        }
        seq.LastNumber += 1;
        await db.SaveChangesAsync(ct);
        return $"{code}-{ym}-{seq.LastNumber:D4}";
    }

    public async Task EnsurePeriodOpenAsync(DateTime at, CancellationToken ct = default)
    {
        var ym = at.ToString("yyyy-MM");
        var closed = await db.InventoryPeriods.AsNoTracking()
            .AnyAsync(p => p.OrgId == tenant.OrgId && p.PeriodYm == ym && p.IsClosed, ct);
        if (closed)
            throw new InvalidOperationException($"Kỳ kế toán kho {ym} đã KHÓA. Không được ghi/sửa chứng từ vào kỳ đã chốt.");
    }

    public async Task EnsureWarehouseScopeAsync(string warehouseCode, bool requireApprove = false, decimal overrideAmount = 0m, CancellationToken ct = default)
    {
        if (!actor.IsHttpRequest) return;
        if (actor.HasAnyRole("Admin", "SuperAdmin")) return;

        var email = (actor.ActorEmail ?? "").Trim();
        if (string.IsNullOrWhiteSpace(email))
            throw new UnauthorizedAccessException("Không xác định được tài khoản người dùng từ JWT.");

        var scopes = await db.UserWarehouseScopes.AsNoTracking()
            .Where(s => s.OrgId == tenant.OrgId && s.IsActive && s.UserEmail.ToLower() == email.ToLower())
            .ToListAsync(ct);

        if (scopes.Count == 0)
        {
            if (requireApprove)
                throw new UnauthorizedAccessException($"Tài khoản {email} chưa được phân quyền phê duyệt tại kho {warehouseCode} (MstUserMapInventory).");
            return;
        }

        var matched = scopes.FirstOrDefault(s =>
            s.WarehouseCode == "*" || string.Equals(s.WarehouseCode, warehouseCode, StringComparison.OrdinalIgnoreCase));
        if (matched is null)
            throw new UnauthorizedAccessException($"Tài khoản {email} không thuộc phạm vi tầm nhìn kho {warehouseCode} (MstUserMapInventory).");

        if (requireApprove && !matched.CanApprove)
            throw new UnauthorizedAccessException($"Tài khoản {email} không có quyền phê duyệt tại kho {warehouseCode}.");

        if (overrideAmount > 0 && matched.MaxOverrideAmount > 0 && overrideAmount > matched.MaxOverrideAmount)
            throw new UnauthorizedAccessException($"Giá trị vượt hạn mức phê duyệt của {email} ({overrideAmount:N0} > {matched.MaxOverrideAmount:N0} VNĐ).");
    }

    public async Task<string> ResolveLatestSkuAsync(string sku, CancellationToken ct = default)
    {
        var current = sku.Trim().ToUpperInvariant();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { current };
        for (int hop = 0; hop < 10; hop++)
        {
            var next = await db.PartSupersessions.AsNoTracking()
                .Where(s => s.OrgId == tenant.OrgId && s.OldSku == current && s.Direction == "OneWay")
                .OrderByDescending(s => s.EffectiveDate)
                .Select(s => s.NewSku)
                .FirstOrDefaultAsync(ct);
            if (string.IsNullOrWhiteSpace(next)) break;
            next = next.Trim().ToUpperInvariant();
            if (!visited.Add(next)) break;
            var exists = await db.Parts.AsNoTracking().AnyAsync(p => p.OrgId == tenant.OrgId && p.Sku == next, ct);
            if (!exists) break;
            current = next;
        }
        return current;
    }

    public async Task<ResolvedPrice> ResolveEffectivePriceAsync(
        string sku,
        string? dealerCode,
        int qty,
        string? priceListCode = null,
        CancellationToken ct = default)
    {
        var normSku = sku.Trim().ToUpperInvariant();
        var part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Sku == normSku, ct)
            ?? throw new InvalidOperationException($"Không tìm thấy phụ tùng {normSku}.");

        var now = DateTime.Now;
        Dealer? dealer = null;
        if (!string.IsNullOrWhiteSpace(dealerCode))
        {
            dealer = await db.Dealers.AsNoTracking()
                .FirstOrDefaultAsync(d => d.OrgId == tenant.OrgId && d.DealerCode == dealerCode.Trim(), ct);
        }

        // Determine active PriceList
        PriceList? pl = null;
        if (!string.IsNullOrWhiteSpace(priceListCode))
        {
            pl = await db.PriceLists.AsNoTracking()
                .FirstOrDefaultAsync(x => x.OrgId == tenant.OrgId && x.Code == priceListCode && x.IsActive, ct);
        }
        if (pl is null && dealer is not null)
        {
            var tierHint = dealer.DealerTier switch
            {
                "Tier1_3S" => "BG-DL-TIER1",
                "Tier2_Garage" => "BG-DL-TIER2",
                "Fleet_B2B" => "BG-FLEET",
                _ => "BG-DL-TIER1"
            };
            pl = await db.PriceLists.AsNoTracking()
                .Where(x => x.OrgId == tenant.OrgId && x.IsActive && x.ValidFrom <= now && (x.ValidTo == null || x.ValidTo >= now))
                .OrderByDescending(x => x.Code == tierHint)
                .ThenByDescending(x => x.Channel == "Dealer_B2B")
                .FirstOrDefaultAsync(ct);
        }

        if (pl is not null)
        {
            var item = await db.PriceListItems.AsNoTracking()
                .Where(i => i.OrgId == tenant.OrgId && i.PriceListCode == pl.Code && i.PartSku == normSku && i.MinQty <= Math.Max(1, qty))
                .OrderByDescending(i => i.MinQty)
                .FirstOrDefaultAsync(ct);
            if (item is not null && item.UnitPrice > 0)
            {
                var net = item.NetPrice > 0 ? item.NetPrice : Math.Round(item.UnitPrice * (1m - item.DiscountPct / 100m), 0);
                return new ResolvedPrice(pl.Code, item.UnitPrice, item.DiscountPct, net);
            }

            // Apply PriceList default discount on Part.Price
            var disc = pl.DiscountDefaultPct;
            var netDefault = Math.Round(part.Price * (1m - disc / 100m), 0);
            return new ResolvedPrice(pl.Code, part.Price, disc, netDefault);
        }

        return new ResolvedPrice("DEFAULT", part.Price, 0m, part.Price);
    }

    public async Task EnsurePartSeededInBinAsync(Part part, string? preferredWarehouse = null, string? preferredBin = null, CancellationToken ct = default)
    {
        var hasAny = await db.PartBinBalances
            .AnyAsync(b => b.OrgId == tenant.OrgId && b.PartSku == part.Sku && b.StockCondition == "Good", ct);
        if (hasAny) return;

        var wh = string.IsNullOrWhiteSpace(preferredWarehouse) ? (string.IsNullOrWhiteSpace(part.WarehouseCode) ? "KHO-PT01" : part.WarehouseCode) : preferredWarehouse;
        var bin = string.IsNullOrWhiteSpace(preferredBin) ? (string.IsNullOrWhiteSpace(part.LocationBin) ? "A1-01" : part.LocationBin) : preferredBin;
        db.PartBinBalances.Add(new PartBinBalance
        {
            OrgId = tenant.OrgId,
            PartSku = part.Sku,
            WarehouseCode = wh,
            BinCode = bin,
            LotNo = "DEFAULT",
            StockCondition = "Good",
            QtyOnHand = Math.Max(0, part.StockQty),
            QtyReserved = Math.Max(0, part.ReservedQty)
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> GetWarehouseAvailableQtyAsync(string sku, string warehouseCode, CancellationToken ct = default)
    {
        var normSku = sku.Trim().ToUpperInvariant();
        var bins = await db.PartBinBalances.AsNoTracking()
            .Where(b => b.OrgId == tenant.OrgId && b.PartSku == normSku && b.WarehouseCode == warehouseCode && b.StockCondition == "Good")
            .ToListAsync(ct);
        if (bins.Count > 0)
            return bins.Sum(b => Math.Max(0, b.QtyOnHand - b.QtyReserved));

        var part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Sku == normSku, ct);
        if (part is null) return 0;
        if (string.Equals(part.WarehouseCode, warehouseCode, StringComparison.OrdinalIgnoreCase))
            return Math.Max(0, part.StockQty - part.ReservedQty);
        return 0;
    }

    public async Task SyncPartTotalsFromBinsAsync(Part part, CancellationToken ct = default)
    {
        var goodBins = await db.PartBinBalances
            .Where(b => b.OrgId == tenant.OrgId && b.PartSku == part.Sku && b.StockCondition == "Good")
            .AsNoTracking()
            .ToListAsync(ct);
        if (goodBins.Count > 0)
        {
            part.StockQty = goodBins.Sum(b => b.QtyOnHand);
            part.ReservedQty = goodBins.Sum(b => b.QtyReserved);
            part.UpdatedAt = DateTime.Now;
        }
    }

    public async Task<StockApplyResult> ApplyStockAsync(
        Part part,
        string warehouseCode,
        string? binCode,
        string lotNo,
        string stockCondition,
        int qtyDelta,
        int reservedDelta,
        string movementType,
        decimal unitCost,
        string refNo,
        string? note = null,
        bool bypassBinLock = false,
        CancellationToken ct = default)
    {
        var now = DateTime.Now;
        await EnsurePeriodOpenAsync(now, ct);

        var wh = string.IsNullOrWhiteSpace(warehouseCode)
            ? (string.IsNullOrWhiteSpace(part.WarehouseCode) ? "KHO-PT01" : part.WarehouseCode)
            : warehouseCode.Trim();
        var targetBin = string.IsNullOrWhiteSpace(binCode)
            ? (string.IsNullOrWhiteSpace(part.LocationBin) ? "A1-01" : part.LocationBin)
            : binCode.Trim();
        var lot = string.IsNullOrWhiteSpace(lotNo) ? "DEFAULT" : lotNo.Trim();
        var cond = string.IsNullOrWhiteSpace(stockCondition) ? "Good" : stockCondition.Trim();

        // Check Bin Freeze (unless approving CycleCount which explicitly passes bypassBinLock=true)
        if (!bypassBinLock)
        {
            var binEntity = await db.WarehouseBins.AsNoTracking()
                .FirstOrDefaultAsync(b => b.OrgId == tenant.OrgId && b.WarehouseCode == wh && b.BinCode == targetBin, ct);
            if (binEntity is not null && binEntity.IsLocked)
                throw new InvalidOperationException($"Kệ Bin {wh}/{targetBin} đang bị KHÓA (Freeze kiểm kê/cách ly). Không thể nhập/xuất tồn.");
        }

        // Ensure existing part stock is represented in PartBinBalance before applying delta
        await EnsurePartSeededInBinAsync(part, part.WarehouseCode, part.LocationBin, ct);

        PartBinBalance? bal = null;
        if (qtyDelta < 0 || reservedDelta != 0)
        {
            // For outbound/reserve, pick specified bin first, then any Good bin in that warehouse with sufficient qty
            bal = await db.PartBinBalances.FirstOrDefaultAsync(b =>
                b.OrgId == tenant.OrgId && b.PartSku == part.Sku && b.WarehouseCode == wh
                && b.BinCode == targetBin && b.LotNo == lot && b.StockCondition == cond, ct);

            if (bal is null || (qtyDelta < 0 && bal.QtyOnHand + qtyDelta < 0))
            {
                bal = await db.PartBinBalances
                    .Where(b => b.OrgId == tenant.OrgId && b.PartSku == part.Sku && b.WarehouseCode == wh && b.StockCondition == cond)
                    .OrderByDescending(b => b.QtyOnHand)
                    .FirstOrDefaultAsync(ct) ?? bal;
            }
            // Fallback to any warehouse Good bin ONLY if the part had legacy single-warehouse stock
            if (bal is null && cond == "Good")
            {
                bal = await db.PartBinBalances
                    .Where(b => b.OrgId == tenant.OrgId && b.PartSku == part.Sku && b.StockCondition == "Good")
                    .OrderByDescending(b => b.QtyOnHand)
                    .FirstOrDefaultAsync(ct);
            }
        }
        else
        {
            bal = await db.PartBinBalances.FirstOrDefaultAsync(b =>
                b.OrgId == tenant.OrgId && b.PartSku == part.Sku && b.WarehouseCode == wh
                && b.BinCode == targetBin && b.LotNo == lot && b.StockCondition == cond, ct);
        }

        if (bal is null)
        {
            if (qtyDelta < 0)
                throw new InvalidOperationException($"Kho {wh} không có tồn khả dụng cho {part.Sku} (yêu cầu xuất {-qtyDelta}).");
            bal = new PartBinBalance
            {
                OrgId = tenant.OrgId,
                PartSku = part.Sku,
                WarehouseCode = wh,
                BinCode = targetBin,
                LotNo = lot,
                StockCondition = cond,
                QtyOnHand = 0,
                QtyReserved = 0
            };
            db.PartBinBalances.Add(bal);
        }

        var nextOnHand = bal.QtyOnHand + qtyDelta;
        var nextReserved = Math.Max(0, bal.QtyReserved + reservedDelta);

        if (nextOnHand < 0)
            throw new InvalidOperationException($"Không đủ tồn kho tại {bal.WarehouseCode}/{bal.BinCode} cho {part.Sku} (hiện có {bal.QtyOnHand}, cần xuất {-qtyDelta}).");
        if (qtyDelta < 0 && reservedDelta == 0 && nextOnHand < nextReserved)
            throw new InvalidOperationException($"Không thể xuất vượt tồn khả dụng (đang giữ chỗ {nextReserved}, tồn sau xuất {nextOnHand}) cho {part.Sku}.");
        if (reservedDelta > 0 && nextReserved > nextOnHand)
            throw new InvalidOperationException($"Không đủ tồn khả dụng để giữ chỗ cho {part.Sku} (tồn {nextOnHand}, giữ chỗ yêu cầu {nextReserved}).");

        bal.QtyOnHand = nextOnHand;
        bal.QtyReserved = nextReserved;

        await db.SaveChangesAsync(ct);
        await SyncPartTotalsFromBinsAsync(part, ct);
        part.LastMovedAt = now;

        var mv = new StockMovement
        {
            OrgId = tenant.OrgId,
            Sku = part.Sku,
            PartName = part.Name,
            MovementType = movementType,
            Qty = qtyDelta,
            BalanceAfter = part.StockQty,
            UnitCost = unitCost > 0 ? unitCost : part.CostPrice,
            RefNo = refNo,
            WarehouseCode = bal.WarehouseCode,
            BinCode = bal.BinCode,
            Note = note,
            CreatedBy = actor.ActorId,
            At = now
        };
        db.StockMovements.Add(mv);
        await db.SaveChangesAsync(ct);

        var whAvail = await GetWarehouseAvailableQtyAsync(part.Sku, bal.WarehouseCode, ct);
        return new StockApplyResult(part, bal, mv, whAvail);
    }

    public async Task<InventoryJournalEntry> PostJournalAsync(
        string refType,
        string refNo,
        string debitAccount,
        string creditAccount,
        decimal amount,
        string description,
        DateTime? at = null,
        CancellationToken ct = default)
    {
        var dt = at ?? DateTime.Now;
        var jNo = await NextSequenceAsync("JRN", dt, ct);
        var entry = new InventoryJournalEntry
        {
            OrgId = tenant.OrgId,
            JournalNo = jNo,
            PeriodYm = dt.ToString("yyyy-MM"),
            RefType = refType,
            RefNo = refNo,
            DebitAccount = debitAccount,
            CreditAccount = creditAccount,
            Amount = Math.Round(Math.Abs(amount), 0),
            Description = description,
            PostedBy = actor.ActorId,
            PostedAt = dt
        };
        db.InventoryJournalEntries.Add(entry);
        await db.SaveChangesAsync(ct);
        return entry;
    }

    public async Task<int> AllocateBackordersOnReceiptAsync(string sku, string warehouseCode, int newlyAvailableQty, string grnNo, CancellationToken ct = default)
    {
        if (newlyAvailableQty <= 0) return 0;
        var normSku = sku.Trim().ToUpperInvariant();
        var openBos = await db.BackorderAllocations
            .Where(b => b.OrgId == tenant.OrgId && b.PartSku == normSku && (b.Status == "Open" || b.Status == "PartiallyAllocated"))
            .OrderBy(b => b.PriorityRank) // 1=VOR, 2=Warranty, 3=Campaign, 4=Stock
            .ThenBy(b => b.CreatedAt)
            .ToListAsync(ct);

        int remaining = newlyAvailableQty;
        int totalAllocated = 0;
        foreach (var bo in openBos)
        {
            if (remaining <= 0) break;
            var alloc = Math.Min(remaining, bo.RemainingQty);
            if (alloc <= 0) continue;
            bo.AllocatedQty += alloc;
            bo.RemainingQty -= alloc;
            bo.AllocatedByGrnNo = grnNo;
            bo.Status = bo.RemainingQty <= 0 ? "Fulfilled" : "PartiallyAllocated";
            if (bo.RemainingQty <= 0) bo.FulfilledAt = DateTime.Now;
            remaining -= alloc;
            totalAllocated += alloc;

            // Update corresponding B2B Order Line
            var order = await db.Orders.FirstOrDefaultAsync(o => o.OrgId == tenant.OrgId && o.OrderNo == bo.OrderNo, ct);
            if (order is not null)
            {
                var oLine = await db.OrderLines.FirstOrDefaultAsync(l => l.OrgId == tenant.OrgId && l.OrderId == order.Id && l.Sku == normSku, ct);
                if (oLine is not null)
                {
                    oLine.AllocatedQty += alloc;
                    oLine.BackorderQty = Math.Max(0, oLine.BackorderQty - alloc);
                }
            }
        }
        if (totalAllocated > 0) await db.SaveChangesAsync(ct);
        return totalAllocated;
    }
}
