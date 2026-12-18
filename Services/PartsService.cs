using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;

namespace MiniParts.Services;

public record AddPartDto(
    string Sku,
    string Name,
    string? Unit,
    decimal Price,
    int StockQty,
    string? OemCode = null,
    string? Category = null,
    string? LocationBin = null,
    decimal? CostPrice = null,
    int? MinStock = null,
    string? CompatibleModels = null,
    string? WarehouseCode = null,
    int? MaxStock = null,
    int? ReorderPoint = null,
    int? VatRate = null,
    int? LeadTimeDays = null,
    string? AbcClass = null,
    bool? RequiresCoreReturn = null,
    bool? IsHazmat = null,
    string? PreferredSupplierCode = null,
    string? SupersededBySku = null,
    string? ImageUrl = null);

public record AdjustStockDto(int Delta, string? RefNo = null, string? Note = null);
public record StockTxDto(int Qty, string? RefNo = null, string? Note = null, string? CreatedBy = null, string? WarehouseCode = null);
public record OrderLineDto(string Sku, int Qty);
public record CreateOrderDto(string DealerCode, List<OrderLineDto> Lines, string? OrderNo = null, string? Note = null, string? OrderType = "Stock", string? PriceListCode = null);

public interface IPartsService
{
    Task<object> AddPartAsync(AddPartDto dto);
    Task<bool> DeletePartAsync(string sku);
    Task<object> ListPartsAsync(string? q, string? category = null, bool? lowStockOnly = null, string? warehouse = null, string? abc = null, int page = 1, int pageSize = 500);
    Task<object?> PartDetailAsync(string sku);
    Task<object?> AdjustStockAsync(string sku, int delta, string? refNo = null, string? note = null);
    Task<object?> StockInAsync(string sku, StockTxDto dto);
    Task<object?> StockOutAsync(string sku, StockTxDto dto);
    Task<object> StockCardAsync(string? sku, int take = 100, string? movementType = null, string? warehouse = null, int page = 1, int pageSize = 500);
    Task<object> ReorderAlertsAsync();
    Task<object> StatsAsync();
    Task<object> CreateOrderAsync(CreateOrderDto dto);
    Task<object?> ConfirmOrderAsync(string orderNo, bool allowBackorder = false);
    Task<object?> ShipOrderAsync(string orderNo);
    Task<object?> CancelOrderAsync(string orderNo);
    Task<object> ListOrdersAsync(string? status, string? dealer);
    Task<object?> OrderDetailAsync(string orderNo);
}

