using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;

namespace MiniParts.Services;

public record UpsertPriceListDto(string Code, string Name, string Channel = "Dealer_B2B", decimal DiscountDefaultPct = 0, bool IsActive = true);
public record UpsertPriceListItemDto(string PriceListCode, string PartSku, int MinQty = 1, decimal UnitPrice = 0, decimal DiscountPct = 0);
public record UpsertVehicleModelDto(string Brand, string ModelName, int YearFrom = 2020, int YearTo = 2026, string EngineCode = "", string FuelType = "ICE", string VinPrefix = "");
public record UpsertFitmentDto(string PartSku, long VehicleModelId, string PositionNote = "", int QtyPerVehicle = 1);
public record UpsertSupersessionDto(string OldSku, string NewSku, string Direction = "OneWay", string Reason = "");
public record UpsertUnitDto(string Code, string Name, string? BaseUnitCode = null, int ConversionFactor = 1, string? Description = null);
public record UpsertReasonDto(string Code, string Name, string AccountCode = "632", bool RequiresApproval = true, decimal MaxAutoValue = 2_000_000m);
public record UpsertCarrierDto(string Code, string Name, string? TrackingUrlTemplate = null, string? ContactPhone = null, bool CodSupported = true, int AvgTransitDays = 2);

public record BinTransferDto(string PartSku, string WarehouseCode, string FromBinCode, string ToBinCode, int Qty, string LotNo = "DEFAULT", string StockCondition = "Good", string? Reason = null, string? ExecutedBy = null);
public record CreateGrnFromPoDto(string PoNo, string? InvoiceNo = null, decimal? InvoiceAmount = null, string? InspectedBy = null, string? Note = null);
public record IqcLineDto(string Sku, int AcceptedQty, int RejectedQty, string TargetBinCode = "A1-01", string? LotNo = null, string? IqcNote = null);
public record IqcInspectDto(List<IqcLineDto> Lines, string? InspectedBy = null);
public record ThreeWayMatchDto(string InvoiceNo, decimal InvoiceAmount);
public record AddCoreReturnDto(string ReqNo, string RoNo, string Sku, string TechnicianName, int Qty = 1, string CoreBinCode = "X1-01", decimal? CoreValue = null, string? WarrantyClaimNo = null, string? Note = null);
public record TransitionCoreDto(string Action, string? WarrantyClaimNo = null, string? Note = null);
public record OverrideCreditDto(string Reason, bool ConfirmImmediately = true);
public record SalesReturnLineDto(string Sku, int Qty, string Condition = "Good");
public record CreateSalesReturnDto(string OrderNo, string Reason, List<SalesReturnLineDto> Lines, string? CreatedBy = null);
public record IssueTt78InvoiceDto(
    string DocType = "order",
    string? DocNo = null,
    long? SalesInvoiceId = null,
    long? B2BOrderId = null,
    string? BuyerName = null,
    string? BuyerTaxCode = null,
    string? BuyerAddress = null);

public interface IWave2SupplyService
{
    // Extended Masters
    Task<object> ListPriceListsAsync(string? q = null);
    Task<object> UpsertPriceListAsync(UpsertPriceListDto dto);
    Task<object> UpsertPriceListItemAsync(UpsertPriceListItemDto dto);
    Task<bool> DeletePriceListAsync(long id);

    Task<object> ListFitmentAndSupersessionAsync(string? q = null);
    Task<object> UpsertVehicleModelAsync(UpsertVehicleModelDto dto);
    Task<object> UpsertFitmentAsync(UpsertFitmentDto dto);
    Task<object> UpsertSupersessionAsync(UpsertSupersessionDto dto);
    Task<object> TraceSupersessionChainAsync(string sku);

    Task<object> ListReferenceConfigAsync();
    Task<object> UpsertUnitAsync(UpsertUnitDto dto);
    Task<object> UpsertReasonAsync(UpsertReasonDto dto);
    Task<object> UpsertCarrierAsync(UpsertCarrierDto dto);

    // Bin & Lot Inventory
    Task<object> ListBinLotInventoryAsync(string? warehouseCode = null, string? condition = null, string? q = null);
    Task<object> ExecuteBinTransferAsync(BinTransferDto dto);
    Task<object?> RechargeBatteryLotAsync(long lotId);

    // ABC-XYZ + ADU/SafetyStock/ROP + Purchase Requisition
    Task<object> RecalculateAbcXyzRopAsync(int windowDays = 90, decimal zScore = 1.65m);
    Task<object> ListPurchaseRequisitionsAsync(string? status = null);
    Task<object> CreatePrFromRopAsync(string? supplierCode = null, string? requestedBy = null);
    Task<object?> ApprovePurchaseRequisitionAsync(string prNo, string? approvedBy = null);
    Task<object?> ConvertPrToPoAsync(string prNo);

    // GRN + IQC + Putaway + 3-Way Match
    Task<object> ListGrnsAsync(string? status = null);
    Task<object?> GetGrnAsync(string grnNo);
    Task<object> CreateGrnFromPoAsync(CreateGrnFromPoDto dto);
    Task<object?> InspectGrnIqcAsync(string grnNo, IqcInspectDto dto);
    Task<object?> PostPutawayGrnAsync(string grnNo);
    Task<object?> VerifyThreeWayMatchAsync(string grnNo, ThreeWayMatchDto dto);

    // Core Return (Warranty / Old Core Tracking)
    Task<object> ListCoreReturnsAsync(string? status = null);
    Task<object> AddCoreReturnAsync(AddCoreReturnDto dto);
    Task<object?> TransitionCoreReturnAsync(string coreNo, TransitionCoreDto dto);

    // B2B Credit Override + Sales Return (RMA) + TT78 XML
    Task<object?> OverrideOrderCreditAsync(string orderNo, OverrideCreditDto dto);
    Task<object> ListSalesReturnsAsync(string? status = null);
    Task<object> CreateSalesReturnAsync(CreateSalesReturnDto dto);
    Task<object?> ProcessSalesReturnAsync(string rmaNo, string action);
    Task<object?> PreviewTt78XmlAsync(string docType, string docNo);
    Task<object> ListIssuedTt78InvoicesAsync(string? status = null, int take = 100);
    Task<object> IssueTt78InvoiceAsync(IssueTt78InvoiceDto dto);

    // Enhanced & Wave 3 BI Reports (6 Blueprint BI Reports)
    Task<object> ReportAbcXyzMatrixAsync(string? warehouse = null);
    Task<object> ReportFillRateBackorderAsync();
    Task<object> ReportNxtTt200Async(string? warehouse = null, int days = 30);
    Task<object> ReportB2BRevenueArAsync();
    Task<object> ReportVendorWorkshopAsync();
}

public sealed class Wave2SupplyService(
    AppDbContext db,
    ITenantContext tenant,
    ISupplyChainService sc,
    IActorContext? actor = null,
    IInventoryLedgerService? ledger = null) : IWave2SupplyService
{
    private Guid Org => tenant.OrgId;
    private readonly IActorContext _actor = actor ?? new ActorContext();
    private readonly IInventoryLedgerService _ledger = ledger ?? new InventoryLedgerService(db, tenant, actor ?? new ActorContext());

    // ===== 1. EXTENDED MASTERS =====
    public async Task<object> ListPriceListsAsync(string? q = null)
    {
        var pls = await db.PriceLists.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.Code).ToListAsync();
        var items = await db.PriceListItems.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.PriceListCode).ThenBy(x => x.PartSku).ToListAsync();
        var parts = await db.Parts.AsNoTracking().Where(p => p.OrgId == Org).ToDictionaryAsync(p => p.Sku, StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            items = items.Where(i => i.PriceListCode.ToLowerInvariant().Contains(k) || i.PartSku.ToLowerInvariant().Contains(k)).ToList();
        }

        return new
        {
            priceLists = pls,
            items = items.Select(i =>
            {
                parts.TryGetValue(i.PartSku, out var p);
                var cost = p?.CostPrice ?? 0m;
                return new
                {
                    i.Id, i.PriceListCode, i.PartSku, partName = p?.Name ?? i.PartSku,
                    i.MinQty, i.UnitPrice, i.DiscountPct, i.NetPrice, costPrice = cost,
                    belowCostWarning = cost > 0 && i.NetPrice < cost
                };
            })
        };
    }

    public async Task<object> UpsertPriceListAsync(UpsertPriceListDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Cần mã bảng giá và tên bảng giá.");
        var pl = await db.PriceLists.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (pl is null)
        {
            pl = new PriceList { OrgId = Org, Code = code, Name = dto.Name.Trim(), Channel = dto.Channel, DiscountDefaultPct = Math.Clamp(dto.DiscountDefaultPct, 0, 80), IsActive = dto.IsActive };
            db.PriceLists.Add(pl);
        }
        else
        {
            pl.Name = dto.Name.Trim();
            pl.Channel = dto.Channel;
            pl.DiscountDefaultPct = Math.Clamp(dto.DiscountDefaultPct, 0, 80);
            pl.IsActive = dto.IsActive;
        }
        await db.SaveChangesAsync();
        return pl;
    }

    public async Task<object> UpsertPriceListItemAsync(UpsertPriceListItemDto dto)
    {
        var plCode = dto.PriceListCode.Trim().ToUpperInvariant();
        var sku = dto.PartSku.Trim().ToUpperInvariant();
        var part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == Org && p.Sku == sku)
            ?? throw new InvalidOperationException($"Không tìm thấy SKU {sku}.");
        var unitPrice = dto.UnitPrice > 0 ? dto.UnitPrice : part.Price;
        var net = Math.Round(unitPrice * (1m - Math.Clamp(dto.DiscountPct, 0, 90) / 100m), 0);
        var item = await db.PriceListItems.FirstOrDefaultAsync(x => x.OrgId == Org && x.PriceListCode == plCode && x.PartSku == sku && x.MinQty == Math.Max(1, dto.MinQty));
        if (item is null)
        {
            item = new PriceListItem { OrgId = Org, PriceListCode = plCode, PartSku = sku, MinQty = Math.Max(1, dto.MinQty), UnitPrice = unitPrice, DiscountPct = dto.DiscountPct, NetPrice = net };
            db.PriceListItems.Add(item);
        }
        else
        {
            item.UnitPrice = unitPrice;
            item.DiscountPct = dto.DiscountPct;
            item.NetPrice = net;
        }
        await db.SaveChangesAsync();
        return new { item.Id, item.PriceListCode, item.PartSku, item.NetPrice, belowCostWarning = net < part.CostPrice };
    }

    public async Task<bool> DeletePriceListAsync(long id)
    {
        var pl = await db.PriceLists.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (pl is null) return false;
        db.PriceLists.Remove(pl);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<object> ListFitmentAndSupersessionAsync(string? q = null)
    {
        var models = await db.VehicleModels.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.Brand).ThenBy(x => x.ModelName).ToListAsync();
        var fitments = await db.PartFitments.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.PartSku).ToListAsync();
        var supersessions = await db.PartSupersessions.AsNoTracking().Where(x => x.OrgId == Org).OrderByDescending(x => x.EffectiveDate).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            fitments = fitments.Where(f => f.PartSku.ToLowerInvariant().Contains(k) || f.ModelLabel.ToLowerInvariant().Contains(k)).ToList();
            supersessions = supersessions.Where(s => s.OldSku.ToLowerInvariant().Contains(k) || s.NewSku.ToLowerInvariant().Contains(k)).ToList();
        }
        return new { vehicleModels = models, fitments, supersessions };
    }

    public async Task<object> UpsertVehicleModelAsync(UpsertVehicleModelDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Brand) || string.IsNullOrWhiteSpace(dto.ModelName))
            throw new InvalidOperationException("Cần Hãng xe và Tên dòng xe.");
        var vm = new VehicleModel
        {
            OrgId = Org, Brand = dto.Brand.Trim(), ModelName = dto.ModelName.Trim(),
            YearFrom = dto.YearFrom, YearTo = dto.YearTo, EngineCode = dto.EngineCode.Trim(),
            FuelType = dto.FuelType, VinPrefix = dto.VinPrefix.Trim().ToUpperInvariant()
        };
        db.VehicleModels.Add(vm);
        await db.SaveChangesAsync();
        return vm;
    }

    public async Task<object> UpsertFitmentAsync(UpsertFitmentDto dto)
    {
        var sku = dto.PartSku.Trim().ToUpperInvariant();
        var vm = await db.VehicleModels.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == dto.VehicleModelId)
            ?? throw new InvalidOperationException("Không tìm thấy dòng xe.");
        var f = new PartFitment
        {
            OrgId = Org, PartSku = sku, VehicleModelId = vm.Id,
            ModelLabel = $"{vm.Brand} {vm.ModelName} ({vm.YearFrom}-{vm.YearTo})",
            PositionNote = dto.PositionNote.Trim(), QtyPerVehicle = Math.Max(1, dto.QtyPerVehicle)
        };
        db.PartFitments.Add(f);
        await db.SaveChangesAsync();
        return f;
    }

    public async Task<object> UpsertSupersessionAsync(UpsertSupersessionDto dto)
    {
        var oldSku = dto.OldSku.Trim().ToUpperInvariant();
        var newSku = dto.NewSku.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(oldSku) || string.IsNullOrWhiteSpace(newSku) || oldSku == newSku)
            throw new InvalidOperationException("Mã cũ và mã thay thế mới phải hợp lệ và khác nhau.");
        // P1: Kiểm tra tồn tại mã mới & chặn vòng lặp chu trình
        var newExists = await db.Parts.AsNoTracking().AnyAsync(p => p.OrgId == Org && p.Sku == newSku);
        if (!newExists)
            throw new InvalidOperationException($"Mã thay thế mới {newSku} không tồn tại trong danh mục phụ tùng.");
        var dup = await db.PartSupersessions.AsNoTracking().AnyAsync(s => s.OrgId == Org && s.OldSku == oldSku && s.NewSku == newSku);
        if (dup)
            throw new InvalidOperationException($"Liên kết thay thế {oldSku} → {newSku} đã tồn tại.");
        var probe = newSku;
        for (int i = 0; i < 12; i++)
        {
            var next = await db.PartSupersessions.AsNoTracking().Where(s => s.OrgId == Org && s.OldSku == probe).Select(s => s.NewSku).FirstOrDefaultAsync();
            if (string.IsNullOrWhiteSpace(next)) break;
            if (string.Equals(next, oldSku, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Không thể lưu {oldSku} → {newSku} vì tạo vòng lặp thay thế (cycle).");
            probe = next;
        }

        var sup = new PartSupersession { OrgId = Org, OldSku = oldSku, NewSku = newSku, Direction = dto.Direction, EffectiveDate = DateTime.Now, Reason = dto.Reason.Trim() };
        db.PartSupersessions.Add(sup);
        var oldPart = await db.Parts.FirstOrDefaultAsync(p => p.OrgId == Org && p.Sku == oldSku);
        if (oldPart != null) oldPart.SupersededBySku = newSku;
        await db.SaveChangesAsync();
        return sup;
    }

    public async Task<object> TraceSupersessionChainAsync(string sku)
    {
        var start = sku.Trim().ToUpperInvariant();
        var allRules = await db.PartSupersessions.AsNoTracking().Where(x => x.OrgId == Org).ToListAsync();
        var parts = await db.Parts.AsNoTracking().Where(p => p.OrgId == Org).ToDictionaryAsync(p => p.Sku, StringComparer.OrdinalIgnoreCase);

        // Walk forward from start through PartSupersessions + Part.SupersededBySku (cycle-safe)
        var chain = new List<string> { start };
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { start };
        var cur = start;
        for (int hop = 0; hop < 10; hop++)
        {
            var nextRule = allRules.FirstOrDefault(r => string.Equals(r.OldSku, cur, StringComparison.OrdinalIgnoreCase));
            var nextSku = nextRule?.NewSku;
            if (string.IsNullOrWhiteSpace(nextSku) && parts.TryGetValue(cur, out var p) && !string.IsNullOrWhiteSpace(p.SupersededBySku))
                nextSku = p.SupersededBySku;
            if (string.IsNullOrWhiteSpace(nextSku) || !visited.Add(nextSku)) break;
            chain.Add(nextSku);
            cur = nextSku;
        }

        // Also check predecessors pointing to start
        var predecessors = allRules.Where(r => string.Equals(r.NewSku, start, StringComparison.OrdinalIgnoreCase)).Select(r => r.OldSku).Distinct().ToList();
        var resolvedSku = chain[^1];
        parts.TryGetValue(resolvedSku, out var resolvedPart);
        var resolvedAvailable = resolvedPart != null ? Math.Max(0, resolvedPart.StockQty - resolvedPart.ReservedQty) : 0;

        return new
        {
            inputSku = start,
            isSuperseded = chain.Count > 1,
            latestSku = resolvedSku,
            latestName = resolvedPart?.Name ?? resolvedSku,
            latestAvailableQty = resolvedAvailable,
            latestPrice = resolvedPart?.Price ?? 0m,
            chain,
            predecessors
        };
    }

    public async Task<object> ListReferenceConfigAsync()
    {
        var units = await db.UnitMasters.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.Code).ToListAsync();
        var reasons = await db.AdjustmentReasons.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.Code).ToListAsync();
        var carriers = await db.CarrierMasters.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.Code).ToListAsync();
        return new { units, reasons, carriers };
    }

    public async Task<object> UpsertUnitAsync(UpsertUnitDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var item = await db.UnitMasters.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (item is null)
        {
            item = new UnitMaster { OrgId = Org, Code = code, Name = dto.Name.Trim(), BaseUnitCode = dto.BaseUnitCode?.Trim().ToUpperInvariant(), ConversionFactor = Math.Max(1, dto.ConversionFactor), Description = dto.Description?.Trim() };
            db.UnitMasters.Add(item);
        }
        else
        {
            item.Name = dto.Name.Trim();
            item.BaseUnitCode = dto.BaseUnitCode?.Trim().ToUpperInvariant();
            item.ConversionFactor = Math.Max(1, dto.ConversionFactor);
            item.Description = dto.Description?.Trim();
        }
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<object> UpsertReasonAsync(UpsertReasonDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var item = await db.AdjustmentReasons.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (item is null)
        {
            item = new AdjustmentReason { OrgId = Org, Code = code, Name = dto.Name.Trim(), AccountCode = dto.AccountCode.Trim(), RequiresApproval = dto.RequiresApproval, MaxAutoValue = dto.MaxAutoValue };
            db.AdjustmentReasons.Add(item);
        }
        else
        {
            item.Name = dto.Name.Trim();
            item.AccountCode = dto.AccountCode.Trim();
            item.RequiresApproval = dto.RequiresApproval;
            item.MaxAutoValue = dto.MaxAutoValue;
        }
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<object> UpsertCarrierAsync(UpsertCarrierDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();
        var item = await db.CarrierMasters.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (item is null)
        {
            item = new CarrierMaster { OrgId = Org, Code = code, Name = dto.Name.Trim(), TrackingUrlTemplate = dto.TrackingUrlTemplate?.Trim(), ContactPhone = dto.ContactPhone?.Trim(), CodSupported = dto.CodSupported, AvgTransitDays = Math.Max(1, dto.AvgTransitDays) };
            db.CarrierMasters.Add(item);
        }
        else
        {
            item.Name = dto.Name.Trim();
            item.TrackingUrlTemplate = dto.TrackingUrlTemplate?.Trim();
            item.ContactPhone = dto.ContactPhone?.Trim();
            item.CodSupported = dto.CodSupported;
            item.AvgTransitDays = Math.Max(1, dto.AvgTransitDays);
        }
        await db.SaveChangesAsync();
        return item;
    }

    // ===== 2. BIN / LOT INVENTORY & BATTERY RECHARGE SLA =====
    public async Task<object> ListBinLotInventoryAsync(string? warehouseCode = null, string? condition = null, string? q = null)
    {
        var balQ = db.PartBinBalances.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(warehouseCode))
            balQ = balQ.Where(x => x.WarehouseCode == warehouseCode.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(condition))
            balQ = balQ.Where(x => x.StockCondition == condition.Trim());

        var balances = await balQ.AsNoTracking().OrderBy(x => x.WarehouseCode).ThenBy(x => x.BinCode).ThenBy(x => x.PartSku).ToListAsync();
        var parts = await db.Parts.AsNoTracking().Where(p => p.OrgId == Org).ToDictionaryAsync(p => p.Sku, StringComparer.OrdinalIgnoreCase);
        var lots = await db.PartLots.AsNoTracking().Where(x => x.OrgId == Org).OrderBy(x => x.ExpiryDate ?? DateTime.MaxValue).ToListAsync();
        var binTransfers = await db.BinTransfers.AsNoTracking().Where(x => x.OrgId == Org).OrderByDescending(x => x.Id).Take(60).ToListAsync();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLowerInvariant();
            balances = balances.Where(b => b.PartSku.ToLowerInvariant().Contains(k) || b.BinCode.ToLowerInvariant().Contains(k) || b.LotNo.ToLowerInvariant().Contains(k)).ToList();
        }

        var now = DateTime.Now;
        var lotRows = lots.Select(l =>
        {
            var daysSinceCharge = l.LastChargeDate.HasValue ? (int)(now - l.LastChargeDate.Value).TotalDays : 0;
            var rechargeAlert = l.LastChargeDate.HasValue && daysSinceCharge >= 60;
            var expDays = l.ExpiryDate.HasValue ? (int)(l.ExpiryDate.Value - now).TotalDays : 9999;
            return new
            {
                l.Id, l.PartSku, partName = parts.TryGetValue(l.PartSku, out var p) ? p.Name : l.PartSku,
                l.LotNo, l.ManufacturedDate, l.ExpiryDate, l.LastChargeDate, l.SupplierCode, l.GrnNo,
                daysSinceCharge, rechargeAlert, daysToExpiry = l.ExpiryDate.HasValue ? expDays : (int?)null,
                status = rechargeAlert ? "RechargeDue" : l.Status
            };
        }).ToList();

        return new
        {
            balances = balances.Select(b =>
            {
                parts.TryGetValue(b.PartSku, out var p);
                return new
                {
                    b.Id, b.PartSku, partName = p?.Name ?? b.PartSku, unit = p?.Unit ?? "Cái",
                    b.WarehouseCode, b.BinCode, b.LotNo, b.StockCondition, b.QtyOnHand, b.QtyReserved,
                    qtyAvailable = Math.Max(0, b.QtyOnHand - b.QtyReserved),
                    costValue = b.QtyOnHand * (p?.CostPrice ?? 0m), b.LastCountedAt
                };
            }),
            lots = lotRows,
            rechargeDueCount = lotRows.Count(x => x.rechargeAlert),
            quarantineUnits = balances.Where(b => b.StockCondition == "Quarantine").Sum(b => b.QtyOnHand),
            recentBinTransfers = binTransfers
        };
    }

    public async Task<object> ExecuteBinTransferAsync(BinTransferDto dto)
    {
        if (dto.Qty <= 0) throw new InvalidOperationException("Số lượng chuyển kệ phải > 0.");
        var sku = dto.PartSku.Trim().ToUpperInvariant();
        var wh = dto.WarehouseCode.Trim().ToUpperInvariant();
        var fromBin = dto.FromBinCode.Trim().ToUpperInvariant();
        var toBin = dto.ToBinCode.Trim().ToUpperInvariant();
        var lot = string.IsNullOrWhiteSpace(dto.LotNo) ? "DEFAULT" : dto.LotNo.Trim().ToUpperInvariant();
        if (fromBin == toBin && dto.StockCondition == "Good")
            throw new InvalidOperationException("Kệ nguồn và kệ đích phải khác nhau.");

        await using var tx = await db.Database.BeginTransactionAsync();
        var src = await db.PartBinBalances.FirstOrDefaultAsync(x => x.OrgId == Org && x.PartSku == sku && x.WarehouseCode == wh && x.BinCode == fromBin && x.LotNo == lot)
            ?? throw new InvalidOperationException($"Không tìm thấy tồn kho {sku} tại kệ {fromBin} (Lô {lot}).");
        var avail = src.QtyOnHand - src.QtyReserved;
        if (avail < dto.Qty)
            throw new InvalidOperationException($"Tồn khả dụng tại kệ {fromBin} không đủ ({avail} < {dto.Qty}).");

        var targetBin = await db.WarehouseBins.AsNoTracking().FirstOrDefaultAsync(b => b.OrgId == Org && b.WarehouseCode == wh && b.BinCode == toBin);
        if (targetBin is { IsLocked: true })
            throw new InvalidOperationException($"Kệ đích {toBin} đang bị khóa kiểm kê.");

        src.QtyOnHand -= dto.Qty;
        var dstCond = targetBin?.BinType == "Quarantine" ? "Quarantine" : dto.StockCondition;
        var dst = await db.PartBinBalances.FirstOrDefaultAsync(x => x.OrgId == Org && x.PartSku == sku && x.WarehouseCode == wh && x.BinCode == toBin && x.LotNo == lot && x.StockCondition == dstCond);
        if (dst is null)
        {
            dst = new PartBinBalance { OrgId = Org, PartSku = sku, WarehouseCode = wh, BinCode = toBin, LotNo = lot, StockCondition = dstCond, QtyOnHand = dto.Qty, QtyReserved = 0, LastCountedAt = DateTime.Now };
            db.PartBinBalances.Add(dst);
        }
        else
        {
            dst.QtyOnHand += dto.Qty;
        }

        // Update part's primary display LocationBin if entire stock moved
        var part = await db.Parts.FirstOrDefaultAsync(p => p.OrgId == Org && p.Sku == sku);
        if (part != null && dstCond == "Good" && src.QtyOnHand == 0) part.LocationBin = toBin;

        var trNo = "BIN-" + DateTime.Now.ToString("yyMMddHHmmss");
        var bt = new BinTransfer
        {
            OrgId = Org, TransferNo = trNo, PartSku = sku, WarehouseCode = wh,
            FromBinCode = fromBin, ToBinCode = toBin, LotNo = lot, StockCondition = dstCond,
            Qty = dto.Qty, Reason = dto.Reason?.Trim() ?? "Điều chuyển tối ưu vị trí kệ",
            ExecutedBy = string.IsNullOrWhiteSpace(dto.ExecutedBy) ? "Thủ kho PT" : dto.ExecutedBy.Trim()
        };
        db.BinTransfers.Add(bt);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { bt.TransferNo, bt.PartSku, bt.FromBinCode, bt.ToBinCode, bt.Qty, dstCondition = dstCond };
    }

    public async Task<object?> RechargeBatteryLotAsync(long lotId)
    {
        var lot = await db.PartLots.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == lotId);
        if (lot is null) return null;
        lot.LastChargeDate = DateTime.Now;
        lot.Status = "Active";
        await db.SaveChangesAsync();
        return new { lot.Id, lot.PartSku, lot.LotNo, lot.LastChargeDate, lot.Status };
    }

    // ===== 3. DYNAMIC ABC-XYZ + ADU / SAFETY STOCK / ROP + PURCHASE REQUISITIONS =====
    private static readonly HashSet<string> DemandOutboundTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "OUT", "RO_ISSUE", "B2B_OUT", "STOCK_OUT", "ORDER_OUT", "WORKSHOP_OUT", "STOCK_OUT_ORDER"
    };

    public async Task<object> RecalculateAbcXyzRopAsync(int windowDays = 90, decimal zScore = 1.65m)
    {
        var effectiveWindowDays = Math.Clamp(windowDays, 7, 365);
        var effectiveZ = zScore > 0m ? zScore : 1.65m;
        var windowEnd = DateTime.Now;
        var windowStart = windowEnd.AddDays(-effectiveWindowDays);
        var weekCount = Math.Max(1, (int)Math.Ceiling(effectiveWindowDays / 7.0));

        var parts = await db.Parts.Where(p => p.OrgId == Org).ToListAsync();
        var rawMoves = await db.StockMovements.AsNoTracking()
            .Where(m => m.OrgId == Org && m.Qty < 0 && m.At >= windowStart && m.At <= windowEnd)
            .ToListAsync();

        // Chỉ tính các giao dịch xuất tiêu thụ nhu cầu thật (loại chuyển kho nội bộ, điều chỉnh kiểm kê, IQC)
        var demandMoves = rawMoves
            .Where(m => DemandOutboundTypes.Contains(m.MovementType))
            .ToList();

        var outBySku = demandMoves
            .GroupBy(m => m.Sku, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var ranked = parts.Select(p =>
        {
            var skuMoves = outBySku.TryGetValue(p.Sku, out var list) ? list : [];
            var totalOutbound = skuMoves.Sum(x => Math.Abs(x.Qty));
            var cogsValue = totalOutbound * p.CostPrice;
            var adu = totalOutbound > 0 ? Math.Round((decimal)totalOutbound / effectiveWindowDays, 4) : 0m;

            var weeklyDemand = new double[weekCount];
            foreach (var mv in skuMoves)
            {
                var idx = Math.Clamp((int)((mv.At - windowStart).TotalDays / 7.0), 0, weekCount - 1);
                weeklyDemand[idx] += Math.Abs(mv.Qty);
            }

            var weeklyMean = weeklyDemand.Average();
            var weeklyVariance = weeklyDemand.Average(v => Math.Pow(v - weeklyMean, 2));
            var weeklyStdDev = Math.Sqrt(weeklyVariance);
            var cv = weeklyMean > 0d ? weeklyStdDev / weeklyMean : double.PositiveInfinity;

            return new
            {
                Part = p,
                TotalOutbound = totalOutbound,
                CogsValue = cogsValue,
                Adu = adu,
                WeeklyStdDev = weeklyStdDev,
                Cv = cv
            };
        }).OrderByDescending(x => x.CogsValue).ToList();

        var totalUsageValue = ranked.Sum(x => x.CogsValue);
        decimal running = 0m;
        int updated = 0;

        foreach (var item in ranked)
        {
            string abc;
            if (totalUsageValue <= 0m || item.CogsValue <= 0m)
            {
                abc = "C";
            }
            else
            {
                var prevPct = running / totalUsageValue;
                running += item.CogsValue;
                var cumPct = running / totalUsageValue;
                abc = (cumPct <= 0.80m || prevPct == 0m) ? "A" : cumPct <= 0.95m ? "B" : "C";
            }

            var xyz = item.TotalOutbound <= 0
                ? "Z"
                : item.Cv <= 0.50d ? "X" : item.Cv <= 1.00d ? "Y" : "Z";

            var leadTimeDays = Math.Max(1, item.Part.LeadTimeDays);
            var safety = item.TotalOutbound > 0
                ? (int)Math.Ceiling((double)effectiveZ * item.WeeklyStdDev * Math.Sqrt(leadTimeDays / 7.0))
                : 0;
            // Cho phép ROP giảm khi nhu cầu giảm (không chặn bằng ReorderPoint / MinStock cũ)
            var rop = item.TotalOutbound > 0
                ? (int)Math.Ceiling((double)(item.Adu * leadTimeDays) + safety)
                : 0;

            item.Part.AbcClass = abc;
            item.Part.XyzClass = xyz;
            item.Part.AduQty = Math.Round(item.Adu, 2);
            item.Part.SafetyStock = safety;
            item.Part.ReorderPoint = rop;
            item.Part.UpdatedAt = DateTime.Now;
            updated++;
        }

        await db.SaveChangesAsync();
        return new
        {
            windowDays = effectiveWindowDays,
            zScore = effectiveZ,
            demandMovementsCount = demandMoves.Count,
            updatedSkus = updated,
            summary = parts.GroupBy(p => p.AbcClass + p.XyzClass)
                .Select(g => new { cell = g.Key, count = g.Count() })
                .OrderBy(x => x.cell)
        };
    }

    public async Task<object> ListPurchaseRequisitionsAsync(string? status = null)
    {
        var q = db.PurchaseRequisitions.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status.Trim());
        var prs = await q.OrderByDescending(x => x.Id).Take(100).ToListAsync();
        var ids = prs.Select(x => x.Id).ToList();
        var lines = await db.PurchaseRequisitionLines.AsNoTracking().Where(l => ids.Contains(l.PurchaseRequisitionId)).ToListAsync();
        return new
        {
            count = prs.Count,
            items = prs.Select(pr => new
            {
                pr.Id, pr.PrNo, pr.WarehouseCode, pr.SupplierCode, pr.Status, pr.TotalEstimatedCost,
                pr.RequestedBy, pr.ApprovedBy, pr.ConvertedPoNo, pr.Note, pr.CreatedAt, pr.ApprovedAt,
                lines = lines.Where(l => l.PurchaseRequisitionId == pr.Id).ToList()
            })
        };
    }

    public async Task<object> CreatePrFromRopAsync(string? supplierCode = null, string? requestedBy = null)
    {
        var onOrderBySku = await db.PurchaseOrderLines.AsNoTracking()
            .Join(db.PurchaseOrders.AsNoTracking().Where(po => po.OrgId == Org && (po.Status == PurchaseOrderStatus.Draft || po.Status == PurchaseOrderStatus.Approved || po.Status == PurchaseOrderStatus.Ordered || po.Status == PurchaseOrderStatus.PartiallyReceived)),
                l => l.PurchaseOrderId, po => po.Id, (l, po) => new { l.Sku, Pending = l.OrderedQty - l.ReceivedQty })
            .GroupBy(x => x.Sku).Select(g => new { Sku = g.Key, Qty = g.Sum(x => x.Pending) })
            .ToDictionaryAsync(x => x.Sku, x => x.Qty, StringComparer.OrdinalIgnoreCase);

        var candidates = (await db.Parts.AsNoTracking().Where(p => p.OrgId == Org).ToListAsync())
            .Where(p =>
            {
                var onOrder = onOrderBySku.TryGetValue(p.Sku, out var q) ? q : 0;
                var net = Math.Max(0, p.StockQty - p.ReservedQty) + onOrder;
                return net <= p.ReorderPoint;
            })
            .Where(p => string.IsNullOrWhiteSpace(supplierCode) || string.Equals(p.PreferredSupplierCode, supplierCode.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (candidates.Count == 0)
            throw new InvalidOperationException("Không có SKU nào dưới ROP cần lập Đề xuất mua hàng (PR).");

        var createdPrs = new List<object>();
        foreach (var grp in candidates.GroupBy(p => string.IsNullOrWhiteSpace(p.PreferredSupplierCode) ? "NCC-MOBIS" : p.PreferredSupplierCode!))
        {
            var prNo = "PR-" + DateTime.Now.ToString("yyMMddHHmm") + "-" + Random.Shared.Next(10, 99);
            var lines = grp.Select(p =>
            {
                var onOrder = onOrderBySku.TryGetValue(p.Sku, out var q) ? q : 0;
                var avail = Math.Max(0, p.StockQty - p.ReservedQty);
                var qty = Math.Max(10, p.MaxStock - (avail + onOrder));
                return new PurchaseRequisitionLine
                {
                    OrgId = Org, Sku = p.Sku, PartName = p.Name, AvailableQty = avail,
                    RopQty = p.ReorderPoint, SuggestedQty = qty, UnitCost = p.CostPrice, LineTotal = qty * p.CostPrice
                };
            }).ToList();

            var pr = new PurchaseRequisition
            {
                OrgId = Org, PrNo = prNo, WarehouseCode = "KHO-PT01", SupplierCode = grp.Key,
                Status = "Draft", TotalEstimatedCost = lines.Sum(l => l.LineTotal),
                RequestedBy = string.IsNullOrWhiteSpace(requestedBy) ? "Auto ROP Engine" : requestedBy.Trim(),
                Note = "Tự động tổng hợp đề xuất mua theo ROP & On-Order"
            };
            db.PurchaseRequisitions.Add(pr);
            await db.SaveChangesAsync();
            foreach (var l in lines) l.PurchaseRequisitionId = pr.Id;
            db.PurchaseRequisitionLines.AddRange(lines);
            await db.SaveChangesAsync();
            createdPrs.Add(new { pr.PrNo, pr.SupplierCode, pr.TotalEstimatedCost, lineCount = lines.Count });
        }
        return new { createdCount = createdPrs.Count, items = createdPrs };
    }

    public async Task<object?> ApprovePurchaseRequisitionAsync(string prNo, string? approvedBy = null)
    {
        var pr = await db.PurchaseRequisitions.FirstOrDefaultAsync(x => x.OrgId == Org && x.PrNo == prNo.Trim());
        if (pr is null) return null;
        if (pr.Status != "Draft") throw new InvalidOperationException($"PR {pr.PrNo} ở trạng thái {pr.Status} — không thể duyệt.");
        if (_actor.IsHttpRequest)
        {
            _actor.EnsureRole("Duyệt đề xuất mua hàng (PR)", "Admin", "PurchasingManager", "ChiefAccountant");
            _actor.EnsureMakerNotChecker(pr.RequestedBy, $"Đề xuất mua hàng {pr.PrNo}");
            approvedBy = _actor.ActorId; // người duyệt là người đăng nhập, không nhận tên tự khai
        }
        pr.Status = "Approved";
        pr.ApprovedBy = string.IsNullOrWhiteSpace(approvedBy) ? "Giám đốc Chuỗi cung ứng" : approvedBy.Trim();
        pr.ApprovedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return new { pr.PrNo, pr.Status, pr.ApprovedBy, pr.ApprovedAt };
    }

    public async Task<object?> ConvertPrToPoAsync(string prNo)
    {
        var pr = await db.PurchaseRequisitions.FirstOrDefaultAsync(x => x.OrgId == Org && x.PrNo == prNo.Trim());
        if (pr is null) return null;
        if (pr.Status != "Approved") throw new InvalidOperationException($"PR {pr.PrNo} cần ở trạng thái Approved trước khi chuyển thành PO NCC.");
        var lines = await db.PurchaseRequisitionLines.AsNoTracking().Where(l => l.PurchaseRequisitionId == pr.Id).ToListAsync();
        var poObj = await sc.CreatePurchaseOrderAsync(new CreatePoDto(
            pr.SupplierCode, pr.WarehouseCode,
            lines.Select(l => new PoLineDto(l.Sku, l.SuggestedQty, l.UnitCost)).ToList(),
            $"Chuyển đổi từ Đề xuất mua {pr.PrNo}", null, true));
        var json = System.Text.Json.JsonSerializer.SerializeToElement(poObj);
        var poNo = json.GetProperty("PoNo").GetString();
        pr.Status = "ConvertedToPo";
        pr.ConvertedPoNo = poNo;
        await db.SaveChangesAsync();
        return new { pr.PrNo, pr.Status, poNo };
    }

    // ===== 4. GRN + IQC + PUTAWAY + 3-WAY MATCH =====
    public async Task<object> ListGrnsAsync(string? status = null)
    {
        var q = db.GoodsReceipts.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status.Trim());
        var list = await q.OrderByDescending(x => x.Id).Take(100).ToListAsync();
        return new { count = list.Count, items = list };
    }

    public async Task<object?> GetGrnAsync(string grnNo)
    {
        var grn = await db.GoodsReceipts.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.GrnNo == grnNo.Trim());
        if (grn is null) return null;
        var lines = await db.GoodsReceiptLines.AsNoTracking().Where(l => l.OrgId == Org && l.GoodsReceiptId == grn.Id).OrderBy(l => l.Id).ToListAsync();
        return new
        {
            grn.Id, grn.GrnNo, grn.PoNo, grn.SupplierCode, grn.WarehouseCode, grn.Status,
            grn.InvoiceNo, grn.InvoiceAmount, grn.PoAmount, grn.AcceptedAmount, grn.VariancePct,
            grn.MatchStatus, grn.InspectedBy, grn.Note, grn.CreatedAt, grn.PostedAt, lines
        };
    }

    public async Task<object> CreateGrnFromPoAsync(CreateGrnFromPoDto dto)
    {
        var poNo = dto.PoNo.Trim().ToUpperInvariant();
        var po = await db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.PoNo == poNo)
            ?? throw new InvalidOperationException($"Không tìm thấy PO {poNo}.");
        if (po.Status is PurchaseOrderStatus.Draft or PurchaseOrderStatus.Approved or PurchaseOrderStatus.Cancelled or PurchaseOrderStatus.Received)
            throw new InvalidOperationException($"PO {po.PoNo} ở trạng thái {po.Status} — chỉ tạo GRN khi PO đã phát hành đặt hàng (Ordered / PartiallyReceived).");

        // P0.3: Chặn mở đồng thời nhiều GRN trên cùng 1 PO (chống nhập kho đôi)
        var openGrn = await db.GoodsReceipts.AsNoTracking()
            .FirstOrDefaultAsync(g => g.OrgId == Org && g.PoNo == po.PoNo && g.Status != "Posted" && g.Status != "Matched3Way");
        if (openGrn is not null)
            throw new InvalidOperationException($"PO {po.PoNo} đang có phiếu GRN mở ({openGrn.GrnNo} · {openGrn.Status}). Hoàn tất Putaway phiếu cũ trước khi tạo GRN mới.");

        var poLines = await db.PurchaseOrderLines.AsNoTracking().Where(l => l.PurchaseOrderId == po.Id && l.OrderedQty > l.ReceivedQty).ToListAsync();
        if (poLines.Count == 0) throw new InvalidOperationException($"PO {po.PoNo} đã nhận đủ toàn bộ số lượng.");

        var parts = await db.Parts.AsNoTracking().Where(p => p.OrgId == Org).ToDictionaryAsync(p => p.Sku, StringComparer.OrdinalIgnoreCase);
        var grnNo = await _ledger.NextSequenceAsync("GRN");
        await using var tx = await db.Database.BeginTransactionAsync();
        var grn = new GoodsReceipt
        {
            OrgId = Org, GrnNo = grnNo, PoNo = po.PoNo, SupplierCode = po.SupplierCode, WarehouseCode = po.WarehouseCode,
            Status = "IQC_Inspecting", InvoiceNo = dto.InvoiceNo?.Trim(), InvoiceAmount = dto.InvoiceAmount ?? po.GrandTotal,
            PoAmount = po.GrandTotal, InspectedBy = _actor.ActorId, CreatedBy = _actor.ActorId, RowVersion = 1, Note = dto.Note?.Trim()
        };
        db.GoodsReceipts.Add(grn);
        await db.SaveChangesAsync();

        var grnLines = poLines.Select(l => new GoodsReceiptLine
        {
            OrgId = Org, GoodsReceiptId = grn.Id, Sku = l.Sku, PartName = l.PartName,
            OrderedQty = l.OrderedQty - l.ReceivedQty, ReceivedQty = l.OrderedQty - l.ReceivedQty,
            AcceptedQty = l.OrderedQty - l.ReceivedQty, RejectedQty = 0,
            TargetBinCode = parts.TryGetValue(l.Sku, out var p) && !string.IsNullOrWhiteSpace(p.LocationBin) ? p.LocationBin! : "A1-01",
            LotNo = "LOT-" + DateTime.Now.ToString("yyMMdd"), UnitCost = l.UnitCost
        }).ToList();
        db.GoodsReceiptLines.AddRange(grnLines);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { grn.GrnNo, grn.PoNo, grn.Status, lineCount = grnLines.Count };
    }

    public async Task<object?> InspectGrnIqcAsync(string grnNo, IqcInspectDto dto)
    {
        var grn = await db.GoodsReceipts.FirstOrDefaultAsync(x => x.OrgId == Org && x.GrnNo == grnNo.Trim());
        if (grn is null) return null;
        if (grn.Status is not ("Receiving" or "IQC_Inspecting"))
            throw new InvalidOperationException($"Phiếu {grn.GrnNo} ở trạng thái {grn.Status} — không thể kiểm IQC lại.");

        var lines = await db.GoodsReceiptLines.Where(l => l.GoodsReceiptId == grn.Id).ToListAsync();
        var map = lines.ToDictionary(l => l.Sku, StringComparer.OrdinalIgnoreCase);
        decimal acceptedVal = 0;
        foreach (var req in dto.Lines)
        {
            if (!map.TryGetValue(req.Sku.Trim(), out var ln)) continue;
            if (req.AcceptedQty < 0 || req.RejectedQty < 0 || (req.AcceptedQty + req.RejectedQty) > ln.OrderedQty)
                throw new InvalidOperationException($"Số lượng đạt/lỗi của {ln.Sku} vượt quá SL đặt còn lại ({ln.OrderedQty}).");
            ln.AcceptedQty = req.AcceptedQty;
            ln.RejectedQty = req.RejectedQty;
            ln.ReceivedQty = req.AcceptedQty + req.RejectedQty;
            if (!string.IsNullOrWhiteSpace(req.TargetBinCode)) ln.TargetBinCode = req.TargetBinCode.Trim().ToUpperInvariant();
            if (!string.IsNullOrWhiteSpace(req.LotNo)) ln.LotNo = req.LotNo.Trim().ToUpperInvariant();
            ln.IqcNote = req.IqcNote?.Trim();
            acceptedVal += ln.AcceptedQty * ln.UnitCost;
        }
        grn.AcceptedAmount = acceptedVal;
        grn.Status = "PutawayPending";
        if (!string.IsNullOrWhiteSpace(dto.InspectedBy)) grn.InspectedBy = dto.InspectedBy.Trim();
        await db.SaveChangesAsync();
        return new { grn.GrnNo, grn.Status, grn.AcceptedAmount };
    }

    public async Task<object?> PostPutawayGrnAsync(string grnNo)
    {
        await _ledger.EnsurePeriodOpenAsync(DateTime.Now);
        await using var tx = await db.Database.BeginTransactionAsync();
        var grn = await db.GoodsReceipts.FirstOrDefaultAsync(x => x.OrgId == Org && x.GrnNo == grnNo.Trim());
        if (grn is null) return null;
        if (grn.Status is "Posted" or "Matched3Way")
            throw new InvalidOperationException($"Phiếu {grn.GrnNo} đã nhập kho Putaway (chặn ghi sổ 2 lần).");
        // P0.3: Bắt buộc hoàn tất IQC (PutawayPending) trước khi ghi sổ Putaway
        if (grn.Status != "PutawayPending")
            throw new InvalidOperationException($"Phiếu {grn.GrnNo} ở trạng thái {grn.Status} — bắt buộc hoàn tất kiểm tra IQC (PutawayPending) trước khi Putaway.");

        var lines = await db.GoodsReceiptLines.AsNoTracking().Where(l => l.GoodsReceiptId == grn.Id).ToListAsync();
        var skus = lines.Select(l => l.Sku).Distinct().ToList();
        var parts = await db.Parts.Where(p => p.OrgId == Org && skus.Contains(p.Sku)).ToDictionaryAsync(p => p.Sku, StringComparer.OrdinalIgnoreCase);
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(p => p.OrgId == Org && p.PoNo == grn.PoNo);
        var poLines = po != null ? await db.PurchaseOrderLines.Where(l => l.PurchaseOrderId == po.Id).ToListAsync() : [];
        var now = DateTime.Now;
        int totalBoAllocated = 0;

        foreach (var l in lines)
        {
            if (l.AcceptedQty > 0 && parts.TryGetValue(l.Sku, out var part))
            {
                var prevQty = Math.Max(0, part.StockQty);
                var newQty = prevQty + l.AcceptedQty;
                part.CostPrice = newQty > 0 ? Math.Round((prevQty * part.CostPrice + l.AcceptedQty * l.UnitCost) / newQty, 0, MidpointRounding.AwayFromZero) : part.CostPrice;

                var lotNo = string.IsNullOrWhiteSpace(l.LotNo) ? "DEFAULT" : l.LotNo;
                if (!await db.PartLots.AnyAsync(x => x.OrgId == Org && x.PartSku == part.Sku && x.LotNo == lotNo))
                {
                    db.PartLots.Add(new PartLot
                    {
                        OrgId = Org, PartSku = part.Sku, LotNo = lotNo, SupplierCode = grn.SupplierCode,
                        GrnNo = grn.GrnNo, ExpiryDate = l.ExpiryDate,
                        LastChargeDate = part.RequiresCoreReturn || part.IsHazmat ? now : null
                    });
                }

                await _ledger.ApplyStockAsync(
                    part, grn.WarehouseCode, l.TargetBinCode, lotNo, "Good",
                    qtyDelta: l.AcceptedQty, reservedDelta: 0,
                    movementType: "PO_IN", unitCost: l.UnitCost, refNo: grn.GrnNo,
                    note: $"Putaway GRN {grn.GrnNo} (PO {grn.PoNo}) vào kệ {l.TargetBinCode} · Lô {lotNo}");

                var pl = poLines.FirstOrDefault(x => string.Equals(x.Sku, part.Sku, StringComparison.OrdinalIgnoreCase));
                if (pl != null) pl.ReceivedQty = Math.Min(pl.OrderedQty, pl.ReceivedQty + l.AcceptedQty);

                // P1: Tự động phân bổ Backorder ưu tiên VOR > Warranty > Campaign > Stock
                totalBoAllocated += await _ledger.AllocateBackordersOnReceiptAsync(part.Sku, grn.WarehouseCode, l.AcceptedQty, grn.GrnNo);
            }

            // Route IQC rejected units to Quarantine bin Q1-01 + sinh phiếu khiếu nại OS&D
            if (l.RejectedQty > 0 && parts.TryGetValue(l.Sku, out var rPart))
            {
                await _ledger.ApplyStockAsync(rPart, grn.WarehouseCode, "Q1-01", "IQC-REJ", "Quarantine", l.RejectedQty, 0, "IQC_REJECT", l.UnitCost, grn.GrnNo, $"Hàng IQC lỗi từ {grn.GrnNo} vào Bin cách ly Q1-01");
                var claimNo = await _ledger.NextSequenceAsync("OSD");
                db.OsdClaims.Add(new OsdClaim
                {
                    OrgId = Org, ClaimNo = claimNo, SourceType = "GRN_IQC", RefDocNo = grn.GrnNo,
                    PartSku = l.Sku, PartName = l.PartName, ClaimType = "Damaged", ClaimQty = l.RejectedQty,
                    ClaimValue = l.RejectedQty * l.UnitCost, Note = l.IqcNote ?? "Từ chối tại cổng IQC", CreatedBy = _actor.ActorId
                });
            }
        }

        if (po != null)
        {
            po.Status = poLines.All(x => x.ReceivedQty >= x.OrderedQty) ? PurchaseOrderStatus.Received : PurchaseOrderStatus.PartiallyReceived;
            if (po.Status == PurchaseOrderStatus.Received) po.ReceivedAt = now;
        }
        grn.AcceptedAmount = lines.Sum(l => l.AcceptedQty * l.UnitCost);
        grn.Status = "Posted";
        grn.RowVersion += 1;
        grn.PostedAt = now;
        await db.SaveChangesAsync();

        if (grn.AcceptedAmount > 0)
            await _ledger.PostJournalAsync("GRN", grn.GrnNo, "156", "331", grn.AcceptedAmount, $"Nhập kho GRN {grn.GrnNo} (PO {grn.PoNo})");

        await tx.CommitAsync();
        return new { grn.GrnNo, grn.Status, grn.AcceptedAmount, grn.PostedAt, backordersAllocated = totalBoAllocated };
    }

    public async Task<object?> VerifyThreeWayMatchAsync(string grnNo, ThreeWayMatchDto dto)
    {
        var grn = await db.GoodsReceipts.FirstOrDefaultAsync(x => x.OrgId == Org && x.GrnNo == grnNo.Trim());
        if (grn is null) return null;
        if (grn.Status != "Posted") throw new InvalidOperationException($"Cần Putaway & Post GRN {grn.GrnNo} trước khi đối khớp 3 chiều.");
        grn.InvoiceNo = dto.InvoiceNo.Trim().ToUpperInvariant();
        grn.InvoiceAmount = dto.InvoiceAmount;
        var referenceVal = grn.AcceptedAmount > 0 ? grn.AcceptedAmount : grn.PoAmount;
        var vatFactor = 1.08m;
        var expectedGross = Math.Round(referenceVal * vatFactor, 0);
        var diffPct = expectedGross > 0 ? Math.Round(Math.Abs(dto.InvoiceAmount - expectedGross) * 100m / expectedGross, 2) : 0m;
        // Also compare directly against PoAmount (which already includes VAT)
        var diffPoPct = grn.PoAmount > 0 ? Math.Round(Math.Abs(dto.InvoiceAmount - grn.PoAmount) * 100m / grn.PoAmount, 2) : diffPct;
        var minVar = Math.Min(diffPct, diffPoPct);
        grn.VariancePct = minVar;
        if (minVar <= 0.5m)
        {
            grn.MatchStatus = "Matched";
            grn.Status = "Matched3Way";
        }
        else
        {
            grn.MatchStatus = "DiscrepancyBlocked";
        }
        await db.SaveChangesAsync();
        return new { grn.GrnNo, grn.Status, grn.MatchStatus, grn.VariancePct, grn.InvoiceNo, grn.InvoiceAmount };
    }

    // ===== 5. CORE RETURN / WARRANTY PARTS LIFECYCLE =====
    public async Task<object> ListCoreReturnsAsync(string? status = null)
    {
        var q = db.CoreReturns.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status.Trim());
        var list = await q.OrderByDescending(x => x.Id).Take(150).ToListAsync();
        return new { count = list.Count, pendingCount = list.Count(c => c.Status == "PendingFromTech"), items = list };
    }

    public async Task<object> AddCoreReturnAsync(AddCoreReturnDto dto)
    {
        var sku = dto.Sku.Trim().ToUpperInvariant();
        var part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == Org && p.Sku == sku)
            ?? throw new InvalidOperationException($"Không tìm thấy SKU {sku}.");
        var coreNo = "CORE-" + DateTime.Now.ToString("yyMMddHHmmss");
        var cr = new CoreReturn
        {
            OrgId = Org, CoreNo = coreNo, ReqNo = dto.ReqNo.Trim().ToUpperInvariant(), RoNo = dto.RoNo.Trim().ToUpperInvariant(),
            Sku = sku, PartName = part.Name, TechnicianName = dto.TechnicianName.Trim(),
            CoreBinCode = string.IsNullOrWhiteSpace(dto.CoreBinCode) ? "X1-01" : dto.CoreBinCode.Trim().ToUpperInvariant(),
            Qty = Math.Max(1, dto.Qty), Status = "PendingFromTech",
            CoreValue = dto.CoreValue ?? Math.Round(part.CostPrice * 0.28m, 0),
            WarrantyClaimNo = dto.WarrantyClaimNo?.Trim(), InspectionNote = dto.Note?.Trim()
        };
        db.CoreReturns.Add(cr);
        await db.SaveChangesAsync();
        return cr;
    }

    public async Task<object?> TransitionCoreReturnAsync(string coreNo, TransitionCoreDto dto)
    {
        var cr = await db.CoreReturns.FirstOrDefaultAsync(x => x.OrgId == Org && x.CoreNo == coreNo.Trim());
        if (cr is null) return null;
        var act = dto.Action.Trim().ToLowerInvariant();
        switch (act)
        {
            case "receive":
                cr.Status = "ReceivedAtCoreBin";
                cr.ReceivedAt = DateTime.Now;
                // Sync WorkshopReqLine.CoreReturned = true
                var wr = await db.WorkshopRequisitions.FirstOrDefaultAsync(w => w.OrgId == Org && w.ReqNo == cr.ReqNo);
                if (wr != null)
                {
                    var line = await db.WorkshopReqLines.FirstOrDefaultAsync(l => l.RequisitionId == wr.Id && l.Sku == cr.Sku);
                    if (line != null) line.CoreReturned = true;
                }
                break;
            case "inspect":
                cr.Status = "InspectedForWarranty";
                if (!string.IsNullOrWhiteSpace(dto.WarrantyClaimNo)) cr.WarrantyClaimNo = dto.WarrantyClaimNo.Trim().ToUpperInvariant();
                break;
            case "return-oem":
                cr.Status = "ReturnedToOem";
                cr.ClosedAt = DateTime.Now;
                break;
            case "scrap":
                cr.Status = "Scrapped";
                cr.ClosedAt = DateTime.Now;
                break;
            default:
                throw new InvalidOperationException($"Thao tác Core không hợp lệ: {dto.Action}");
        }
        if (!string.IsNullOrWhiteSpace(dto.Note)) cr.InspectionNote = dto.Note.Trim();
        await db.SaveChangesAsync();
        return cr;
    }

    // ===== 6. B2B CREDIT OVERRIDE + RMA + TT78 2.1.0 / PXK-KVCNB XML =====
    public async Task<object?> OverrideOrderCreditAsync(string orderNo, OverrideCreditDto dto)
    {
        if (_actor.IsHttpRequest)
            _actor.EnsureRole("Duyệt ngoại lệ công nợ (Credit Override)", "Admin", "ChiefAccountant", "SalesManager");
        if (string.IsNullOrWhiteSpace(dto.Reason))
            throw new InvalidOperationException("Cần nhập lý do phê duyệt ngoại lệ công nợ (Credit Override).");
        var order = await db.Orders.FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == orderNo.Trim());
        if (order is null) return null;
        if (_actor.IsHttpRequest)
            _actor.EnsureMakerNotChecker(order.CreatedBy, $"Duyệt vượt hạn mức công nợ đơn {order.OrderNo}");
        order.CreditOverrideApproved = true;
        order.CreditOverrideBy = _actor.ActorId;
        order.CreditOverrideAt = DateTime.Now;
        order.CreditOverrideReason = dto.Reason.Trim();
        await db.SaveChangesAsync();
        return new { order.OrderNo, order.CreditOverrideApproved, order.CreditOverrideBy, order.CreditOverrideAt, order.CreditOverrideReason };
    }

    public async Task<object> ListSalesReturnsAsync(string? status = null)
    {
        var q = db.SalesReturns.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status.Trim());
        var list = await q.OrderByDescending(x => x.Id).Take(100).ToListAsync();
        return new { count = list.Count, items = list };
    }

    public async Task<object> CreateSalesReturnAsync(CreateSalesReturnDto dto)
    {
        if (dto.Lines is null || dto.Lines.Count == 0) throw new InvalidOperationException("Phiếu trả hàng RMA phải có ít nhất 1 dòng.");
        var order = await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == dto.OrderNo.Trim())
            ?? throw new InvalidOperationException($"Không tìm thấy đơn hàng {dto.OrderNo}.");
        if (order.Status != PartsOrderStatus.Shipped)
            throw new InvalidOperationException($"Chỉ tạo RMA cho đơn đã xuất giao Shipped (đơn chưa xuất hãy Hủy đơn).");

        var oLines = await db.OrderLines.AsNoTracking().Where(l => l.OrderId == order.Id).ToDictionaryAsync(l => l.Sku, StringComparer.OrdinalIgnoreCase);

        // P0.5: Chặn trả vượt tổng số đã giao trên tất cả các phiếu RMA của cùng đơn hàng
        var prevRmaIds = await db.SalesReturns.AsNoTracking().Where(r => r.OrgId == Org && r.OrderNo == order.OrderNo).Select(r => r.Id).ToListAsync();
        var prevReturnedBySku = prevRmaIds.Count > 0
            ? (await db.SalesReturnLines.AsNoTracking().Where(l => prevRmaIds.Contains(l.SalesReturnId)).ToListAsync())
                .GroupBy(l => l.Sku, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Qty), StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        var rmaNo = await _ledger.NextSequenceAsync("RMA");
        await using var tx = await db.Database.BeginTransactionAsync();
        var rma = new SalesReturn
        {
            OrgId = Org, RmaNo = rmaNo, OrderNo = order.OrderNo, DealerCode = order.DealerCode,
            Status = "Requested", Reason = dto.Reason.Trim(), CreatedBy = _actor.ActorId
        };
        db.SalesReturns.Add(rma);
        await db.SaveChangesAsync();

        decimal refund = 0;
        var rLines = new List<SalesReturnLine>();
        foreach (var l in dto.Lines)
        {
            var sku = l.Sku.Trim().ToUpperInvariant();
            if (!oLines.TryGetValue(sku, out var ol))
                throw new InvalidOperationException($"SKU {sku} không thuộc đơn {order.OrderNo}.");
            if (l.Qty <= 0)
                throw new InvalidOperationException($"Số lượng trả của {sku} phải > 0.");
            var maxDelivered = ol.DeliveredQty > 0 ? ol.DeliveredQty : ol.Qty;
            var alreadyReturned = prevReturnedBySku.TryGetValue(sku, out var pr) ? pr : 0;
            if (alreadyReturned + l.Qty > maxDelivered)
                throw new InvalidOperationException($"SKU {sku} trả vượt số lượng đã giao (đã trả {alreadyReturned} + yêu cầu {l.Qty} > đã giao {maxDelivered}).");
            prevReturnedBySku[sku] = alreadyReturned + l.Qty;

            var lr = ol.UnitPrice * l.Qty;
            refund += lr;
            rLines.Add(new SalesReturnLine { OrgId = Org, SalesReturnId = rma.Id, Sku = sku, PartName = ol.Name, Qty = l.Qty, UnitPrice = ol.UnitPrice, Condition = l.Condition, LineRefund = lr });
        }
        rma.TotalRefund = refund;
        db.SalesReturnLines.AddRange(rLines);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { rma.RmaNo, rma.OrderNo, rma.DealerCode, rma.TotalRefund, rma.Status };
    }

    public async Task<object?> ProcessSalesReturnAsync(string rmaNo, string action)
    {
        await _ledger.EnsurePeriodOpenAsync(DateTime.Now);
        await using var tx = await db.Database.BeginTransactionAsync();
        var rma = await db.SalesReturns.FirstOrDefaultAsync(x => x.OrgId == Org && x.RmaNo == rmaNo.Trim());
        if (rma is null) return null;
        var act = action.Trim().ToLowerInvariant();
        if (act == "restock")
        {
            if (rma.Status == "Restocked" || rma.Status == "CreditIssued")
                throw new InvalidOperationException($"Phiếu {rma.RmaNo} đã nhập hoàn kho.");
            var rLines = await db.SalesReturnLines.Where(l => l.SalesReturnId == rma.Id).AsNoTracking().ToListAsync();
            var parts = await db.Parts.Where(p => p.OrgId == Org && rLines.Select(x => x.Sku).Contains(p.Sku)).ToDictionaryAsync(p => p.Sku, StringComparer.OrdinalIgnoreCase);
            decimal restockedGoodAmt = 0m;
            foreach (var l in rLines)
            {
                if (!parts.TryGetValue(l.Sku, out var p)) continue;
                if (l.Condition == "Good")
                {
                    await _ledger.ApplyStockAsync(p, rma.WarehouseCode, p.LocationBin, "DEFAULT", "Good", l.Qty, 0, "RMA_IN", p.CostPrice, rma.RmaNo, $"Nhập hàng trả B2B từ {rma.DealerCode} (Đơn {rma.OrderNo})");
                    restockedGoodAmt += l.LineRefund;
                }
                else
                {
                    await _ledger.ApplyStockAsync(p, rma.WarehouseCode, "Q1-01", "RMA-QUAR", "Quarantine", l.Qty, 0, "RMA_QUARANTINE", p.CostPrice, rma.RmaNo, $"Hàng trả B2B cách ly từ {rma.DealerCode}");
                }
            }
            // P0.5: Chỉ giảm công nợ theo đúng phần hàng Đạt (Good) đã nhập lại kho!
            rma.RestockedAmount = restockedGoodAmt;
            var dealer = await db.Dealers.FirstOrDefaultAsync(d => d.OrgId == Org && d.DealerCode == rma.DealerCode);
            if (dealer != null && restockedGoodAmt > 0)
                dealer.CurrentDebt = Math.Max(0, dealer.CurrentDebt - restockedGoodAmt);
            rma.Status = "Restocked";
            rma.ProcessedAt = DateTime.Now;
        }
        else if (act == "credit")
        {
            if (rma.Status == "CreditIssued")
                throw new InvalidOperationException($"Phiếu {rma.RmaNo} đã phát hành Credit Note ({rma.CreditNoteNo}).");
            var cnNo = await _ledger.NextSequenceAsync("CN");
            var creditAmt = rma.RestockedAmount > 0 ? rma.RestockedAmount : rma.TotalRefund;
            db.CreditNotes.Add(new CreditNote
            {
                OrgId = Org, CreditNoteNo = cnNo, RmaNo = rma.RmaNo, OrderNo = rma.OrderNo,
                DealerCode = rma.DealerCode, Amount = creditAmt, Reason = rma.Reason, IssuedBy = _actor.ActorId, IssuedAt = DateTime.Now
            });
            var inv = await db.SalesInvoices.FirstOrDefaultAsync(i => i.OrgId == Org && i.OrderNo == rma.OrderNo);
            if (inv is not null) inv.CreditApplied += creditAmt;
            rma.CreditNoteNo = cnNo;
            rma.Status = "CreditIssued";
            rma.ProcessedAt = DateTime.Now;
            if (creditAmt > 0)
                await _ledger.PostJournalAsync("RMA_CREDIT", cnNo, "5212", "131", creditAmt, $"Phát hành Credit Note {cnNo} cho {rma.RmaNo} ({rma.DealerCode})");
        }
        else throw new InvalidOperationException($"Action RMA không hợp lệ: {action}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return rma;
    }

    private static (List<object> Checks, bool PassedAll, List<string> FailedChecks) ValidateTt78XmlStructure(
        string xmlText, string expectedFormNo, string expectedSeries)
    {
        var results = new List<(string Name, bool Ok)>();
        XDocument? parsed = null;
        try
        {
            parsed = XDocument.Parse(xmlText);
            results.Add(("Cấu trúc XML hợp lệ (XDocument.Parse)", parsed.Root?.Name.LocalName == "HDon"));
        }
        catch
        {
            results.Add(("Cấu trúc XML hợp lệ (XDocument.Parse)", false));
        }

        var dlHDon = parsed?.Root?.Element("DLHDon");
        var ttChung = dlHDon?.Element("TTChung");
        var ndHDon = dlHDon?.Element("NDHDon");
        var nBan = ndHDon?.Element("NBan");
        var nMua = ndHDon?.Element("NMua");
        var dsHhdvu = ndHDon?.Element("DSHHDVu");
        var tToan = ndHDon?.Element("TToan");
        var digestEl = parsed?.Root?.Element("DSCKS")?.Element("NBan")?.Element("Signature")?.Element("SignedInfo")?.Element("DigestValue");

        var pBanOk = string.Equals(ttChung?.Element("PBan")?.Value.Trim(), "2.1.0", StringComparison.Ordinal);
        results.Add(("Chuẩn XML TT78 phiên bản 2.1.0 (<PBan>)", pBanOk));

        var khmsVal = ttChung?.Element("KHMSHDon")?.Value.Trim() ?? "";
        var khhVal = ttChung?.Element("KHHDon")?.Value.Trim() ?? "";
        var mauOk = !string.IsNullOrWhiteSpace(khmsVal)
            && string.Equals(khmsVal, expectedFormNo, StringComparison.OrdinalIgnoreCase)
            && (string.IsNullOrWhiteSpace(expectedSeries) || string.Equals(khhVal, expectedSeries, StringComparison.OrdinalIgnoreCase));
        results.Add(("Mẫu số & Ký hiệu chứng từ (<KHMSHDon>/<KHHDon>)", mauOk));

        var nBanOk = !string.IsNullOrWhiteSpace(nBan?.Element("Ten")?.Value)
            && !string.IsNullOrWhiteSpace(nBan?.Element("MST")?.Value);
        results.Add(("Thông tin Bên bán (<NBan>/<MST>)", nBanOk));

        var nMuaOk = !string.IsNullOrWhiteSpace(nMua?.Element("Ten")?.Value)
            && !string.IsNullOrWhiteSpace(nMua?.Element("MST")?.Value);
        results.Add(("Thông tin Bên mua (<NMua>/<MST>)", nMuaOk));

        var linesOk = dsHhdvu is not null && dsHhdvu.Elements("HHDVu").Any();
        results.Add(("Danh sách hàng hóa dịch vụ (<DSHHDVu>/<HHDVu>)", linesOk));

        var chuOk = !string.IsNullOrWhiteSpace(tToan?.Element("TgTTTBChu")?.Value)
            && decimal.TryParse(tToan?.Element("TgTTTBSo")?.Value, out var totalNum) && totalNum >= 0m;
        results.Add(("Tổng tiền & Số tiền bằng chữ (<TToan>/<TgTTTBChu>)", chuOk));

        var sigOk = !string.IsNullOrWhiteSpace(digestEl?.Value);
        results.Add(("Chữ ký số XAdES-BES (<DSCKS>/<Signature>/<DigestValue>)", sigOk));

        var checks = results.Select(r => (object)new { name = r.Name, ok = r.Ok }).ToList();
        var failed = results.Where(r => !r.Ok).Select(r => r.Name).ToList();
        return (checks, failed.Count == 0, failed);
    }

    private static (string XmlText, string SignedHashSha256) BuildTt78Xml(
        string docKey,
        string invoiceNo,
        bool isTransfer,
        string formNo,
        string invoiceSeries,
        string sellerName,
        string sellerTaxCode,
        string sellerAddress,
        string buyerCode,
        string buyerName,
        string buyerTaxCode,
        string buyerAddress,
        List<XElement> itemElements,
        decimal subTotal,
        decimal vatTotal,
        decimal grandTotal,
        OrgDigitalCert? cert,
        DateTime issuedAt)
    {
        var docId = "HDon-" + invoiceNo;
        var dlHDon = new XElement("DLHDon", new XAttribute("Id", docId),
            new XElement("TTChung",
                new XElement("PBan", "2.1.0"),
                new XElement("THDon", isTransfer ? "Phiếu xuất kho kiêm vận chuyển nội bộ" : "Hóa đơn giá trị gia tăng (Phụ tùng B2B)"),
                new XElement("KHMSHDon", formNo),
                new XElement("KHHDon", invoiceSeries),
                new XElement("SHDon", invoiceNo),
                new XElement("NLap", issuedAt.ToString("yyyy-MM-dd")),
                new XElement("DVTTe", "VND"),
                new XElement("TGia", 1)),
            new XElement("NDHDon",
                new XElement("NBan",
                    new XElement("Ten", sellerName),
                    new XElement("MST", sellerTaxCode),
                    new XElement("DChi", sellerAddress)),
                new XElement("NMua",
                    new XElement("MKHang", buyerCode),
                    new XElement("Ten", buyerName),
                    new XElement("MST", buyerTaxCode),
                    new XElement("DChi", buyerAddress)),
                new XElement("DSHHDVu", itemElements),
                new XElement("TToan",
                    new XElement("TgTCThue", subTotal),
                    new XElement("TgTThue", vatTotal),
                    new XElement("TgTTTBSo", grandTotal),
                    new XElement("TgTTTBChu", AmountToWordsVi(grandTotal)))));

        var canonicalBytes = Encoding.UTF8.GetBytes($"{docKey}|{invoiceNo}|{sellerTaxCode}|{buyerTaxCode}|{grandTotal:0.##}|{dlHDon.ToString(SaveOptions.DisableFormatting)}");
        var hashBytes = SHA256.HashData(canonicalBytes);
        var sha256Hex = Convert.ToHexString(hashBytes);
        var digestBase64 = Convert.ToBase64String(hashBytes);

        var xmlDoc = new XDocument(
            new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement("HDon",
                dlHDon,
                new XElement("DSCKS",
                    new XElement("NBan",
                        new XElement("Signature", new XAttribute("Id", "Sig-XAdES-BES"),
                            new XElement("SignedInfo",
                                new XElement("DigestMethod", "http://www.w3.org/2001/04/xmlenc#sha256"),
                                new XElement("DigestValue", digestBase64),
                                new XElement("SigningCertificate",
                                    new XElement("SerialNumber", cert?.SerialNumber ?? "UNCONFIGURED"),
                                    new XElement("IssuerCA", cert?.IssuerCa ?? "VNPT-CA"),
                                    new XElement("Subject", cert?.SubjectName ?? sellerName))))))));

        return (xmlDoc.ToString(), sha256Hex);
    }

    public async Task<object?> PreviewTt78XmlAsync(string docType, string docNo)
    {
        var org = await db.Orgs.AsNoTracking().FirstOrDefaultAsync(o => o.Id == Org);
        var einvoiceCfg = await db.EInvoiceSysConfigs.AsNoTracking().FirstOrDefaultAsync(c => c.OrgId == Org);
        var activeCert = await db.OrgDigitalCerts.AsNoTracking()
            .Where(c => c.OrgId == Org && c.Status == "Active")
            .OrderByDescending(c => c.IsDefault)
            .ThenByDescending(c => c.ValidTo)
            .FirstOrDefaultAsync();

        var sellerName = einvoiceCfg?.SellerName ?? org?.Name ?? "Trung tâm Phân phối Phụ tùng Chính hãng";
        var sellerTax = einvoiceCfg?.SellerTaxCode ?? activeCert?.TaxCode ?? "0108123499";
        var sellerAddress = einvoiceCfg?.SellerAddress ?? "KCN Bắc Thăng Long, Đông Anh, Hà Nội";

        var key = docNo.Trim();
        var isTransfer = docType.Equals("transfer", StringComparison.OrdinalIgnoreCase) || key.StartsWith("TRF", StringComparison.OrdinalIgnoreCase);
        var formNo = isTransfer ? "03/XKNB" : (einvoiceCfg?.InvoiceFormNo ?? "1");
        var invoiceSeries = isTransfer ? "03XKNB" : (einvoiceCfg?.InvoiceSerial ?? "C26TPT");

        string buyerCode = "", buyerName = "", buyerTax = "", buyerAddress = "";
        decimal subTotal = 0, vatTotal = 0, grandTotal = 0;
        var itemElements = new List<XElement>();
        var parts = await db.Parts.AsNoTracking().Where(p => p.OrgId == Org).ToDictionaryAsync(p => p.Sku, StringComparer.OrdinalIgnoreCase);

        if (isTransfer)
        {
            var tr = await db.StockTransfers.AsNoTracking().FirstOrDefaultAsync(t => t.OrgId == Org && t.TransferNo == key);
            if (tr is null) return null;
            var lines = await db.StockTransferLines.AsNoTracking().Where(l => l.TransferId == tr.Id).ToListAsync();
            buyerCode = tr.ToWarehouseCode;
            buyerName = $"Chi nhánh nhận {tr.ToWarehouseCode} (Vận chuyển: {tr.CarrierName ?? "Nội bộ"})";
            buyerTax = sellerTax;
            buyerAddress = sellerAddress;
            int stt = 1;
            foreach (var l in lines)
            {
                subTotal += l.LineValue;
                itemElements.Add(new XElement("HHDVu",
                    new XElement("TChat", 1),
                    new XElement("STT", stt++),
                    new XElement("MHHDVu", l.Sku),
                    new XElement("THHDVu", l.PartName),
                    new XElement("DVTinh", l.Unit),
                    new XElement("SLuong", l.SentQty),
                    new XElement("DGia", l.UnitCost),
                    new XElement("ThTien", l.LineValue),
                    new XElement("TSuat", "KCT")));
            }
            grandTotal = subTotal;
        }
        else
        {
            var ord = await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == key);
            if (ord is null) return null;
            var dealer = await db.Dealers.AsNoTracking().FirstOrDefaultAsync(d => d.OrgId == Org && d.DealerCode == ord.DealerCode);
            var lines = await db.OrderLines.AsNoTracking().Where(l => l.OrderId == ord.Id).ToListAsync();
            buyerCode = ord.DealerCode;
            buyerName = dealer?.Name ?? $"Đại lý B2B {ord.DealerCode}";
            buyerTax = !string.IsNullOrWhiteSpace(dealer?.TaxCode) ? dealer.TaxCode!.Trim() : "0101234501";
            buyerAddress = dealer?.Address ?? "";
            int stt = 1;
            foreach (var l in lines)
            {
                var vr = parts.TryGetValue(l.Sku, out var p) ? p.VatRate : 8;
                var lineVat = Math.Round(l.LineTotal * vr / 100m, 0);
                subTotal += l.LineTotal;
                vatTotal += lineVat;
                itemElements.Add(new XElement("HHDVu",
                    new XElement("TChat", 1),
                    new XElement("STT", stt++),
                    new XElement("MHHDVu", l.Sku),
                    new XElement("THHDVu", l.Name),
                    new XElement("DVTinh", p?.Unit ?? "Cái"),
                    new XElement("SLuong", l.Qty),
                    new XElement("DGia", l.UnitPrice),
                    new XElement("ThTien", l.LineTotal),
                    new XElement("TSuat", $"{vr}%")));
            }
            grandTotal = subTotal + vatTotal;
        }

        var (xmlText, sha256Hex) = BuildTt78Xml(
            key, key, isTransfer, formNo, invoiceSeries,
            sellerName, sellerTax, sellerAddress,
            buyerCode, buyerName, buyerTax, buyerAddress,
            itemElements, subTotal, vatTotal, grandTotal,
            activeCert, DateTime.Now);

        var (checks, passedAll, _) = ValidateTt78XmlStructure(xmlText, formNo, invoiceSeries);
        return new
        {
            docNo = key,
            docType = isTransfer ? "PXK-KVCNB" : "TT78-B2B",
            formNo,
            invoiceSeries,
            mauSo = $"{formNo}{invoiceSeries}",
            certSerial = activeCert?.SerialNumber,
            signedHashSha256 = sha256Hex,
            subtotal = subTotal,
            vatAmount = vatTotal,
            grandTotal,
            xml = xmlText,
            checks,
            passedAll
        };
    }

    public async Task<object> ListIssuedTt78InvoicesAsync(string? status = null, int take = 100)
    {
        var q = db.IssuedEInvoices.AsNoTracking().Where(x => x.TenantId == Org);
        if (!string.IsNullOrWhiteSpace(status))
            q = q.Where(x => x.Status == status.Trim());
        var items = await q.AsNoTracking().OrderByDescending(x => x.IssuedAt).ThenByDescending(x => x.Id)
            .Take(Math.Clamp(take, 1, 500))
            .ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object> IssueTt78InvoiceAsync(IssueTt78InvoiceDto dto)
    {
        var org = await db.Orgs.AsNoTracking().FirstOrDefaultAsync(o => o.Id == Org);
        var einvoiceCfg = await db.EInvoiceSysConfigs.AsNoTracking().FirstOrDefaultAsync(c => c.OrgId == Org);
        var activeCert = await db.OrgDigitalCerts.AsNoTracking()
            .Where(c => c.OrgId == Org && c.Status == "Active")
            .OrderByDescending(c => c.IsDefault)
            .ThenByDescending(c => c.ValidTo)
            .FirstOrDefaultAsync();

        var sellerName = einvoiceCfg?.SellerName ?? org?.Name ?? "Công ty Phân phối Phụ tùng Chính hãng VinaCore";
        var sellerTax = einvoiceCfg?.SellerTaxCode ?? activeCert?.TaxCode ?? "0108123499";
        var sellerAddress = einvoiceCfg?.SellerAddress ?? "KCN Bắc Thăng Long, Đông Anh, Hà Nội";

        var isTransfer = dto.DocType.Equals("transfer", StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(dto.DocNo) && dto.DocNo.Trim().StartsWith("TRF", StringComparison.OrdinalIgnoreCase));

        var formNo = isTransfer ? "03/XKNB" : (einvoiceCfg?.InvoiceFormNo ?? "1");
        var invoiceSeries = isTransfer ? "03XKNB" : (einvoiceCfg?.InvoiceSerial ?? "C26TPT");

        SalesInvoice? salesInvoice = null;
        PartsOrder? order = null;
        Dealer? dealer = null;
        string docKey = dto.DocNo?.Trim() ?? "";
        string buyerCode = "", buyerName = "", buyerTax = "", buyerAddress = "";
        decimal subTotal = 0m, vatTotal = 0m, grandTotal = 0m;
        var itemElements = new List<XElement>();
        var parts = await db.Parts.AsNoTracking().Where(p => p.OrgId == Org).ToDictionaryAsync(p => p.Sku, StringComparer.OrdinalIgnoreCase);

        if (isTransfer)
        {
            if (string.IsNullOrWhiteSpace(docKey))
                throw new InvalidOperationException("Cần mã phiếu chuyển kho (DocNo) để phát hành PXK-KVCNB.");
            var tr = await db.StockTransfers.AsNoTracking().FirstOrDefaultAsync(t => t.OrgId == Org && t.TransferNo == docKey)
                ?? throw new InvalidOperationException($"Không tìm thấy phiếu chuyển kho {docKey}.");
            var lines = await db.StockTransferLines.AsNoTracking().Where(l => l.TransferId == tr.Id).ToListAsync();
            buyerCode = tr.ToWarehouseCode;
            buyerName = !string.IsNullOrWhiteSpace(dto.BuyerName) ? dto.BuyerName.Trim() : $"Chi nhánh nhận {tr.ToWarehouseCode}";
            buyerTax = !string.IsNullOrWhiteSpace(dto.BuyerTaxCode) ? dto.BuyerTaxCode.Trim() : sellerTax;
            buyerAddress = !string.IsNullOrWhiteSpace(dto.BuyerAddress) ? dto.BuyerAddress.Trim() : sellerAddress;
            int stt = 1;
            foreach (var l in lines)
            {
                subTotal += l.LineValue;
                itemElements.Add(new XElement("HHDVu",
                    new XElement("TChat", 1),
                    new XElement("STT", stt++),
                    new XElement("MHHDVu", l.Sku),
                    new XElement("THHDVu", l.PartName),
                    new XElement("DVTinh", l.Unit),
                    new XElement("SLuong", l.SentQty),
                    new XElement("DGia", l.UnitCost),
                    new XElement("ThTien", l.LineValue),
                    new XElement("TSuat", "KCT")));
            }
            grandTotal = subTotal;
        }
        else
        {
            if (dto.SalesInvoiceId.HasValue)
            {
                salesInvoice = await db.SalesInvoices.FirstOrDefaultAsync(i => i.OrgId == Org && i.Id == dto.SalesInvoiceId.Value)
                    ?? throw new InvalidOperationException($"Không tìm thấy hóa đơn bán hàng Id={dto.SalesInvoiceId.Value}.");
                order = await db.Orders.FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == salesInvoice.OrderNo);
                docKey = salesInvoice.InvoiceNo;
            }
            else if (dto.B2BOrderId.HasValue)
            {
                order = await db.Orders.FirstOrDefaultAsync(o => o.OrgId == Org && o.Id == dto.B2BOrderId.Value)
                    ?? throw new InvalidOperationException($"Không tìm thấy đơn hàng B2B Id={dto.B2BOrderId.Value}.");
                salesInvoice = await db.SalesInvoices.FirstOrDefaultAsync(i => i.OrgId == Org && i.OrderNo == order.OrderNo);
                docKey = order.OrderNo;
            }
            else if (!string.IsNullOrWhiteSpace(docKey))
            {
                order = await db.Orders.FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == docKey);
                if (order is not null)
                {
                    salesInvoice = await db.SalesInvoices.FirstOrDefaultAsync(i => i.OrgId == Org && i.OrderNo == order.OrderNo);
                }
                else
                {
                    salesInvoice = await db.SalesInvoices.FirstOrDefaultAsync(i => i.OrgId == Org && i.InvoiceNo == docKey)
                        ?? throw new InvalidOperationException($"Không tìm thấy đơn B2B hoặc hóa đơn bán hàng '{docKey}'.");
                    order = await db.Orders.FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == salesInvoice.OrderNo);
                }
            }
            else
            {
                throw new InvalidOperationException("Cần truyền DocNo, B2BOrderId hoặc SalesInvoiceId để phát hành hóa đơn TT78.");
            }

            var dealerCode = order?.DealerCode ?? salesInvoice?.DealerCode ?? "";
            if (!string.IsNullOrWhiteSpace(dealerCode))
                dealer = await db.Dealers.AsNoTracking().FirstOrDefaultAsync(d => d.OrgId == Org && d.DealerCode == dealerCode);

            buyerCode = dealerCode;
            buyerName = !string.IsNullOrWhiteSpace(dto.BuyerName) ? dto.BuyerName.Trim() : (dealer?.Name ?? $"Đại lý B2B {dealerCode}");
            buyerTax = !string.IsNullOrWhiteSpace(dto.BuyerTaxCode)
                ? dto.BuyerTaxCode.Trim()
                : (!string.IsNullOrWhiteSpace(dealer?.TaxCode) ? dealer.TaxCode!.Trim() : "");
            buyerAddress = !string.IsNullOrWhiteSpace(dto.BuyerAddress) ? dto.BuyerAddress.Trim() : (dealer?.Address ?? "");

            if (string.IsNullOrWhiteSpace(buyerTax))
                throw new InvalidOperationException($"Thiếu Mã số thuế bên mua cho đại lý {dealerCode}. Vui lòng cập nhật Dealer.TaxCode hoặc truyền BuyerTaxCode.");

            if (order is not null)
            {
                var lines = await db.OrderLines.AsNoTracking().Where(l => l.OrderId == order.Id).ToListAsync();
                int stt = 1;
                foreach (var l in lines)
                {
                    var vr = parts.TryGetValue(l.Sku, out var p) ? p.VatRate : 8;
                    var lineVat = Math.Round(l.LineTotal * vr / 100m, 0);
                    subTotal += l.LineTotal;
                    vatTotal += lineVat;
                    itemElements.Add(new XElement("HHDVu",
                        new XElement("TChat", 1),
                        new XElement("STT", stt++),
                        new XElement("MHHDVu", l.Sku),
                        new XElement("THHDVu", l.Name),
                        new XElement("DVTinh", p?.Unit ?? "Cái"),
                        new XElement("SLuong", l.Qty),
                        new XElement("DGia", l.UnitPrice),
                        new XElement("ThTien", l.LineTotal),
                        new XElement("TSuat", $"{vr}%")));
                }
                grandTotal = subTotal + vatTotal;
            }
            else if (salesInvoice is not null)
            {
                subTotal = salesInvoice.Subtotal;
                vatTotal = salesInvoice.VatAmount;
                grandTotal = salesInvoice.TotalAmount;
                itemElements.Add(new XElement("HHDVu",
                    new XElement("TChat", 1),
                    new XElement("STT", 1),
                    new XElement("MHHDVu", salesInvoice.OrderNo),
                    new XElement("THHDVu", $"Phụ tùng chính hãng theo đơn {salesInvoice.OrderNo}"),
                    new XElement("DVTinh", "Lô"),
                    new XElement("SLuong", 1),
                    new XElement("DGia", subTotal),
                    new XElement("ThTien", subTotal),
                    new XElement("TSuat", "8%")));
            }
        }

        var now = DateTime.Now;
        var invoiceNo = await _ledger.NextSequenceAsync("TT78", now);
        var (xmlText, sha256Hex) = BuildTt78Xml(
            docKey, invoiceNo, isTransfer, formNo, invoiceSeries,
            sellerName, sellerTax, sellerAddress,
            buyerCode, buyerName, buyerTax, buyerAddress,
            itemElements, subTotal, vatTotal, grandTotal,
            activeCert, now);

        var (checks, passedAll, failedChecks) = ValidateTt78XmlStructure(xmlText, formNo, invoiceSeries);
        if (!passedAll)
            throw new InvalidOperationException($"XML TT78 không đạt kiểm định cấu trúc: {string.Join("; ", failedChecks)}");

        var cqtHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{Org}:{invoiceNo}:{sha256Hex}")));
        var taxAuthorityCode = $"M1-{now:yy}-{cqtHash[..24]}";

        var issued = new IssuedEInvoice
        {
            TenantId = Org,
            InvoiceNo = invoiceNo,
            InvoiceSeries = invoiceSeries,
            FormNo = formNo,
            SalesInvoiceId = salesInvoice?.Id,
            B2BOrderId = order?.Id,
            BuyerName = buyerName,
            BuyerTaxCode = buyerTax,
            BuyerAddress = buyerAddress,
            OrgCertId = activeCert?.Id,
            EInvoiceConfigId = einvoiceCfg?.Id,
            Subtotal = subTotal,
            VatAmount = vatTotal,
            TotalAmount = grandTotal,
            TaxAuthorityCode = taxAuthorityCode,
            Status = "Issued",
            XmlPayload = xmlText,
            SignedHashSha256 = sha256Hex,
            IssuedBy = _actor.ActorId,
            IssuedAt = now
        };
        db.IssuedEInvoices.Add(issued);

        if (salesInvoice is not null)
        {
            salesInvoice.TaxAuthorityCode = taxAuthorityCode;
            salesInvoice.CertSerial = activeCert?.SerialNumber;
        }
        if (order is not null && string.IsNullOrWhiteSpace(order.InvoiceNo))
        {
            order.InvoiceNo = invoiceNo;
        }

        await db.SaveChangesAsync();

        return new
        {
            issued.Id,
            issued.InvoiceNo,
            issued.InvoiceSeries,
            issued.FormNo,
            issued.SalesInvoiceId,
            issued.B2BOrderId,
            issued.BuyerName,
            issued.BuyerTaxCode,
            issued.BuyerAddress,
            issued.OrgCertId,
            issued.EInvoiceConfigId,
            issued.Subtotal,
            issued.VatAmount,
            issued.TotalAmount,
            issued.TaxAuthorityCode,
            issued.Status,
            issued.SignedHashSha256,
            issued.IssuedBy,
            issued.IssuedAt,
            xml = issued.XmlPayload,
            checks,
            passedAll
        };
    }

    private static string AmountToWordsVi(decimal amount)
    {
        long n = (long)Math.Round(Math.Max(0, amount), 0);
        if (n == 0) return "Không đồng chẵn";
        string[] digits = ["không", "một", "hai", "ba", "bốn", "năm", "sáu", "bảy", "tám", "chín"];
        string[] units = ["", "nghìn", "triệu", "tỷ"];
        string ReadThree(int num, bool full)
        {
            int h = num / 100, t = (num % 100) / 10, u = num % 10;
            var sb = new StringBuilder();
            if (h > 0 || full) { sb.Append(digits[h]).Append(" trăm "); }
            if (t > 1) { sb.Append(digits[t]).Append(" mươi "); if (u == 1) sb.Append("mốt "); else if (u == 5) sb.Append("lăm "); else if (u > 0) sb.Append(digits[u]).Append(' '); }
            else if (t == 1) { sb.Append("mười "); if (u == 5) sb.Append("lăm "); else if (u > 0) sb.Append(digits[u]).Append(' '); }
            else if (u > 0) { if (h > 0 || full) sb.Append("linh "); sb.Append(digits[u]).Append(' '); }
            return sb.ToString().Trim();
        }
        var groups = new List<int>();
        while (n > 0) { groups.Add((int)(n % 1000)); n /= 1000; }
        var parts = new List<string>();
        for (int i = groups.Count - 1; i >= 0; i--)
        {
            if (groups[i] == 0) continue;
            var seg = ReadThree(groups[i], i < groups.Count - 1);
            if (!string.IsNullOrEmpty(units[i])) seg += " " + units[i];
            parts.Add(seg);
        }
        var res = string.Join(" ", parts).Trim() + " đồng chẵn";
        return char.ToUpperInvariant(res[0]) + res[1..];
    }

    // ===== 7. 6 BLUEPRINT BI REPORTS =====
    public async Task<object> ReportAbcXyzMatrixAsync(string? warehouse = null)
    {
        var baseAbc = await sc.ReportValuationAbcAsync(warehouse, null);
        var partsQ = db.Parts.AsNoTracking().Where(p => p.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(warehouse)) partsQ = partsQ.Where(p => p.WarehouseCode == warehouse.Trim());
        var parts = await partsQ.ToListAsync();

        var matrix = new[] { "A", "B", "C" }.SelectMany(a => new[] { "X", "Y", "Z" }.Select(x =>
        {
            var g = parts.Where(p => p.AbcClass == a && p.XyzClass == x).ToList();
            return new { cell = a + x, abc = a, xyz = x, skuCount = g.Count, units = g.Sum(p => p.StockQty), costValue = g.Sum(p => p.CostPrice * p.StockQty) };
        })).ToList();

        return new { baseSummary = baseAbc, matrix };
    }

    public async Task<object> ReportFillRateBackorderAsync()
    {
        var baseStockout = await sc.ReportStockoutBackorderAsync();
        var wrLines = await db.WorkshopReqLines.AsNoTracking().Where(l => l.OrgId == Org).ToListAsync();
        var parts = await db.Parts.AsNoTracking().Where(p => p.OrgId == Org).ToListAsync();
        var totalReqLines = Math.Max(1, wrLines.Count);
        var fulfilledFirstTime = wrLines.Count(l => l.IssuedQty >= l.RequestedQty || l.ReservedQty >= l.RequestedQty);
        var fillRatePct = Math.Round(fulfilledFirstTime * 100m / totalReqLines, 1);

        var openPos = await db.PurchaseOrders.AsNoTracking()
            .Where(po => po.OrgId == Org && (po.Status == PurchaseOrderStatus.Approved || po.Status == PurchaseOrderStatus.Ordered || po.Status == PurchaseOrderStatus.PartiallyReceived))
            .OrderBy(po => po.ExpectedDate).Take(20).ToListAsync();
        var cogsProxy = Math.Max(1m, parts.Sum(p => p.CostPrice * Math.Max(1, (int)(p.AduQty * 30))));
        var avgInvCost = Math.Max(1m, parts.Sum(p => p.CostPrice * p.StockQty));
        var turnoverAnnualized = Math.Round((cogsProxy * 12m) / avgInvCost, 2);
        var doi = turnoverAnnualized > 0 ? Math.Round(365m / turnoverAnnualized, 0) : 999m;

        return new { firstTimeFillRatePct = fillRatePct, turnoverAnnualized, doiDays = doi, openPosCount = openPos.Count, openPos, baseStockout };
    }

    public async Task<object> ReportNxtTt200Async(string? warehouse = null, int days = 30)
    {
        var since = DateTime.Now.AddDays(-Math.Clamp(days, 1, 365));
        var pQ = db.Parts.AsNoTracking().Where(p => p.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(warehouse)) pQ = pQ.Where(p => p.WarehouseCode == warehouse.Trim());
        var parts = await pQ.OrderBy(p => p.Sku).ToListAsync();
        var moves = await db.StockMovements.AsNoTracking().Where(m => m.OrgId == Org && m.At >= since).ToListAsync();
        var mvBySku = moves.GroupBy(m => m.Sku, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var rows = parts.Select(p =>
        {
            var list = mvBySku.TryGetValue(p.Sku, out var l) ? l : [];
            var qtyIn = list.Where(x => x.Qty > 0).Sum(x => x.Qty);
            var qtyOut = list.Where(x => x.Qty < 0).Sum(x => Math.Abs(x.Qty));
            var closeQty = p.StockQty;
            var openQty = Math.Max(0, closeQty - qtyIn + qtyOut);
            return new
            {
                p.Sku, p.Name, p.Unit, p.WarehouseCode, p.CostPrice,
                openQty, openValue = openQty * p.CostPrice,
                qtyIn, inValue = qtyIn * p.CostPrice,
                qtyOut, outValue = qtyOut * p.CostPrice,
                closeQty, closeValue = closeQty * p.CostPrice
            };
        }).ToList();

        return new
        {
            periodDays = days,
            totalOpenValue = rows.Sum(r => r.openValue),
            totalInValue = rows.Sum(r => r.inValue),
            totalOutValue = rows.Sum(r => r.outValue),
            totalCloseValue = rows.Sum(r => r.closeValue),
            items = rows
        };
    }

    public async Task<object> ReportB2BRevenueArAsync()
    {
        var dealers = (await db.Dealers.AsNoTracking().Where(d => d.OrgId == Org).ToListAsync()).OrderByDescending(d => d.CurrentDebt).ToList();
        var orders = await db.Orders.AsNoTracking().Where(o => o.OrgId == Org && (o.Status == PartsOrderStatus.Confirmed || o.Status == PartsOrderStatus.Shipped)).ToListAsync();
        var rmas = await db.SalesReturns.AsNoTracking().Where(r => r.OrgId == Org && (r.Status == "Restocked" || r.Status == "CreditIssued")).ToListAsync();

        var totalRevenue = orders.Sum(o => o.Total) - rmas.Sum(r => r.TotalRefund);
        var totalDebt = dealers.Sum(d => d.CurrentDebt);
        var dailyRev = Math.Max(1m, totalRevenue / 30m);
        var dso = Math.Round(totalDebt / dailyRev, 1);

        var dealerRows = dealers.Select(d =>
        {
            var dOrd = orders.Where(o => string.Equals(o.DealerCode, d.DealerCode, StringComparison.OrdinalIgnoreCase)).ToList();
            var rev = dOrd.Sum(o => o.Total);
            var agingBucket = d.CreditStatus == "Blocked" ? ">60 ngày (Quá hạn)" : d.CreditStatus == "Warning" ? "31-60 ngày" : d.CurrentDebt > 0 ? "Trong hạn (1-30d)" : "Sạch nợ";
            return new
            {
                d.DealerCode, d.Name, d.DealerTier, d.CreditLimit, d.CurrentDebt,
                utilizationPct = d.CreditLimit > 0 ? Math.Round(d.CurrentDebt * 100m / d.CreditLimit, 1) : 0m,
                d.CreditStatus, agingBucket, orderCount = dOrd.Count, revenue = rev
            };
        }).ToList();

        return new
        {
            totalNetRevenue = totalRevenue,
            totalReturnsRefund = rmas.Sum(r => r.TotalRefund),
            totalArDebt = totalDebt,
            dsoDays = dso,
            blockedDealers = dealers.Count(d => d.CreditStatus == "Blocked"),
            items = dealerRows
        };
    }

    public async Task<object> ReportVendorWorkshopAsync()
    {
        var suppliers = (await db.Suppliers.AsNoTracking().Where(s => s.OrgId == Org).ToListAsync()).OrderByDescending(s => s.OnTimeRate).ToList();
        var grns = await db.GoodsReceipts.AsNoTracking().Where(g => g.OrgId == Org).ToListAsync();
        var grnLines = await db.GoodsReceiptLines.AsNoTracking().Where(l => l.OrgId == Org).ToListAsync();
        var wrLines = await db.WorkshopReqLines.AsNoTracking().Where(l => l.OrgId == Org).ToListAsync();
        var cores = await db.CoreReturns.AsNoTracking().Where(c => c.OrgId == Org).ToListAsync();
        var counts = await db.CycleCountSheets.AsNoTracking().Where(c => c.OrgId == Org && c.Status == CycleCountStatus.Approved).ToListAsync();

        var totalReceived = grnLines.Sum(l => l.AcceptedQty + l.RejectedQty);
        var iqcDefectPct = totalReceived > 0 ? Math.Round(grnLines.Sum(l => l.RejectedQty) * 100m / totalReceived, 2) : 0m;

        var totalIssued = wrLines.Sum(l => l.IssuedQty);
        var wrReturnPct = totalIssued > 0 ? Math.Round(wrLines.Sum(l => l.ReturnedQty) * 100m / totalIssued, 2) : 0m;

        var coreReq = Math.Max(1, cores.Count);
        var coreRecovered = cores.Count(c => c.Status != "PendingFromTech");
        var coreRecoveryPct = Math.Round(coreRecovered * 100m / coreReq, 1);

        var totalShrinkageVal = Math.Abs(counts.Sum(c => c.TotalVarianceValue));

        return new
        {
            avgVendorOtifPct = suppliers.Count > 0 ? Math.Round(suppliers.Average(s => s.OnTimeRate), 1) : 95m,
            iqcDefectPct,
            workshopReturnRatePct = wrReturnPct,
            coreRecoveryRatePct = coreRecoveryPct,
            totalCycleShrinkageValue = totalShrinkageVal,
            grn3WayBlockedCount = grns.Count(g => g.MatchStatus == "DiscrepancyBlocked"),
            suppliers,
            cores
        };
    }
}