public sealed class PartsService(
    AppDbContext db,
    ITenantContext tenant,
    IActorContext? actor = null,
    IInventoryLedgerService? ledger = null,
    IAuditTrailService? audit = null) : IPartsService
{
    private Guid Org => tenant.OrgId;
    private readonly IActorContext _actor = actor ?? new ActorContext();
    private readonly IInventoryLedgerService _ledger = ledger ?? new InventoryLedgerService(db, tenant, actor ?? new ActorContext());
    private readonly IAuditTrailService _audit = audit ?? new AuditTrailService(db, tenant, actor ?? new ActorContext());

    private void RecordMove(Part p, string type, int delta, string? refNo, string? note, string? by = null, string? warehouseCode = null)
    {
        var now = DateTime.Now;
        p.LastMovedAt = now;
        db.StockMovements.Add(new StockMovement
        {
            OrgId = Org, Sku = p.Sku, PartName = p.Name, MovementType = type,
            Qty = delta, BalanceAfter = p.StockQty, UnitCost = p.CostPrice, RefNo = refNo,
            WarehouseCode = string.IsNullOrWhiteSpace(warehouseCode) ? (string.IsNullOrWhiteSpace(p.WarehouseCode) ? "KHO-PT01" : p.WarehouseCode) : warehouseCode.Trim(),
            BinCode = p.LocationBin, Note = note, CreatedBy = by ?? "Hệ thống", At = now
        });
    }

    private static object MapPart(Part p) => new
    {
        p.Id, p.Sku, p.OemCode, p.Name, p.Category, p.Unit, p.WarehouseCode, p.LocationBin,
        p.CompatibleModels, p.PreferredSupplierCode, p.SupersededBySku,
        p.CostPrice, p.Price, p.VatRate, p.StockQty, p.ReservedQty,
        availableQty = Math.Max(0, p.StockQty - p.ReservedQty),
        p.MinStock, p.MaxStock, p.ReorderPoint, p.LeadTimeDays, p.AbcClass, p.XyzClass, p.AduQty, p.SafetyStock,
        p.RequiresCoreReturn, p.IsHazmat, p.ImageUrl,
        lowStock = p.StockQty <= p.MinStock,
        reorderTriggered = (p.StockQty - p.ReservedQty) <= p.ReorderPoint,
        costValue = p.CostPrice * p.StockQty,
        stockValue = p.Price * p.StockQty,
        p.LastMovedAt, p.UpdatedAt
    };

    // Chỉ nhận URL nội bộ hoặc https, tối đa 500 ký tự; rỗng = gỡ ảnh.
    private static string? CleanImageUrl(string? u)
    {
        u = u?.Trim();
        if (string.IsNullOrEmpty(u)) return null;
        if (u.Length > 500 || !(u.StartsWith("/api/v1/media/") || u.StartsWith("https://")))
            throw new InvalidOperationException("ImageUrl không hợp lệ.");
        return u;
    }

    public async Task<object> AddPartAsync(AddPartDto dto)
    {
        if (dto.Price < 0) throw new InvalidOperationException("Giá bán không được âm.");
        if (dto.CostPrice < 0) throw new InvalidOperationException("Giá vốn không được âm.");
        if (dto.StockQty < 0) throw new InvalidOperationException("Số lượng tồn không được âm.");
        var sku = dto.Sku.Trim().ToUpperInvariant();
        await using var tx = await db.Database.BeginTransactionAsync();
        var p = await db.Parts.FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == sku);
        object? beforeSnap = p is null ? null : AuditTrailService.BuildPartAuditSnapshot(p);
        var isCreate = p is null;
        if (p is null)
        {
            var min = Math.Max(0, dto.MinStock ?? 10);
            var max = Math.Max(min + 10, dto.MaxStock ?? Math.Max(100, min * 4));
            var rop = Math.Max(min, dto.ReorderPoint ?? (int)Math.Ceiling(min * 1.4m));
            p = new Part
            {
                OrgId = Org, Sku = sku, OemCode = dto.OemCode?.Trim(), Name = dto.Name.Trim(),
                Category = string.IsNullOrWhiteSpace(dto.Category) ? "Bảo dưỡng" : dto.Category.Trim(),
                Unit = string.IsNullOrWhiteSpace(dto.Unit) ? "Cái" : dto.Unit.Trim(),
                WarehouseCode = string.IsNullOrWhiteSpace(dto.WarehouseCode) ? "KHO-PT01" : dto.WarehouseCode.Trim().ToUpperInvariant(),
                LocationBin = dto.LocationBin?.Trim(),
                CompatibleModels = dto.CompatibleModels?.Trim(),
                PreferredSupplierCode = dto.PreferredSupplierCode?.Trim(),
                SupersededBySku = dto.SupersededBySku?.Trim().ToUpperInvariant(),
                CostPrice = dto.CostPrice ?? Math.Round(dto.Price * 0.72m, 0),
                Price = dto.Price,
                VatRate = dto.VatRate is 8 or 10 ? dto.VatRate.Value : 8,
                StockQty = dto.StockQty, MinStock = min, MaxStock = max, ReorderPoint = rop,
                LeadTimeDays = Math.Max(1, dto.LeadTimeDays ?? 5),
                AbcClass = dto.AbcClass is "A" or "B" or "C" ? dto.AbcClass : "B",
                RequiresCoreReturn = dto.RequiresCoreReturn ?? false,
                IsHazmat = dto.IsHazmat ?? false,
                ImageUrl = CleanImageUrl(dto.ImageUrl),
                LastMovedAt = dto.StockQty > 0 ? DateTime.Now : null,
                UpdatedAt = DateTime.Now
            };
            db.Parts.Add(p);
            await db.SaveChangesAsync();
            await _ledger.EnsurePartSeededInBinAsync(p, p.WarehouseCode, p.LocationBin);
            if (p.StockQty > 0) RecordMove(p, "IN", p.StockQty, "NK-MOI", "Khởi tạo tồn kho SKU mới", _actor.ActorId);
        }
        else
        {
            p.Name = dto.Name.Trim();
            if (dto.OemCode != null) p.OemCode = string.IsNullOrWhiteSpace(dto.OemCode) ? null : dto.OemCode.Trim();
            if (!string.IsNullOrWhiteSpace(dto.Category)) p.Category = dto.Category.Trim();
            if (!string.IsNullOrWhiteSpace(dto.Unit)) p.Unit = dto.Unit.Trim();
            if (!string.IsNullOrWhiteSpace(dto.WarehouseCode)) p.WarehouseCode = dto.WarehouseCode.Trim().ToUpperInvariant();
            if (dto.LocationBin != null) p.LocationBin = string.IsNullOrWhiteSpace(dto.LocationBin) ? null : dto.LocationBin.Trim();
            if (dto.CompatibleModels != null) p.CompatibleModels = string.IsNullOrWhiteSpace(dto.CompatibleModels) ? null : dto.CompatibleModels.Trim();
            if (dto.PreferredSupplierCode != null) p.PreferredSupplierCode = string.IsNullOrWhiteSpace(dto.PreferredSupplierCode) ? null : dto.PreferredSupplierCode.Trim();
            if (dto.SupersededBySku != null) p.SupersededBySku = string.IsNullOrWhiteSpace(dto.SupersededBySku) ? null : dto.SupersededBySku.Trim().ToUpperInvariant();
            if (dto.VatRate is 8 or 10) p.VatRate = dto.VatRate.Value;
            if (dto.MinStock.HasValue) p.MinStock = Math.Max(0, dto.MinStock.Value);
            if (dto.MaxStock.HasValue) p.MaxStock = Math.Max(p.MinStock, dto.MaxStock.Value);
            if (dto.ReorderPoint.HasValue) p.ReorderPoint = Math.Max(0, dto.ReorderPoint.Value);
            if (dto.LeadTimeDays.HasValue) p.LeadTimeDays = Math.Max(1, dto.LeadTimeDays.Value);
            if (dto.AbcClass is "A" or "B" or "C") p.AbcClass = dto.AbcClass;
            if (dto.RequiresCoreReturn.HasValue) p.RequiresCoreReturn = dto.RequiresCoreReturn.Value;
            if (dto.IsHazmat.HasValue) p.IsHazmat = dto.IsHazmat.Value;
            if (dto.ImageUrl != null) p.ImageUrl = CleanImageUrl(dto.ImageUrl);
            p.Price = dto.Price;
            // P0.7: Khóa sửa trực tiếp StockQty & CostPrice từ form danh mục Master (phải đi qua phiếu Nhập/Điều chỉnh/Kiểm kê)
            if (!_actor.IsHttpRequest)
            {
                if (dto.CostPrice.HasValue) p.CostPrice = dto.CostPrice.Value;
            }
            p.UpdatedAt = DateTime.Now;
        }
        await db.SaveChangesAsync();
        var afterSnap = AuditTrailService.BuildPartAuditSnapshot(p);
        await _audit.RecordAuditAsync(
            "Part",
            p.Sku,
            p.Name,
            isCreate ? "Create" : "Update",
            isCreate ? "Tạo mới phụ tùng OEM" : "Cập nhật thông tin phụ tùng",
            beforeSnap,
            afterSnap,
            isCreate ? $"Khởi tạo SKU {p.Sku}" : $"Cập nhật hồ sơ phụ tùng {p.Sku}");
        await tx.CommitAsync();
        return MapPart(p);
    }

    public async Task<bool> DeletePartAsync(string sku)
    {
        sku = sku.Trim().ToUpperInvariant();
        var p = await db.Parts.FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == sku);
        if (p is null) return false;
        if (p.ReservedQty > 0)
            throw new InvalidOperationException($"Không thể xóa {sku} vì đang có {p.ReservedQty} {p.Unit} giữ chỗ cho Xưởng/Đơn hàng.");
        var beforeSnap = AuditTrailService.BuildPartAuditSnapshot(p);
        var name = p.Name;
        db.Parts.Remove(p);
        await db.SaveChangesAsync();
        await _audit.RecordAuditAsync("Part", sku, name, "Delete", "Xóa phụ tùng khỏi danh mục", beforeSnap, null, $"Đã xóa SKU {sku}");
        return true;
    }

    public async Task<object> ListPartsAsync(string? q, string? category = null, bool? lowStockOnly = null, string? warehouse = null, string? abc = null, int page = 1, int pageSize = 500)
    {
        var query = db.Parts.AsNoTracking().Where(p => p.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            query = db.Database.IsNpgsql()
                ? query.Where(p => EF.Functions.ILike(p.Sku, kw) || EF.Functions.ILike(p.Name, kw) || (p.OemCode != null && EF.Functions.ILike(p.OemCode, kw)) || (p.CompatibleModels != null && EF.Functions.ILike(p.CompatibleModels, kw)))
                : query.Where(p => EF.Functions.Like(p.Sku, kw) || EF.Functions.Like(p.Name, kw) || (p.OemCode != null && EF.Functions.Like(p.OemCode, kw)) || (p.CompatibleModels != null && EF.Functions.Like(p.CompatibleModels, kw)));
        }
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(p => p.Category == category.Trim());
        if (!string.IsNullOrWhiteSpace(warehouse)) query = query.Where(p => p.WarehouseCode == warehouse.Trim());
        if (!string.IsNullOrWhiteSpace(abc)) query = query.Where(p => p.AbcClass == abc.Trim().ToUpperInvariant());
        if (lowStockOnly == true) query = query.Where(p => p.StockQty <= p.MinStock);

        var totalCount = await query.CountAsync();
        pageSize = Math.Clamp(pageSize, 1, 500);
        page = Math.Max(1, page);
        var rows = await query.AsNoTracking().OrderBy(p => p.Sku).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var items = rows.Select(MapPart).ToList();
        return new { count = items.Count, totalCount, page, pageSize, totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize)), items };
    }

    public async Task<object?> PartDetailAsync(string sku)
    {
        sku = sku.Trim().ToUpperInvariant();
        var p = await db.Parts.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == sku);
        if (p is null) return null;
        var moves = await db.StockMovements.AsNoTracking().Where(m => m.OrgId == Org && m.Sku == sku).OrderByDescending(m => m.Id).Take(50)
            .Select(m => new { m.Id, m.MovementType, m.Qty, m.BalanceAfter, m.UnitCost, m.RefNo, m.WarehouseCode, m.BinCode, m.Note, m.CreatedBy, m.At }).ToListAsync();
        return new
        {
            p.Id, p.Sku, p.OemCode, p.Name, p.Category, p.Unit, p.WarehouseCode, p.LocationBin,
            p.CompatibleModels, p.PreferredSupplierCode, p.SupersededBySku,
            p.CostPrice, p.Price, p.VatRate, p.StockQty, p.ReservedQty,
            availableQty = Math.Max(0, p.StockQty - p.ReservedQty),
            p.MinStock, p.MaxStock, p.ReorderPoint, p.LeadTimeDays, p.AbcClass,
            p.RequiresCoreReturn, p.IsHazmat, p.ImageUrl,
            lowStock = p.StockQty <= p.MinStock,
            costValue = p.CostPrice * p.StockQty,
            stockValue = p.Price * p.StockQty,
            p.LastMovedAt, p.CreatedAt, p.UpdatedAt, movements = moves
        };
    }

    public async Task<object?> AdjustStockAsync(string sku, int delta, string? refNo = null, string? note = null)
    {
        sku = sku.Trim().ToUpperInvariant();
        await using var tx = await db.Database.BeginTransactionAsync();
        var p = await db.Parts.FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == sku);
        if (p is null) return null;
        var adjustValue = Math.Abs(delta) * p.CostPrice;
        if (_actor.IsHttpRequest && adjustValue > 2_000_000m)
            _actor.EnsureRole("Điều chỉnh tồn kho giá trị lớn (> 2 triệu)", "Admin", "WarehouseManager", "ChiefAccountant");

        var beforeSnap = new { p.Sku, p.StockQty, p.ReservedQty, p.WarehouseCode, p.LocationBin };
        var docRef = string.IsNullOrWhiteSpace(refNo) ? await _ledger.NextSequenceAsync("ADJ") : refNo.Trim();
        await _ledger.ApplyStockAsync(
            p, p.WarehouseCode, p.LocationBin, "DEFAULT", "Good",
            qtyDelta: delta, reservedDelta: 0,
            movementType: delta >= 0 ? "IN" : "OUT",
            unitCost: p.CostPrice, refNo: docRef, note: note ?? "Điều chỉnh tồn kho");
        var afterSnap = new { p.Sku, p.StockQty, p.ReservedQty, p.WarehouseCode, p.LocationBin };
        await _audit.RecordAuditAsync("Part", p.Sku, p.Name, "AdjustStock", "Điều chỉnh tồn kho", beforeSnap, afterSnap, $"{docRef}: {note ?? "Điều chỉnh tồn kho"}");
        await tx.CommitAsync();
        return new { p.Sku, p.StockQty, lowStock = p.StockQty <= p.MinStock };
    }

    public async Task<object?> StockInAsync(string sku, StockTxDto dto)
    {
        if (dto.Qty <= 0) throw new InvalidOperationException("Số lượng nhập kho phải > 0.");
        sku = sku.Trim().ToUpperInvariant();
        await using var tx = await db.Database.BeginTransactionAsync();
        var p = await db.Parts.FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == sku);
        if (p is null) return null;
        var wh = string.IsNullOrWhiteSpace(dto.WarehouseCode) ? p.WarehouseCode : dto.WarehouseCode.Trim().ToUpperInvariant();
        await _ledger.EnsureWarehouseScopeAsync(wh, requireApprove: false);
        var beforeSnap = new { p.Sku, p.StockQty, p.ReservedQty, p.WarehouseCode, p.LocationBin };
        var refNo = string.IsNullOrWhiteSpace(dto.RefNo) ? await _ledger.NextSequenceAsync("NK") : dto.RefNo.Trim();
        await _ledger.ApplyStockAsync(p, wh, p.LocationBin, "DEFAULT", "Good", dto.Qty, 0, "IN", p.CostPrice, refNo, dto.Note ?? "Nhập kho phụ tùng");
        var afterSnap = new { p.Sku, p.StockQty, p.ReservedQty, p.WarehouseCode, p.LocationBin };
        await _audit.RecordAuditAsync("Part", p.Sku, p.Name, "AdjustStock", $"Nhập kho +{dto.Qty}", beforeSnap, afterSnap, $"{refNo}: {dto.Note ?? "Nhập kho phụ tùng"}");
        await tx.CommitAsync();
        return new { p.Sku, p.Name, added = dto.Qty, p.StockQty, refNo, lowStock = p.StockQty <= p.MinStock };
    }

    public async Task<object?> StockOutAsync(string sku, StockTxDto dto)
    {
        if (dto.Qty <= 0) throw new InvalidOperationException("Số lượng xuất kho phải > 0.");
        sku = sku.Trim().ToUpperInvariant();
        await using var tx = await db.Database.BeginTransactionAsync();
        var p = await db.Parts.FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == sku);
        if (p is null) return null;
        var wh = string.IsNullOrWhiteSpace(dto.WarehouseCode) ? p.WarehouseCode : dto.WarehouseCode.Trim().ToUpperInvariant();
        await _ledger.EnsureWarehouseScopeAsync(wh, requireApprove: false);
        var beforeSnap = new { p.Sku, p.StockQty, p.ReservedQty, p.WarehouseCode, p.LocationBin };
        var refNo = string.IsNullOrWhiteSpace(dto.RefNo) ? await _ledger.NextSequenceAsync("XK") : dto.RefNo.Trim();
        await _ledger.ApplyStockAsync(p, wh, p.LocationBin, "DEFAULT", "Good", -dto.Qty, 0, "OUT", p.CostPrice, refNo, dto.Note ?? "Xuất kho phụ tùng");
        var afterSnap = new { p.Sku, p.StockQty, p.ReservedQty, p.WarehouseCode, p.LocationBin };
        await _audit.RecordAuditAsync("Part", p.Sku, p.Name, "AdjustStock", $"Xuất kho -{dto.Qty}", beforeSnap, afterSnap, $"{refNo}: {dto.Note ?? "Xuất kho phụ tùng"}");
        await tx.CommitAsync();
        return new { p.Sku, p.Name, issued = dto.Qty, p.StockQty, refNo, lowStock = p.StockQty <= p.MinStock };
    }

    public async Task<object> StockCardAsync(string? sku, int take = 100, string? movementType = null, string? warehouse = null, int page = 1, int pageSize = 500)
    {
        var q = db.StockMovements.AsNoTracking().Where(m => m.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(sku)) { var s = sku.Trim().ToUpperInvariant(); q = q.Where(m => m.Sku.Contains(s)); }
        if (!string.IsNullOrWhiteSpace(movementType)) q = q.Where(m => m.MovementType == movementType.Trim());
        if (!string.IsNullOrWhiteSpace(warehouse)) q = q.Where(m => m.WarehouseCode == warehouse.Trim());

        var totalCount = await q.CountAsync();
        var effectiveTake = Math.Clamp(take, 1, 500);
        var effectiveSize = Math.Clamp(pageSize, 1, 500);
        page = Math.Max(1, page);
        var items = await q.OrderByDescending(m => m.Id)
            .Skip((page - 1) * effectiveSize)
            .Take(Math.Min(effectiveTake, effectiveSize))
            .Select(m => new { m.Id, m.Sku, m.PartName, m.MovementType, m.Qty, m.BalanceAfter, m.UnitCost, m.RefNo, m.WarehouseCode, m.BinCode, m.Note, m.CreatedBy, m.At })
            .ToListAsync();
        return new { count = items.Count, totalCount, page, pageSize = effectiveSize, totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)effectiveSize)), items };
    }

    public async Task<object> ReorderAlertsAsync()
    {
        var onOrderBySku = await db.PurchaseOrderLines.AsNoTracking()
            .Join(db.PurchaseOrders.AsNoTracking().Where(po => po.OrgId == Org && (po.Status == PurchaseOrderStatus.Approved || po.Status == PurchaseOrderStatus.Ordered || po.Status == PurchaseOrderStatus.PartiallyReceived)),
                l => l.PurchaseOrderId, po => po.Id, (l, po) => new { l.Sku, Pending = l.OrderedQty - l.ReceivedQty })
            .GroupBy(x => x.Sku)
            .Select(g => new { Sku = g.Key, Qty = g.Sum(x => x.Pending) })
            .ToDictionaryAsync(x => x.Sku, x => x.Qty, StringComparer.OrdinalIgnoreCase);

        var items = (await db.Parts.AsNoTracking().Where(p => p.OrgId == Org && (p.StockQty <= p.MinStock || (p.StockQty - p.ReservedQty) <= p.ReorderPoint))
            .OrderBy(p => p.StockQty).ToListAsync())
            .Select(p =>
            {
                var onOrder = onOrderBySku.TryGetValue(p.Sku, out var q) ? q : 0;
                var available = Math.Max(0, p.StockQty - p.ReservedQty);
                var netPosition = available + onOrder;
                var suggested = Math.Max(10, Math.Max(p.MaxStock - netPosition, p.MinStock * 2 - p.StockQty));
                return new
                {
                    p.Sku, p.OemCode, p.Name, p.Category, p.Unit, p.WarehouseCode, p.LocationBin,
                    p.PreferredSupplierCode, p.AbcClass, p.LeadTimeDays,
                    p.StockQty, p.ReservedQty, availableQty = available, onOrderQty = onOrder,
                    p.MinStock, p.MaxStock, p.ReorderPoint,
                    deficit = Math.Max(0, p.MinStock - p.StockQty),
                    suggestedOrderQty = Math.Max(1, suggested),
                    p.CostPrice, estimatedCost = Math.Max(1, suggested) * p.CostPrice
                };
            }).ToList();
        return new { count = items.Count, items };
    }

    public async Task<object> StatsAsync()
    {
        var parts = await db.Parts.AsNoTracking().Where(p => p.OrgId == Org).ToListAsync();
        var orders = await db.Orders.AsNoTracking().Where(o => o.OrgId == Org).ToListAsync();
        var pos = await db.PurchaseOrders.AsNoTracking().Where(p => p.OrgId == Org).ToListAsync();
        var wreqs = await db.WorkshopRequisitions.AsNoTracking().Where(w => w.OrgId == Org).ToListAsync();
        var trfs = await db.StockTransfers.AsNoTracking().Where(t => t.OrgId == Org).ToListAsync();
        var ccs = await db.CycleCountSheets.AsNoTracking().Where(c => c.OrgId == Org).ToListAsync();

        var byCategory = parts.GroupBy(p => p.Category)
            .Select(g => new
            {
                category = g.Key,
                count = g.Count(),
                qty = g.Sum(x => x.StockQty),
                costValue = g.Sum(x => x.CostPrice * x.StockQty),
                sellValue = g.Sum(x => x.Price * x.StockQty)
            })
            .OrderByDescending(x => x.qty)
            .ToList();

        var byAbc = parts.GroupBy(p => p.AbcClass)
            .Select(g => new { abcClass = g.Key, count = g.Count(), qty = g.Sum(x => x.StockQty), costValue = g.Sum(x => x.CostPrice * x.StockQty) })
            .OrderBy(x => x.abcClass).ToList();

        return new
        {
            totalSkus = parts.Count,
            totalUnits = parts.Sum(p => p.StockQty),
            reservedUnits = parts.Sum(p => p.ReservedQty),
            inventoryCostValue = parts.Sum(p => p.CostPrice * p.StockQty),
            inventoryValue = parts.Sum(p => p.Price * p.StockQty),
            lowStockCount = parts.Count(p => p.StockQty <= p.MinStock),
            outOfStockCount = parts.Count(p => p.StockQty == 0),
            ordersTotal = orders.Count,
            ordersDraft = orders.Count(o => o.Status == PartsOrderStatus.Draft),
            ordersConfirmed = orders.Count(o => o.Status == PartsOrderStatus.Confirmed),
            ordersShipped = orders.Count(o => o.Status == PartsOrderStatus.Shipped),
            poOpenCount = pos.Count(p => p.Status is PurchaseOrderStatus.Draft or PurchaseOrderStatus.Approved or PurchaseOrderStatus.Ordered or PurchaseOrderStatus.PartiallyReceived),
            workshopOpenCount = wreqs.Count(w => w.Status is WorkshopReqStatus.Requested or WorkshopReqStatus.Reserved),
            transfersInTransitCount = trfs.Count(t => t.Status == StockTransferStatus.InTransit),
            cycleCountsOpenCount = ccs.Count(c => c.Status is CycleCountStatus.Scheduled or CycleCountStatus.Counting or CycleCountStatus.Submitted),
            byCategory,
            byAbc
        };
    }

    public async Task<object> CreateOrderAsync(CreateOrderDto dto)
    {
        if (dto.Lines is null || dto.Lines.Count == 0) throw new InvalidOperationException("Đơn phải có ít nhất 1 dòng.");
        var dealerCode = dto.DealerCode.Trim().ToUpperInvariant();
        var orderType = string.IsNullOrWhiteSpace(dto.OrderType) ? "Stock" : dto.OrderType.Trim();
        if (orderType is not ("Stock" or "VOR" or "Warranty" or "Campaign")) orderType = "Stock";

        // P1: Tự động đổi mã thay thế (Supersession Chain) khi đặt hàng
        var resolvedLines = new List<(string OriginalSku, string ResolvedSku, int Qty)>();
        foreach (var l in dto.Lines)
        {
            var orig = l.Sku.Trim().ToUpperInvariant();
            var latest = await _ledger.ResolveLatestSkuAsync(orig);
            resolvedLines.Add((orig, latest, Math.Max(1, l.Qty)));
        }

        var skus = resolvedLines.Select(l => l.ResolvedSku).Distinct().ToList();
        var parts = await db.Parts.Where(p => p.OrgId == Org && skus.Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);
        var missing = skus.Except(parts.Keys).ToList();
        if (missing.Count > 0) throw new InvalidOperationException("SKU không tồn tại: " + string.Join(", ", missing));

        var orderNo = string.IsNullOrWhiteSpace(dto.OrderNo) ? await _ledger.NextSequenceAsync("SO") : dto.OrderNo!.Trim();
        await using var tx = await db.Database.BeginTransactionAsync();
        var order = new PartsOrder
        {
            OrgId = Org, OrderNo = orderNo, DealerCode = dealerCode, OrderType = orderType,
            PriceListCode = dto.PriceListCode, Status = PartsOrderStatus.Draft,
            CreatedBy = _actor.ActorId, Note = dto.Note?.Trim()
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        decimal subtotal = 0, discountTotal = 0, total = 0;
        var substitutions = new List<string>();
        foreach (var l in resolvedLines)
        {
            var p = parts[l.ResolvedSku];
            // P1: Áp bảng giá & chiết khấu theo bậc đại lý
            var resolvedPrice = await _ledger.ResolveEffectivePriceAsync(p.Sku, dealerCode, l.Qty, dto.PriceListCode);
            if (string.IsNullOrWhiteSpace(order.PriceListCode)) order.PriceListCode = resolvedPrice.PriceListCode;
            var lineList = resolvedPrice.ListPrice * l.Qty;
            var lineTotal = resolvedPrice.NetPrice * l.Qty;
            subtotal += lineList;
            discountTotal += Math.Max(0, lineList - lineTotal);
            total += lineTotal;
            if (!string.Equals(l.OriginalSku, l.ResolvedSku, StringComparison.OrdinalIgnoreCase))
                substitutions.Add($"{l.OriginalSku} → {l.ResolvedSku}");

            db.OrderLines.Add(new PartsOrderLine
            {
                OrgId = Org, OrderId = order.Id, Sku = p.Sku, OriginalSku = l.OriginalSku, Name = p.Name,
                Qty = l.Qty, ListPrice = resolvedPrice.ListPrice, DiscountPct = resolvedPrice.DiscountPct,
                UnitPrice = resolvedPrice.NetPrice, LineTotal = lineTotal
            });
        }
        order.Subtotal = subtotal;
        order.DiscountTotal = discountTotal;
        order.Total = total;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { order.OrderNo, order.DealerCode, order.OrderType, order.PriceListCode, order.Subtotal, order.DiscountTotal, order.Total, lines = resolvedLines.Count, substitutions, status = order.Status.ToString() };
    }

    public async Task<object?> ConfirmOrderAsync(string orderNo, bool allowBackorder = false)
    {
        orderNo = orderNo.Trim();
        await _ledger.EnsurePeriodOpenAsync(DateTime.Now);
        await using var tx = await db.Database.BeginTransactionAsync();
        var order = await db.Orders.FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == orderNo);
        if (order is null || order.Status != PartsOrderStatus.Draft) return null;

        var dealer = await db.Dealers.FirstOrDefaultAsync(d => d.OrgId == Org && d.DealerCode == order.DealerCode);
        if (dealer != null && !order.CreditOverrideApproved)
        {
            // P0.6: Kiểm tra nợ quá hạn thực tế từ bảng SalesInvoices
            var overdueCutoff = DateTime.Now.AddDays(-Math.Max(0, dealer.MaxOverdueDays));
            var overdueInv = await db.SalesInvoices.AsNoTracking()
                .Where(i => i.OrgId == Org && i.DealerCode == dealer.DealerCode && i.Status != "Paid" && i.DueDate < overdueCutoff)
                .OrderBy(i => i.DueDate)
                .FirstOrDefaultAsync();
            if (overdueInv is not null)
                throw new InvalidOperationException($"Đại lý {dealer.DealerCode} đang có hóa đơn quá hạn {overdueInv.InvoiceNo} (hạn {overdueInv.DueDate:dd/MM/yyyy}, vượt MaxOverdueDays={dealer.MaxOverdueDays} ngày). Cần Kế toán trưởng duyệt Credit Override.");

            if (dealer.CreditStatus == "Blocked" || dealer.CurrentDebt + order.Total > dealer.CreditLimit)
                throw new InvalidOperationException($"Đơn {orderNo} vượt hạn mức công nợ đại lý {order.DealerCode} (Nợ hiện tại {dealer.CurrentDebt:N0} + Đơn {order.Total:N0} > Hạn mức {dealer.CreditLimit:N0}). Cần Kế toán trưởng duyệt Credit Override.");
        }

        var lines = await db.OrderLines.Where(l => l.OrgId == Org && l.OrderId == order.Id).ToListAsync();
        var parts = await db.Parts.Where(p => p.OrgId == Org && lines.Select(x => x.Sku).Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);

        if (!allowBackorder)
        {
            var shortage = lines.Where(l => !parts.ContainsKey(l.Sku) || (parts[l.Sku].StockQty - parts[l.Sku].ReservedQty) < l.Qty)
                .Select(l => $"{l.Sku} (cần {l.Qty}, khả dụng {(parts.TryGetValue(l.Sku, out var pp) ? Math.Max(0, pp.StockQty - pp.ReservedQty) : 0)})").ToList();
            if (shortage.Count > 0) throw new InvalidOperationException("Thiếu tồn khả dụng: " + string.Join("; ", shortage));
        }

        int priorityRank = order.OrderType switch { "VOR" => 1, "Warranty" => 2, "Campaign" => 3, _ => 4 };
        decimal totalCogs = 0m;
        int backorderCount = 0;

        foreach (var l in lines)
        {
            var p = parts[l.Sku];
            var avail = Math.Max(0, p.StockQty - p.ReservedQty);
            var shipNow = allowBackorder ? Math.Min(l.Qty, avail) : l.Qty;
            var boQty = l.Qty - shipNow;
            l.AllocatedQty = shipNow;
            l.DeliveredQty = shipNow;
            l.BackorderQty = boQty;

            if (shipNow > 0)
            {
                await _ledger.ApplyStockAsync(p, p.WarehouseCode, p.LocationBin, "DEFAULT", "Good", -shipNow, 0, "ORDER_OUT", p.CostPrice, order.OrderNo, $"Xuất theo đơn đại lý {order.DealerCode} ({order.OrderType})");
                totalCogs += p.CostPrice * shipNow;
            }
            if (boQty > 0)
            {
                backorderCount++;
                db.BackorderAllocations.Add(new BackorderAllocation
                {
                    OrgId = Org, OrderNo = order.OrderNo, DealerCode = order.DealerCode, OrderType = order.OrderType,
                    PriorityRank = priorityRank, WarehouseCode = p.WarehouseCode, PartSku = p.Sku, PartName = p.Name,
                    RequestedQty = boQty, AllocatedQty = 0, RemainingQty = boQty, Status = "Open", CreatedAt = DateTime.Now
                });
            }
        }

        if (dealer != null) dealer.CurrentDebt += order.Total;
        var invNo = await _ledger.NextSequenceAsync("INV");
        var vatAmt = Math.Round(order.Total * 0.08m, 0);
        db.SalesInvoices.Add(new SalesInvoice
        {
            OrgId = Org, InvoiceNo = invNo, OrderNo = order.OrderNo, DealerCode = order.DealerCode,
            Subtotal = order.Total, VatAmount = vatAmt, TotalAmount = order.Total + vatAmt,
            PaidAmount = 0, CreditApplied = 0, IssuedAt = DateTime.Now,
            DueDate = DateTime.Now.AddDays(dealer?.MaxOverdueDays ?? 30), Status = "Unpaid"
        });
        order.InvoiceNo = invNo;
        order.Status = PartsOrderStatus.Confirmed;
        order.ConfirmedAt = DateTime.Now;
        await db.SaveChangesAsync();

        // P1: Tự động sinh bút toán Kế toán Doanh thu (131 / 511 + 3331) & Giá vốn (632 / 156)
        if (order.Total > 0)
        {
            await _ledger.PostJournalAsync("B2B_SALE", order.OrderNo, "131", "511", order.Total, $"Doanh thu bán phụ tùng B2B {order.OrderNo} ({order.DealerCode})");
            if (vatAmt > 0) await _ledger.PostJournalAsync("B2B_SALE_VAT", order.OrderNo, "131", "3331", vatAmt, $"Thuế GTGT đầu ra {invNo}");
        }
        if (totalCogs > 0)
            await _ledger.PostJournalAsync("B2B_COGS", order.OrderNo, "632", "156", totalCogs, $"Giá vốn xuất bán đơn {order.OrderNo}");

        await tx.CommitAsync();
        return new { order.OrderNo, status = order.Status.ToString(), order.Total, order.InvoiceNo, backorderCount, order.ConfirmedAt };
    }

    public async Task<object?> ShipOrderAsync(string orderNo)
    {
        orderNo = orderNo.Trim();
        var order = await db.Orders.FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == orderNo);
        if (order is null || order.Status != PartsOrderStatus.Confirmed) return null;
        order.Status = PartsOrderStatus.Shipped; order.ShippedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return new { order.OrderNo, status = order.Status.ToString(), order.ShippedAt };
    }

    public async Task<object?> CancelOrderAsync(string orderNo)
    {
        orderNo = orderNo.Trim();
        await using var tx = await db.Database.BeginTransactionAsync();
        var order = await db.Orders.FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == orderNo);
        if (order is null) return null;
        if (order.Status is PartsOrderStatus.Shipped or PartsOrderStatus.Cancelled)
            throw new InvalidOperationException($"Đơn {order.OrderNo} ở trạng thái {order.Status} — không thể hủy.");
        if (order.Status == PartsOrderStatus.Confirmed)
        {
            var lines = await db.OrderLines.Where(l => l.OrgId == Org && l.OrderId == order.Id).AsNoTracking().ToListAsync();
            var parts = await db.Parts.Where(p => p.OrgId == Org && lines.Select(x => x.Sku).Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);
            foreach (var l in lines)
            {
                var restoreQty = l.DeliveredQty > 0 ? l.DeliveredQty : l.Qty;
                if (restoreQty > 0 && parts.TryGetValue(l.Sku, out var p))
                {
                    await _ledger.ApplyStockAsync(p, p.WarehouseCode, p.LocationBin, "DEFAULT", "Good", restoreQty, 0, "ORDER_CANCEL", p.CostPrice, order.OrderNo, $"Hoàn kho do hủy đơn {order.OrderNo}");
                }
            }
            var dealer = await db.Dealers.FirstOrDefaultAsync(d => d.OrgId == Org && d.DealerCode == order.DealerCode);
            if (dealer != null) dealer.CurrentDebt = Math.Max(0, dealer.CurrentDebt - order.Total);
            var bos = await db.BackorderAllocations.Where(b => b.OrgId == Org && b.OrderNo == order.OrderNo && b.Status != "Fulfilled").ToListAsync();
            foreach (var b in bos) { b.Status = "Cancelled"; b.RemainingQty = 0; }
        }
        order.Status = PartsOrderStatus.Cancelled;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { order.OrderNo, status = order.Status.ToString() };
    }

    public async Task<object> ListOrdersAsync(string? status, string? dealer)
    {
        var q = db.Orders.AsNoTracking().Where(o => o.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<PartsOrderStatus>(status, true, out var st)) q = q.Where(o => o.Status == st);
        if (!string.IsNullOrWhiteSpace(dealer)) q = q.Where(o => o.DealerCode == dealer.Trim());
        var items = await q.OrderByDescending(o => o.Id).Take(500)
            .Select(o => new { o.OrderNo, o.DealerCode, status = o.Status.ToString(), o.Total, o.CreditOverrideApproved, o.CreditOverrideReason, o.InvoiceNo, o.Note, o.CreatedAt, o.ConfirmedAt, o.ShippedAt }).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object?> OrderDetailAsync(string orderNo)
    {
        orderNo = orderNo.Trim();
        var order = await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == orderNo);
        if (order is null) return null;
        var lines = await db.OrderLines.AsNoTracking().Where(l => l.OrgId == Org && l.OrderId == order.Id)
            .Select(l => new { l.Sku, l.Name, l.Qty, l.UnitPrice, l.LineTotal }).ToListAsync();
        return new { order.OrderNo, order.DealerCode, status = order.Status.ToString(), order.Total, order.CreditOverrideApproved, order.CreditOverrideReason, order.InvoiceNo, order.Note, order.CreatedAt, order.ConfirmedAt, order.ShippedAt, lines };
    }
}
