using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;

namespace MiniParts.Services;

// ===== DTOs =====
public record UpsertCategoryDto(string Code, string Name, string? Description = null, int DefaultVatRate = 8, int DefaultMinStock = 10, string AbcPolicy = "B", bool IsActive = true);
public record UpsertWarehouseDto(string Code, string Name, string WarehouseType = "Hub", string? Address = null, string? Province = null, string? ManagerName = null, string? Phone = null, bool IsDefault = false, bool IsActive = true);
public record UpsertBinDto(string WarehouseCode, string ZoneCode, string BinCode, string BinType = "Pick", decimal MaxWeightKg = 500, int OccupancyPct = 0, bool AllowHazmat = false, bool IsLocked = false, string? Notes = null);
public record UpsertSupplierDto(string Code, string Name, string? TaxCode = null, string SupplierType = "OEM", string? ContactName = null, string? Phone = null, string? Email = null, string? Address = null, int PaymentTermDays = 30, int LeadTimeDays = 5, decimal RatingScore = 4.6m, decimal OnTimeRate = 95m, string Status = "Active");
public record UpsertDealerDto(string DealerCode, string Name, string? TaxCode = null, string DealerTier = "Tier1_3S", string? ContactName = null, string? Phone = null, string? Email = null, string? Address = null, decimal CreditLimit = 500_000_000m, decimal CurrentDebt = 0, int MaxOverdueDays = 30, string CreditStatus = "Normal");

public record PoLineDto(string Sku, int OrderedQty, decimal? UnitCost = null);
public record CreatePoDto(string SupplierCode, string WarehouseCode, List<PoLineDto> Lines, string? Note = null, DateTime? ExpectedDate = null, bool IsAutoReorder = false);
public record ReceivePoLineDto(string Sku, int ReceiveQty);
public record ReceivePoDto(List<ReceivePoLineDto> Lines, string? Note = null);

public record WorkshopLineDto(string Sku, int Qty);
public record CreateWorkshopReqDto(string RoNo, string AdvisorName, string TechnicianName, List<WorkshopLineDto> Lines, string? Vin = null, string? LicensePlate = null, string? VehicleModel = null, string Priority = "Normal", string WarehouseCode = "KHO-PT01", string? Note = null);
public record ReturnWorkshopLineDto(string Sku, int ReturnQty, bool? CoreReturned = null);
public record ReturnWorkshopReqDto(List<ReturnWorkshopLineDto> Lines, string? Note = null);

public record TransferLineDto(string Sku, int Qty);
public record CreateTransferDto(string FromWarehouseCode, string ToWarehouseCode, List<TransferLineDto> Lines, string? CarrierName = null, string? TrackingNo = null, string? Note = null);
public record ReceiveTransferLineDto(string Sku, int ReceivedQty, int DamagedQty = 0);
public record ReceiveTransferDto(List<ReceiveTransferLineDto> Lines, string? DiscrepancyNote = null);

public record CreateCycleCountDto(string WarehouseCode, string AbcScope = "All", bool BlindCount = true, string? Note = null, List<string>? Skus = null);
public record SubmitCycleCountLineDto(string Sku, int CountedQty, string? Reason = null);
public record SubmitCycleCountDto(List<SubmitCycleCountLineDto> Lines, string? Note = null);
public record ApproveCycleCountDto(string? ApprovedBy = null, bool Approve = true, string? Note = null);

public interface ISupplyChainService
{
    // Master Data
    Task<object> ListCategoriesAsync(string? q = null);
    Task<object> UpsertCategoryAsync(UpsertCategoryDto dto);
    Task<bool> DeleteCategoryAsync(long id);

    Task<object> ListWarehousesAsync(string? q = null);
    Task<object> UpsertWarehouseAsync(UpsertWarehouseDto dto);
    Task<bool> DeleteWarehouseAsync(long id);

    Task<object> ListBinsAsync(string? warehouseCode = null, string? q = null);
    Task<object> UpsertBinAsync(UpsertBinDto dto);
    Task<bool> DeleteBinAsync(long id);

    Task<object> ListSuppliersAsync(string? q = null);
    Task<object> UpsertSupplierAsync(UpsertSupplierDto dto);
    Task<bool> DeleteSupplierAsync(long id);

    Task<object> ListDealersAsync(string? q = null);
    Task<object> UpsertDealerAsync(UpsertDealerDto dto);
    Task<bool> DeleteDealerAsync(long id);

    // 1. Purchase Orders (Draft -> Approved -> Ordered -> PartiallyReceived -> Received)
    Task<object> ListPurchaseOrdersAsync(string? status = null, string? supplier = null);
    Task<object?> GetPurchaseOrderAsync(string poNo);
    Task<object> CreatePurchaseOrderAsync(CreatePoDto dto);
    Task<object> AutoGeneratePurchaseOrderFromReorderAsync(string? supplierCode = null);
    Task<object?> TransitionPurchaseOrderAsync(string poNo, string action);
    Task<object?> ReceivePurchaseOrderAsync(string poNo, ReceivePoDto dto);

    // 2. Workshop Requisition / Pick-to-RO (Requested -> Reserved -> Issued -> ReturnedUnused)
    Task<object> ListWorkshopReqsAsync(string? status = null, string? q = null);
    Task<object?> GetWorkshopReqAsync(string reqNo);
    Task<object> CreateWorkshopReqAsync(CreateWorkshopReqDto dto);
    Task<object?> ReserveWorkshopReqAsync(string reqNo);
    Task<object?> IssueWorkshopReqAsync(string reqNo);
    Task<object?> ReturnWorkshopReqAsync(string reqNo, ReturnWorkshopReqDto dto);
    Task<object?> CancelWorkshopReqAsync(string reqNo);

    // 3. Inter-Warehouse Stock Transfer (Draft -> InTransit -> Received / Discrepancy)
    Task<object> ListTransfersAsync(string? status = null);
    Task<object?> GetTransferAsync(string transferNo);
    Task<object> CreateTransferAsync(CreateTransferDto dto);
    Task<object?> DispatchTransferAsync(string transferNo);
    Task<object?> ReceiveTransferAsync(string transferNo, ReceiveTransferDto dto);
    Task<object?> CancelTransferAsync(string transferNo);

    // 4. Cycle Count / Stock-Take & Shrinkage Approval
    Task<object> ListCycleCountsAsync(string? status = null);
    Task<object?> GetCycleCountAsync(string countNo);
    Task<object> CreateCycleCountAsync(CreateCycleCountDto dto);
    Task<object?> StartCycleCountAsync(string countNo);
    Task<object?> SubmitCycleCountAsync(string countNo, SubmitCycleCountDto dto);
    Task<object?> ApproveCycleCountAsync(string countNo, ApproveCycleCountDto dto);

    // 5. BI Reports
    Task<object> ReportValuationAbcAsync(string? warehouse = null, string? category = null);
    Task<object> ReportAgingDeadStockAsync(int minDays = 0, string? warehouse = null);
    Task<object> ReportStockoutBackorderAsync();
}

public sealed class SupplyChainService(AppDbContext db, ITenantContext tenant) : ISupplyChainService
{
    private Guid Org => tenant.OrgId;

    private void RecordMove(Part p, string type, int delta, string refNo, string warehouseCode, string note, string by = "Hệ thống")
    {
        var now = DateTime.Now;
        p.LastMovedAt = now;
        p.UpdatedAt = now;
        db.StockMovements.Add(new StockMovement
        {
            OrgId = Org, Sku = p.Sku, PartName = p.Name, MovementType = type,
            Qty = delta, BalanceAfter = p.StockQty, UnitCost = p.CostPrice, RefNo = refNo,
            WarehouseCode = string.IsNullOrWhiteSpace(warehouseCode) ? p.WarehouseCode : warehouseCode,
            BinCode = p.LocationBin, Note = note, CreatedBy = by, At = now
        });
    }

    // ===== MASTER DATA =====
    public async Task<object> ListCategoriesAsync(string? q = null)
    {
        var query = db.PartCategories.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLower();
            query = query.Where(x => x.Code.ToLower().Contains(k) || x.Name.ToLower().Contains(k));
        }
        var items = await query.OrderBy(x => x.Code).ToListAsync();
        var skuCounts = await db.Parts.AsNoTracking().Where(p => p.OrgId == Org).GroupBy(p => p.Category)
            .Select(g => new { Category = g.Key, Count = g.Count(), TotalUnits = g.Sum(p => p.StockQty) }).ToDictionaryAsync(x => x.Category);
        return new
        {
            count = items.Count,
            items = items.Select(c => new
            {
                c.Id, c.Code, c.Name, c.Description, c.DefaultVatRate, c.DefaultMinStock, c.AbcPolicy, c.IsActive,
                skuCount = skuCounts.TryGetValue(c.Name, out var s) ? s.Count : 0,
                totalUnits = skuCounts.TryGetValue(c.Name, out var s2) ? s2.TotalUnits : 0
            })
        };
    }

    public async Task<object> UpsertCategoryAsync(UpsertCategoryDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Cần mã nhóm (Code) và tên nhóm phụ tùng.");
        var code = dto.Code.Trim().ToUpperInvariant();
        var item = await db.PartCategories.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (item is null)
        {
            item = new PartCategory
            {
                OrgId = Org, Code = code, Name = dto.Name.Trim(), Description = dto.Description?.Trim(),
                DefaultVatRate = dto.DefaultVatRate is 8 or 10 ? dto.DefaultVatRate : 8,
                DefaultMinStock = Math.Max(0, dto.DefaultMinStock),
                AbcPolicy = dto.AbcPolicy is "A" or "B" or "C" ? dto.AbcPolicy : "B",
                IsActive = dto.IsActive
            };
            db.PartCategories.Add(item);
        }
        else
        {
            item.Name = dto.Name.Trim();
            item.Description = dto.Description?.Trim();
            item.DefaultVatRate = dto.DefaultVatRate is 8 or 10 ? dto.DefaultVatRate : 8;
            item.DefaultMinStock = Math.Max(0, dto.DefaultMinStock);
            item.AbcPolicy = dto.AbcPolicy is "A" or "B" or "C" ? dto.AbcPolicy : "B";
            item.IsActive = dto.IsActive;
        }
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<bool> DeleteCategoryAsync(long id)
    {
        var item = await db.PartCategories.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (item is null) return false;
        db.PartCategories.Remove(item);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<object> ListWarehousesAsync(string? q = null)
    {
        var query = db.Warehouses.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLower();
            query = query.Where(x => x.Code.ToLower().Contains(k) || x.Name.ToLower().Contains(k) || (x.Province != null && x.Province.ToLower().Contains(k)));
        }
        var items = await query.OrderBy(x => x.Code).ToListAsync();
        var binCounts = await db.WarehouseBins.AsNoTracking().Where(b => b.OrgId == Org).GroupBy(b => b.WarehouseCode)
            .Select(g => new { Code = g.Key, Bins = g.Count() }).ToDictionaryAsync(x => x.Code, x => x.Bins);
        var partRows = await db.Parts.AsNoTracking().Where(p => p.OrgId == Org)
            .Select(p => new { p.WarehouseCode, p.StockQty, p.CostPrice }).ToListAsync();
        var stockByWh = partRows.GroupBy(p => p.WarehouseCode)
            .ToDictionary(g => g.Key, g => new { Skus = g.Count(), Units = g.Sum(p => p.StockQty), CostVal = g.Sum(p => p.CostPrice * p.StockQty) });

        return new
        {
            count = items.Count,
            items = items.Select(w => new
            {
                w.Id, w.Code, w.Name, w.WarehouseType, w.Address, w.Province, w.ManagerName, w.Phone, w.IsDefault, w.IsActive,
                binCount = binCounts.TryGetValue(w.Code, out var bc) ? bc : 0,
                skuCount = stockByWh.TryGetValue(w.Code, out var st) ? st.Skus : 0,
                totalUnits = stockByWh.TryGetValue(w.Code, out var st2) ? st2.Units : 0,
                stockCostValue = stockByWh.TryGetValue(w.Code, out var st3) ? st3.CostVal : 0m
            })
        };
    }

    public async Task<object> UpsertWarehouseAsync(UpsertWarehouseDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Cần mã kho và tên kho.");
        var code = dto.Code.Trim().ToUpperInvariant();
        var item = await db.Warehouses.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (item is null)
        {
            item = new Warehouse
            {
                OrgId = Org, Code = code, Name = dto.Name.Trim(), WarehouseType = dto.WarehouseType,
                Address = dto.Address?.Trim(), Province = dto.Province?.Trim(), ManagerName = dto.ManagerName?.Trim(),
                Phone = dto.Phone?.Trim(), IsDefault = dto.IsDefault, IsActive = dto.IsActive
            };
            db.Warehouses.Add(item);
        }
        else
        {
            item.Name = dto.Name.Trim();
            item.WarehouseType = dto.WarehouseType;
            item.Address = dto.Address?.Trim();
            item.Province = dto.Province?.Trim();
            item.ManagerName = dto.ManagerName?.Trim();
            item.Phone = dto.Phone?.Trim();
            item.IsDefault = dto.IsDefault;
            item.IsActive = dto.IsActive;
        }
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<bool> DeleteWarehouseAsync(long id)
    {
        var item = await db.Warehouses.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (item is null) return false;
        db.Warehouses.Remove(item);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<object> ListBinsAsync(string? warehouseCode = null, string? q = null)
    {
        var query = db.WarehouseBins.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(warehouseCode))
            query = query.Where(x => x.WarehouseCode == warehouseCode.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLower();
            query = query.Where(x => x.BinCode.ToLower().Contains(k) || x.ZoneCode.ToLower().Contains(k));
        }
        var items = await query.OrderBy(x => x.WarehouseCode).ThenBy(x => x.BinCode).ToListAsync();
        var skuByBin = await db.Parts.AsNoTracking().Where(p => p.OrgId == Org && p.LocationBin != null)
            .GroupBy(p => p.LocationBin!)
            .Select(g => new { Bin = g.Key, Skus = g.Count(), Units = g.Sum(p => p.StockQty) })
            .ToDictionaryAsync(x => x.Bin);

        return new
        {
            count = items.Count,
            items = items.Select(b => new
            {
                b.Id, b.WarehouseCode, b.ZoneCode, b.BinCode, b.BinType, b.MaxWeightKg, b.OccupancyPct,
                b.AllowHazmat, b.IsLocked, b.Notes,
                skuCount = skuByBin.TryGetValue(b.BinCode, out var s) ? s.Skus : 0,
                totalUnits = skuByBin.TryGetValue(b.BinCode, out var s2) ? s2.Units : 0
            })
        };
    }

    public async Task<object> UpsertBinAsync(UpsertBinDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.WarehouseCode) || string.IsNullOrWhiteSpace(dto.BinCode))
            throw new InvalidOperationException("Cần mã kho và mã kệ Bin.");
        var wh = dto.WarehouseCode.Trim().ToUpperInvariant();
        var binCode = dto.BinCode.Trim().ToUpperInvariant();
        var item = await db.WarehouseBins.FirstOrDefaultAsync(x => x.OrgId == Org && x.WarehouseCode == wh && x.BinCode == binCode);
        if (item is null)
        {
            item = new WarehouseBin
            {
                OrgId = Org, WarehouseCode = wh, ZoneCode = dto.ZoneCode.Trim(), BinCode = binCode,
                BinType = dto.BinType, MaxWeightKg = dto.MaxWeightKg, OccupancyPct = Math.Clamp(dto.OccupancyPct, 0, 100),
                AllowHazmat = dto.AllowHazmat, IsLocked = dto.IsLocked, Notes = dto.Notes?.Trim()
            };
            db.WarehouseBins.Add(item);
        }
        else
        {
            item.ZoneCode = dto.ZoneCode.Trim();
            item.BinType = dto.BinType;
            item.MaxWeightKg = dto.MaxWeightKg;
            item.OccupancyPct = Math.Clamp(dto.OccupancyPct, 0, 100);
            item.AllowHazmat = dto.AllowHazmat;
            item.IsLocked = dto.IsLocked;
            item.Notes = dto.Notes?.Trim();
        }
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<bool> DeleteBinAsync(long id)
    {
        var item = await db.WarehouseBins.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (item is null) return false;
        db.WarehouseBins.Remove(item);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<object> ListSuppliersAsync(string? q = null)
    {
        var query = db.Suppliers.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLower();
            query = query.Where(x => x.Code.ToLower().Contains(k) || x.Name.ToLower().Contains(k) || (x.TaxCode != null && x.TaxCode.Contains(k)));
        }
        var items = await query.OrderBy(x => x.Code).ToListAsync();
        var poRows = await db.PurchaseOrders.AsNoTracking().Where(p => p.OrgId == Org)
            .Select(p => new { p.SupplierCode, p.GrandTotal }).ToListAsync();
        var poStats = poRows.GroupBy(p => p.SupplierCode)
            .ToDictionary(g => g.Key, g => new { PoCount = g.Count(), TotalSpend = g.Sum(x => x.GrandTotal) });

        return new
        {
            count = items.Count,
            items = items.Select(s => new
            {
                s.Id, s.Code, s.Name, s.TaxCode, s.SupplierType, s.ContactName, s.Phone, s.Email, s.Address,
                s.PaymentTermDays, s.LeadTimeDays, s.RatingScore, s.OnTimeRate, s.Status,
                poCount = poStats.TryGetValue(s.Code, out var st) ? st.PoCount : 0,
                totalSpend = poStats.TryGetValue(s.Code, out var st2) ? st2.TotalSpend : 0m
            })
        };
    }

    public async Task<object> UpsertSupplierAsync(UpsertSupplierDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Cần mã NCC và tên Nhà cung cấp.");
        var code = dto.Code.Trim().ToUpperInvariant();
        var item = await db.Suppliers.FirstOrDefaultAsync(x => x.OrgId == Org && x.Code == code);
        if (item is null)
        {
            item = new Supplier
            {
                OrgId = Org, Code = code, Name = dto.Name.Trim(), TaxCode = dto.TaxCode?.Trim(),
                SupplierType = dto.SupplierType, ContactName = dto.ContactName?.Trim(), Phone = dto.Phone?.Trim(),
                Email = dto.Email?.Trim(), Address = dto.Address?.Trim(),
                PaymentTermDays = Math.Max(0, dto.PaymentTermDays), LeadTimeDays = Math.Max(1, dto.LeadTimeDays),
                RatingScore = Math.Clamp(dto.RatingScore, 1, 5), OnTimeRate = Math.Clamp(dto.OnTimeRate, 0, 100),
                Status = dto.Status
            };
            db.Suppliers.Add(item);
        }
        else
        {
            item.Name = dto.Name.Trim();
            item.TaxCode = dto.TaxCode?.Trim();
            item.SupplierType = dto.SupplierType;
            item.ContactName = dto.ContactName?.Trim();
            item.Phone = dto.Phone?.Trim();
            item.Email = dto.Email?.Trim();
            item.Address = dto.Address?.Trim();
            item.PaymentTermDays = Math.Max(0, dto.PaymentTermDays);
            item.LeadTimeDays = Math.Max(1, dto.LeadTimeDays);
            item.RatingScore = Math.Clamp(dto.RatingScore, 1, 5);
            item.OnTimeRate = Math.Clamp(dto.OnTimeRate, 0, 100);
            item.Status = dto.Status;
        }
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<bool> DeleteSupplierAsync(long id)
    {
        var item = await db.Suppliers.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (item is null) return false;
        db.Suppliers.Remove(item);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<object> ListDealersAsync(string? q = null)
    {
        var query = db.Dealers.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLower();
            query = query.Where(x => x.DealerCode.ToLower().Contains(k) || x.Name.ToLower().Contains(k));
        }
        var items = await query.OrderBy(x => x.DealerCode).ToListAsync();
        return new
        {
            count = items.Count,
            items = items.Select(d => new
            {
                d.Id, d.DealerCode, d.Name, d.TaxCode, d.DealerTier, d.ContactName, d.Phone, d.Email, d.Address,
                d.CreditLimit, d.CurrentDebt, availableCredit = Math.Max(0, d.CreditLimit - d.CurrentDebt),
                d.MaxOverdueDays, d.CreditStatus
            })
        };
    }

    public async Task<object> UpsertDealerAsync(UpsertDealerDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.DealerCode) || string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Cần mã đại lý và tên đại lý.");
        var code = dto.DealerCode.Trim().ToUpperInvariant();
        var item = await db.Dealers.FirstOrDefaultAsync(x => x.OrgId == Org && x.DealerCode == code);
        if (item is null)
        {
            item = new Dealer
            {
                OrgId = Org, DealerCode = code, Name = dto.Name.Trim(), TaxCode = dto.TaxCode?.Trim(),
                DealerTier = dto.DealerTier, ContactName = dto.ContactName?.Trim(), Phone = dto.Phone?.Trim(),
                Email = dto.Email?.Trim(), Address = dto.Address?.Trim(),
                CreditLimit = Math.Max(0, dto.CreditLimit), CurrentDebt = Math.Max(0, dto.CurrentDebt),
                MaxOverdueDays = Math.Max(0, dto.MaxOverdueDays), CreditStatus = dto.CreditStatus
            };
            db.Dealers.Add(item);
        }
        else
        {
            item.Name = dto.Name.Trim();
            item.TaxCode = dto.TaxCode?.Trim();
            item.DealerTier = dto.DealerTier;
            item.ContactName = dto.ContactName?.Trim();
            item.Phone = dto.Phone?.Trim();
            item.Email = dto.Email?.Trim();
            item.Address = dto.Address?.Trim();
            item.CreditLimit = Math.Max(0, dto.CreditLimit);
            item.CurrentDebt = Math.Max(0, dto.CurrentDebt);
            item.MaxOverdueDays = Math.Max(0, dto.MaxOverdueDays);
            item.CreditStatus = dto.CreditStatus;
        }
        await db.SaveChangesAsync();
        return item;
    }

    public async Task<bool> DeleteDealerAsync(long id)
    {
        var item = await db.Dealers.FirstOrDefaultAsync(x => x.OrgId == Org && x.Id == id);
        if (item is null) return false;
        db.Dealers.Remove(item);
        await db.SaveChangesAsync();
        return true;
    }

    // ===== 1. PURCHASE ORDER STATE MACHINE =====
    public async Task<object> ListPurchaseOrdersAsync(string? status = null, string? supplier = null)
    {
        var q = db.PurchaseOrders.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<PurchaseOrderStatus>(status, true, out var st))
            q = q.Where(x => x.Status == st);
        if (!string.IsNullOrWhiteSpace(supplier))
            q = q.Where(x => x.SupplierCode == supplier.Trim().ToUpperInvariant());

        var pos = await q.OrderByDescending(x => x.Id).Take(300).ToListAsync();
        var poIds = pos.Select(p => p.Id).ToList();
        var lineCounts = await db.PurchaseOrderLines.AsNoTracking().Where(l => poIds.Contains(l.PurchaseOrderId))
            .GroupBy(l => l.PurchaseOrderId)
            .Select(g => new { Id = g.Key, Lines = g.Count(), Ordered = g.Sum(x => x.OrderedQty), Received = g.Sum(x => x.ReceivedQty) })
            .ToDictionaryAsync(x => x.Id);

        return new
        {
            count = pos.Count,
            items = pos.Select(p => new
            {
                p.Id, p.PoNo, p.SupplierCode, p.SupplierName, p.WarehouseCode,
                status = p.Status.ToString(), p.IsAutoReorder,
                p.Subtotal, p.VatTotal, p.GrandTotal, p.Note, p.ExpectedDate,
                p.CreatedBy, p.CreatedAt, p.ApprovedAt, p.OrderedAt, p.ReceivedAt,
                lineCount = lineCounts.TryGetValue(p.Id, out var lc) ? lc.Lines : 0,
                orderedQty = lineCounts.TryGetValue(p.Id, out var lc2) ? lc2.Ordered : 0,
                receivedQty = lineCounts.TryGetValue(p.Id, out var lc3) ? lc3.Received : 0
            })
        };
    }

    public async Task<object?> GetPurchaseOrderAsync(string poNo)
    {
        var po = await db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.PoNo == poNo.Trim());
        if (po is null) return null;
        var lines = await db.PurchaseOrderLines.AsNoTracking().Where(l => l.OrgId == Org && l.PurchaseOrderId == po.Id).OrderBy(l => l.Id).ToListAsync();
        return new
        {
            po.Id, po.PoNo, po.SupplierCode, po.SupplierName, po.WarehouseCode,
            status = po.Status.ToString(), po.IsAutoReorder, po.Subtotal, po.VatTotal, po.GrandTotal,
            po.Note, po.ExpectedDate, po.CreatedBy, po.CreatedAt, po.ApprovedAt, po.OrderedAt, po.ReceivedAt,
            lines
        };
    }

    public async Task<object> CreatePurchaseOrderAsync(CreatePoDto dto)
    {
        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new InvalidOperationException("Đơn mua hàng NCC phải có ít nhất 1 dòng phụ tùng.");
        var supCode = dto.SupplierCode.Trim().ToUpperInvariant();
        var sup = await db.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.OrgId == Org && s.Code == supCode);
        var skus = dto.Lines.Select(l => l.Sku.Trim().ToUpperInvariant()).Distinct().ToList();
        var parts = await db.Parts.Where(p => p.OrgId == Org && skus.Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);
        var missing = skus.Except(parts.Keys).ToList();
        if (missing.Count > 0) throw new InvalidOperationException("Không tìm thấy SKU: " + string.Join(", ", missing));

        var poNo = "PO-NCC-" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99);
        var po = new PurchaseOrder
        {
            OrgId = Org, PoNo = poNo, SupplierCode = supCode,
            SupplierName = sup?.Name ?? supCode,
            WarehouseCode = string.IsNullOrWhiteSpace(dto.WarehouseCode) ? "KHO-PT01" : dto.WarehouseCode.Trim().ToUpperInvariant(),
            Status = PurchaseOrderStatus.Draft,
            IsAutoReorder = dto.IsAutoReorder,
            Note = dto.Note?.Trim(),
            ExpectedDate = dto.ExpectedDate ?? DateTime.Now.AddDays(sup?.LeadTimeDays ?? 5),
            CreatedBy = "Quản lý Mua hàng"
        };
        db.PurchaseOrders.Add(po);
        await db.SaveChangesAsync();

        decimal sub = 0, vat = 0;
        var poLines = new List<PurchaseOrderLine>();
        foreach (var l in dto.Lines)
        {
            var p = parts[l.Sku.Trim().ToUpperInvariant()];
            var qty = Math.Max(1, l.OrderedQty);
            var unitCost = l.UnitCost ?? p.CostPrice;
            if (unitCost < 0) throw new InvalidOperationException($"Đơn giá nhập {p.Sku} không hợp lệ.");
            var lt = unitCost * qty;
            sub += lt;
            vat += Math.Round(lt * p.VatRate / 100m, 0);
            poLines.Add(new PurchaseOrderLine
            {
                OrgId = Org, PurchaseOrderId = po.Id, Sku = p.Sku, PartName = p.Name, Unit = p.Unit,
                OrderedQty = qty, ReceivedQty = 0, UnitCost = unitCost, VatRate = p.VatRate, LineTotal = lt
            });
        }
        po.Subtotal = sub; po.VatTotal = vat; po.GrandTotal = sub + vat;
        db.PurchaseOrderLines.AddRange(poLines);
        await db.SaveChangesAsync();
        return new { po.PoNo, po.SupplierCode, po.SupplierName, status = po.Status.ToString(), po.GrandTotal, lines = poLines.Count };
    }

    public async Task<object> AutoGeneratePurchaseOrderFromReorderAsync(string? supplierCode = null)
    {
        var onOrderBySku = await db.PurchaseOrderLines.AsNoTracking()
            .Join(db.PurchaseOrders.AsNoTracking().Where(po => po.OrgId == Org && (po.Status == PurchaseOrderStatus.Draft || po.Status == PurchaseOrderStatus.Approved || po.Status == PurchaseOrderStatus.Ordered || po.Status == PurchaseOrderStatus.PartiallyReceived)),
                l => l.PurchaseOrderId, po => po.Id, (l, po) => new { l.Sku, Pending = l.OrderedQty - l.ReceivedQty })
            .GroupBy(x => x.Sku).Select(g => new { Sku = g.Key, Qty = g.Sum(x => x.Pending) })
            .ToDictionaryAsync(x => x.Sku, x => x.Qty, StringComparer.OrdinalIgnoreCase);

        var lowParts = await db.Parts.Where(p => p.OrgId == Org && (p.StockQty <= p.MinStock || (p.StockQty - p.ReservedQty) <= p.ReorderPoint)).ToListAsync();
        var candidates = lowParts.Where(p =>
        {
            var onOrder = onOrderBySku.TryGetValue(p.Sku, out var q) ? q : 0;
            var net = Math.Max(0, p.StockQty - p.ReservedQty) + onOrder;
            return net <= p.ReorderPoint;
        }).ToList();

        if (!string.IsNullOrWhiteSpace(supplierCode))
        {
            var sc = supplierCode.Trim().ToUpperInvariant();
            candidates = candidates.Where(p => string.Equals(p.PreferredSupplierCode, sc, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (candidates.Count == 0)
            throw new InvalidOperationException("Không có SKU nào cần tạo đề xuất mua thêm (hàng đã đủ định mức hoặc đang trên đơn PO chờ về).");

        var created = new List<object>();
        foreach (var grp in candidates.GroupBy(p => string.IsNullOrWhiteSpace(p.PreferredSupplierCode) ? "NCC-MOBIS" : p.PreferredSupplierCode!))
        {
            var lines = grp.Select(p =>
            {
                var onOrder = onOrderBySku.TryGetValue(p.Sku, out var q) ? q : 0;
                var qty = Math.Max(10, p.MaxStock - (Math.Max(0, p.StockQty - p.ReservedQty) + onOrder));
                return new PoLineDto(p.Sku, qty, p.CostPrice);
            }).ToList();
            var res = await CreatePurchaseOrderAsync(new CreatePoDto(grp.Key, "KHO-PT01", lines, "Tạo tự động từ động cơ tái đặt hàng Min/Max ROP", null, true));
            created.Add(res);
        }
        return new { createdCount = created.Count, orders = created };
    }

    public async Task<object?> TransitionPurchaseOrderAsync(string poNo, string action)
    {
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(x => x.OrgId == Org && x.PoNo == poNo.Trim());
        if (po is null) return null;

        switch (action.Trim().ToLowerInvariant())
        {
            case "approve":
                if (po.Status != PurchaseOrderStatus.Draft)
                    throw new InvalidOperationException($"Chỉ có thể duyệt PO ở trạng thái Draft (hiện tại: {po.Status}).");
                po.Status = PurchaseOrderStatus.Approved;
                po.ApprovedAt = DateTime.Now;
                break;
            case "order":
                if (po.Status is not (PurchaseOrderStatus.Draft or PurchaseOrderStatus.Approved))
                    throw new InvalidOperationException($"Chỉ có thể phát hành đặt hàng từ Draft/Approved (hiện tại: {po.Status}).");
                if (po.Status == PurchaseOrderStatus.Draft) po.ApprovedAt = DateTime.Now;
                po.Status = PurchaseOrderStatus.Ordered;
                po.OrderedAt = DateTime.Now;
                break;
            case "cancel":
                if (po.Status is PurchaseOrderStatus.PartiallyReceived or PurchaseOrderStatus.Received or PurchaseOrderStatus.Cancelled)
                    throw new InvalidOperationException($"PO {po.PoNo} đã nhập kho hoặc đã hủy — không thể hủy.");
                po.Status = PurchaseOrderStatus.Cancelled;
                break;
            default:
                throw new InvalidOperationException($"Thao tác không hợp lệ: {action}");
        }
        await db.SaveChangesAsync();
        return new { po.PoNo, status = po.Status.ToString(), po.ApprovedAt, po.OrderedAt };
    }

    public async Task<object?> ReceivePurchaseOrderAsync(string poNo, ReceivePoDto dto)
    {
        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new InvalidOperationException("Cần ít nhất 1 dòng số lượng thực nhận.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var po = await db.PurchaseOrders.FirstOrDefaultAsync(x => x.OrgId == Org && x.PoNo == poNo.Trim());
        if (po is null) return null;
        if (po.Status is not (PurchaseOrderStatus.Ordered or PurchaseOrderStatus.PartiallyReceived or PurchaseOrderStatus.Approved))
            throw new InvalidOperationException($"PO {po.PoNo} ở trạng thái {po.Status} — cần Approved/Ordered để nhận hàng.");

        var poLines = await db.PurchaseOrderLines.Where(l => l.OrgId == Org && l.PurchaseOrderId == po.Id).ToListAsync();
        var lineMap = poLines.ToDictionary(l => l.Sku, StringComparer.OrdinalIgnoreCase);
        var parts = await db.Parts.Where(p => p.OrgId == Org && poLines.Select(l => l.Sku).Contains(p.Sku)).ToDictionaryAsync(p => p.Sku, StringComparer.OrdinalIgnoreCase);

        int totalReceivedNow = 0;
        foreach (var reqLine in dto.Lines)
        {
            if (reqLine.ReceiveQty <= 0) continue;
            if (!lineMap.TryGetValue(reqLine.Sku.Trim(), out var line))
                throw new InvalidOperationException($"SKU {reqLine.Sku} không nằm trong PO {po.PoNo}.");
            var remaining = line.OrderedQty - line.ReceivedQty;
            if (reqLine.ReceiveQty > remaining)
                throw new InvalidOperationException($"SKU {line.Sku} nhận vượt số đặt còn lại ({reqLine.ReceiveQty} > {remaining}).");
            if (!parts.TryGetValue(line.Sku, out var part))
                throw new InvalidOperationException($"Không tìm thấy SKU {line.Sku} trong danh mục.");

            // Moving Average Cost (MAC) recalculation
            var prevQty = Math.Max(0, part.StockQty);
            var newQty = prevQty + reqLine.ReceiveQty;
            if (newQty > 0)
            {
                var weightedCost = (prevQty * part.CostPrice + reqLine.ReceiveQty * line.UnitCost) / newQty;
                part.CostPrice = Math.Round(weightedCost, 0, MidpointRounding.AwayFromZero);
            }

            part.StockQty = newQty;
            line.ReceivedQty += reqLine.ReceiveQty;
            totalReceivedNow += reqLine.ReceiveQty;
            RecordMove(part, "PO_IN", reqLine.ReceiveQty, po.PoNo, po.WarehouseCode,
                $"Nhập kho theo PO {po.PoNo} ({po.SupplierCode}) · Giá nhập {line.UnitCost:N0}đ · BQGQ mới {part.CostPrice:N0}đ", "Thủ kho PT");
        }

        if (totalReceivedNow == 0)
            throw new InvalidOperationException("Chưa có số lượng thực nhận nào > 0.");

        var allDone = poLines.All(l => l.ReceivedQty >= l.OrderedQty);
        po.Status = allDone ? PurchaseOrderStatus.Received : PurchaseOrderStatus.PartiallyReceived;
        if (allDone) po.ReceivedAt = DateTime.Now;
        if (!string.IsNullOrWhiteSpace(dto.Note)) po.Note = dto.Note.Trim();

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { po.PoNo, status = po.Status.ToString(), receivedNow = totalReceivedNow, po.ReceivedAt };
    }

    // ===== 2. WORKSHOP REQUISITION (PICK-TO-RO) STATE MACHINE =====
    public async Task<object> ListWorkshopReqsAsync(string? status = null, string? q = null)
    {
        var query = db.WorkshopRequisitions.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<WorkshopReqStatus>(status, true, out var st))
            query = query.Where(x => x.Status == st);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLower();
            query = query.Where(x => x.ReqNo.ToLower().Contains(k) || x.RoNo.ToLower().Contains(k) || (x.LicensePlate != null && x.LicensePlate.ToLower().Contains(k)) || x.TechnicianName.ToLower().Contains(k));
        }
        var items = await query.OrderByDescending(x => x.Id).Take(300).ToListAsync();
        var ids = items.Select(x => x.Id).ToList();
        var lineStats = await db.WorkshopReqLines.AsNoTracking().Where(l => ids.Contains(l.RequisitionId))
            .GroupBy(l => l.RequisitionId)
            .Select(g => new { Id = g.Key, Lines = g.Count(), CorePending = g.Count(x => x.RequiresCoreReturn && !x.CoreReturned && x.IssuedQty > x.ReturnedQty) })
            .ToDictionaryAsync(x => x.Id);

        return new
        {
            count = items.Count,
            items = items.Select(w => new
            {
                w.Id, w.ReqNo, w.RoNo, w.Vin, w.LicensePlate, w.VehicleModel, w.AdvisorName, w.TechnicianName,
                w.Priority, w.WarehouseCode, status = w.Status.ToString(), w.TotalCost, w.TotalSell, w.Note,
                w.CreatedAt, w.ReservedAt, w.IssuedAt, w.ReturnedAt,
                lineCount = lineStats.TryGetValue(w.Id, out var ls) ? ls.Lines : 0,
                corePendingCount = lineStats.TryGetValue(w.Id, out var ls2) ? ls2.CorePending : 0
            })
        };
    }

    public async Task<object?> GetWorkshopReqAsync(string reqNo)
    {
        var wr = await db.WorkshopRequisitions.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.ReqNo == reqNo.Trim());
        if (wr is null) return null;
        var lines = await db.WorkshopReqLines.AsNoTracking().Where(l => l.OrgId == Org && l.RequisitionId == wr.Id).OrderBy(l => l.Id).ToListAsync();
        return new
        {
            wr.Id, wr.ReqNo, wr.RoNo, wr.Vin, wr.LicensePlate, wr.VehicleModel, wr.AdvisorName, wr.TechnicianName,
            wr.Priority, wr.WarehouseCode, status = wr.Status.ToString(), wr.TotalCost, wr.TotalSell, wr.Note,
            wr.CreatedAt, wr.ReservedAt, wr.IssuedAt, wr.ReturnedAt, lines
        };
    }

    public async Task<object> CreateWorkshopReqAsync(CreateWorkshopReqDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.RoNo) || dto.Lines is null || dto.Lines.Count == 0)
            throw new InvalidOperationException("Cần số Lệnh sửa chữa (RO) và ít nhất 1 phụ tùng.");
        var skus = dto.Lines.Select(l => l.Sku.Trim().ToUpperInvariant()).Distinct().ToList();
        var parts = await db.Parts.Where(p => p.OrgId == Org && skus.Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);
        var missing = skus.Except(parts.Keys).ToList();
        if (missing.Count > 0) throw new InvalidOperationException("Không tìm thấy SKU: " + string.Join(", ", missing));

        var reqNo = "REQ-RO-" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99);
        var wr = new WorkshopRequisition
        {
            OrgId = Org, ReqNo = reqNo, RoNo = dto.RoNo.Trim().ToUpperInvariant(),
            Vin = dto.Vin?.Trim().ToUpperInvariant(), LicensePlate = dto.LicensePlate?.Trim().ToUpperInvariant(),
            VehicleModel = dto.VehicleModel?.Trim(), AdvisorName = dto.AdvisorName.Trim(),
            TechnicianName = dto.TechnicianName.Trim(), Priority = dto.Priority,
            WarehouseCode = string.IsNullOrWhiteSpace(dto.WarehouseCode) ? "KHO-PT01" : dto.WarehouseCode.Trim().ToUpperInvariant(),
            Status = WorkshopReqStatus.Requested, Note = dto.Note?.Trim()
        };
        db.WorkshopRequisitions.Add(wr);
        await db.SaveChangesAsync();

        decimal tc = 0, ts = 0;
        var lines = new List<WorkshopReqLine>();
        foreach (var l in dto.Lines)
        {
            var p = parts[l.Sku.Trim().ToUpperInvariant()];
            var qty = Math.Max(1, l.Qty);
            tc += p.CostPrice * qty;
            ts += p.Price * qty;
            lines.Add(new WorkshopReqLine
            {
                OrgId = Org, RequisitionId = wr.Id, Sku = p.Sku, PartName = p.Name, Unit = p.Unit,
                LocationBin = p.LocationBin, RequestedQty = qty, UnitCost = p.CostPrice, UnitPrice = p.Price,
                RequiresCoreReturn = p.RequiresCoreReturn
            });
        }
        wr.TotalCost = tc; wr.TotalSell = ts;
        db.WorkshopReqLines.AddRange(lines);
        await db.SaveChangesAsync();
        return new { wr.ReqNo, wr.RoNo, status = wr.Status.ToString(), wr.TotalSell, lines = lines.Count };
    }

    public async Task<object?> ReserveWorkshopReqAsync(string reqNo)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var wr = await db.WorkshopRequisitions.FirstOrDefaultAsync(x => x.OrgId == Org && x.ReqNo == reqNo.Trim());
        if (wr is null) return null;
        if (wr.Status != WorkshopReqStatus.Requested)
            throw new InvalidOperationException($"Chỉ giữ chỗ được phiếu ở trạng thái Requested (hiện tại: {wr.Status}).");

        var lines = await db.WorkshopReqLines.Where(l => l.OrgId == Org && l.RequisitionId == wr.Id).ToListAsync();
        var parts = await db.Parts.Where(p => p.OrgId == Org && lines.Select(x => x.Sku).Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);

        var shortages = new List<string>();
        foreach (var l in lines)
        {
            if (!parts.TryGetValue(l.Sku, out var p) || (p.StockQty - p.ReservedQty) < l.RequestedQty)
                shortages.Add($"{l.Sku} (cần {l.RequestedQty}, khả dụng {(p != null ? Math.Max(0, p.StockQty - p.ReservedQty) : 0)})");
        }
        if (shortages.Count > 0)
            throw new InvalidOperationException("Thiếu tồn khả dụng để giữ chỗ: " + string.Join("; ", shortages));

        foreach (var l in lines)
        {
            var p = parts[l.Sku];
            p.ReservedQty += l.RequestedQty;
            l.ReservedQty = l.RequestedQty;
        }
        wr.Status = WorkshopReqStatus.Reserved;
        wr.ReservedAt = DateTime.Now;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { wr.ReqNo, status = wr.Status.ToString(), wr.ReservedAt };
    }

    public async Task<object?> IssueWorkshopReqAsync(string reqNo)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var wr = await db.WorkshopRequisitions.FirstOrDefaultAsync(x => x.OrgId == Org && x.ReqNo == reqNo.Trim());
        if (wr is null) return null;
        if (wr.Status is not (WorkshopReqStatus.Reserved or WorkshopReqStatus.Requested))
            throw new InvalidOperationException($"Phiếu {wr.ReqNo} ở trạng thái {wr.Status} — không thể xuất kho xưởng.");

        var lines = await db.WorkshopReqLines.Where(l => l.OrgId == Org && l.RequisitionId == wr.Id).ToListAsync();
        var parts = await db.Parts.Where(p => p.OrgId == Org && lines.Select(x => x.Sku).Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);

        foreach (var l in lines)
        {
            var p = parts[l.Sku];
            var availIncludingOwnReserve = p.StockQty - Math.Max(0, p.ReservedQty - l.ReservedQty);
            if (availIncludingOwnReserve < l.RequestedQty)
                throw new InvalidOperationException($"Không đủ tồn {l.Sku} để xuất xưởng (khả dụng {availIncludingOwnReserve}, cần {l.RequestedQty}).");
        }

        foreach (var l in lines)
        {
            var p = parts[l.Sku];
            p.ReservedQty = Math.Max(0, p.ReservedQty - l.ReservedQty);
            p.StockQty -= l.RequestedQty;
            l.ReservedQty = 0;
            l.IssuedQty = l.RequestedQty;
            RecordMove(p, "WORKSHOP_OUT", -l.RequestedQty, wr.RoNo, wr.WarehouseCode,
                $"Xuất xưởng {wr.RoNo} ({wr.LicensePlate ?? wr.VehicleModel ?? ""}) cho KTV {wr.TechnicianName}", wr.TechnicianName);
        }
        wr.Status = WorkshopReqStatus.Issued;
        wr.IssuedAt = DateTime.Now;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { wr.ReqNo, wr.RoNo, status = wr.Status.ToString(), wr.IssuedAt };
    }

    public async Task<object?> ReturnWorkshopReqAsync(string reqNo, ReturnWorkshopReqDto dto)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var wr = await db.WorkshopRequisitions.FirstOrDefaultAsync(x => x.OrgId == Org && x.ReqNo == reqNo.Trim());
        if (wr is null) return null;
        if (wr.Status is not (WorkshopReqStatus.Issued or WorkshopReqStatus.ReturnedUnused))
            throw new InvalidOperationException($"Chỉ hoàn trả phụ tùng sau khi đã xuất kho (hiện tại: {wr.Status}).");

        var lines = await db.WorkshopReqLines.Where(l => l.OrgId == Org && l.RequisitionId == wr.Id).ToListAsync();
        var lineMap = lines.ToDictionary(l => l.Sku, StringComparer.OrdinalIgnoreCase);
        var parts = await db.Parts.Where(p => p.OrgId == Org && lines.Select(x => x.Sku).Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);

        int returnedTotal = 0;
        foreach (var rl in dto.Lines)
        {
            if (!lineMap.TryGetValue(rl.Sku.Trim(), out var line))
                throw new InvalidOperationException($"SKU {rl.Sku} không thuộc phiếu {wr.ReqNo}.");
            if (rl.CoreReturned.HasValue) line.CoreReturned = rl.CoreReturned.Value;
            if (rl.ReturnQty <= 0) continue;
            var maxRet = line.IssuedQty - line.ReturnedQty;
            if (rl.ReturnQty > maxRet)
                throw new InvalidOperationException($"SKU {line.Sku} trả vượt số đã xuất ({rl.ReturnQty} > {maxRet}).");
            var p = parts[line.Sku];
            p.StockQty += rl.ReturnQty;
            line.ReturnedQty += rl.ReturnQty;
            returnedTotal += rl.ReturnQty;
            RecordMove(p, "WORKSHOP_RETURN", rl.ReturnQty, wr.ReqNo, wr.WarehouseCode,
                $"KTV {wr.TechnicianName} trả lại phụ tùng thừa từ {wr.RoNo}", wr.TechnicianName);
        }

        if (returnedTotal > 0)
        {
            wr.Status = WorkshopReqStatus.ReturnedUnused;
            wr.ReturnedAt = DateTime.Now;
        }
        if (!string.IsNullOrWhiteSpace(dto.Note)) wr.Note = dto.Note.Trim();
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { wr.ReqNo, status = wr.Status.ToString(), returnedTotal, wr.ReturnedAt };
    }

    public async Task<object?> CancelWorkshopReqAsync(string reqNo)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var wr = await db.WorkshopRequisitions.FirstOrDefaultAsync(x => x.OrgId == Org && x.ReqNo == reqNo.Trim());
        if (wr is null) return null;
        if (wr.Status is WorkshopReqStatus.Issued or WorkshopReqStatus.ReturnedUnused or WorkshopReqStatus.Cancelled)
            throw new InvalidOperationException($"Phiếu {wr.ReqNo} ở trạng thái {wr.Status} — không thể hủy.");

        if (wr.Status == WorkshopReqStatus.Reserved)
        {
            var lines = await db.WorkshopReqLines.Where(l => l.OrgId == Org && l.RequisitionId == wr.Id).ToListAsync();
            var parts = await db.Parts.Where(p => p.OrgId == Org && lines.Select(x => x.Sku).Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);
            foreach (var l in lines)
            {
                if (parts.TryGetValue(l.Sku, out var p))
                    p.ReservedQty = Math.Max(0, p.ReservedQty - l.ReservedQty);
                l.ReservedQty = 0;
            }
        }
        wr.Status = WorkshopReqStatus.Cancelled;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { wr.ReqNo, status = wr.Status.ToString() };
    }

    // ===== 3. INTER-WAREHOUSE STOCK TRANSFER =====
    public async Task<object> ListTransfersAsync(string? status = null)
    {
        var q = db.StockTransfers.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<StockTransferStatus>(status, true, out var st))
            q = q.Where(x => x.Status == st);
        var items = await q.OrderByDescending(x => x.Id).Take(300).ToListAsync();
        var ids = items.Select(x => x.Id).ToList();
        var lineStats = await db.StockTransferLines.AsNoTracking().Where(l => ids.Contains(l.TransferId))
            .GroupBy(l => l.TransferId)
            .Select(g => new { Id = g.Key, Lines = g.Count(), Sent = g.Sum(x => x.SentQty), Rec = g.Sum(x => x.ReceivedQty) })
            .ToDictionaryAsync(x => x.Id);

        return new
        {
            count = items.Count,
            items = items.Select(t => new
            {
                t.Id, t.TransferNo, t.FromWarehouseCode, t.ToWarehouseCode, t.CarrierName, t.TrackingNo,
                status = t.Status.ToString(), t.TotalValue, t.Note, t.DiscrepancyNote, t.CreatedBy,
                t.CreatedAt, t.DispatchedAt, t.ReceivedAt,
                lineCount = lineStats.TryGetValue(t.Id, out var ls) ? ls.Lines : 0,
                sentQty = lineStats.TryGetValue(t.Id, out var ls2) ? ls2.Sent : 0,
                receivedQty = lineStats.TryGetValue(t.Id, out var ls3) ? ls3.Rec : 0
            })
        };
    }

    public async Task<object?> GetTransferAsync(string transferNo)
    {
        var tr = await db.StockTransfers.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.TransferNo == transferNo.Trim());
        if (tr is null) return null;
        var lines = await db.StockTransferLines.AsNoTracking().Where(l => l.OrgId == Org && l.TransferId == tr.Id).OrderBy(l => l.Id).ToListAsync();
        return new
        {
            tr.Id, tr.TransferNo, tr.FromWarehouseCode, tr.ToWarehouseCode, tr.CarrierName, tr.TrackingNo,
            status = tr.Status.ToString(), tr.TotalValue, tr.Note, tr.DiscrepancyNote, tr.CreatedBy,
            tr.CreatedAt, tr.DispatchedAt, tr.ReceivedAt, lines
        };
    }

    public async Task<object> CreateTransferAsync(CreateTransferDto dto)
    {
        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new InvalidOperationException("Phiếu điều chuyển phải có ít nhất 1 dòng phụ tùng.");
        var fromWh = dto.FromWarehouseCode.Trim().ToUpperInvariant();
        var toWh = dto.ToWarehouseCode.Trim().ToUpperInvariant();
        if (fromWh == toWh) throw new InvalidOperationException("Kho xuất và kho nhận phải khác nhau.");

        var skus = dto.Lines.Select(l => l.Sku.Trim().ToUpperInvariant()).Distinct().ToList();
        var parts = await db.Parts.Where(p => p.OrgId == Org && skus.Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);
        var missing = skus.Except(parts.Keys).ToList();
        if (missing.Count > 0) throw new InvalidOperationException("Không tìm thấy SKU: " + string.Join(", ", missing));

        var trNo = "TRF-WH-" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99);
        var tr = new StockTransfer
        {
            OrgId = Org, TransferNo = trNo, FromWarehouseCode = fromWh, ToWarehouseCode = toWh,
            CarrierName = dto.CarrierName?.Trim(), TrackingNo = dto.TrackingNo?.Trim(),
            Status = StockTransferStatus.Draft, Note = dto.Note?.Trim(), CreatedBy = "Điều vận kho"
        };
        db.StockTransfers.Add(tr);
        await db.SaveChangesAsync();

        decimal total = 0;
        var lines = new List<StockTransferLine>();
        foreach (var l in dto.Lines)
        {
            var p = parts[l.Sku.Trim().ToUpperInvariant()];
            var qty = Math.Max(1, l.Qty);
            var lv = p.CostPrice * qty;
            total += lv;
            lines.Add(new StockTransferLine
            {
                OrgId = Org, TransferId = tr.Id, Sku = p.Sku, PartName = p.Name, Unit = p.Unit,
                SentQty = qty, UnitCost = p.CostPrice, LineValue = lv
            });
        }
        tr.TotalValue = total;
        db.StockTransferLines.AddRange(lines);
        await db.SaveChangesAsync();
        return new { tr.TransferNo, tr.FromWarehouseCode, tr.ToWarehouseCode, status = tr.Status.ToString(), tr.TotalValue };
    }

    public async Task<object?> DispatchTransferAsync(string transferNo)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var tr = await db.StockTransfers.FirstOrDefaultAsync(x => x.OrgId == Org && x.TransferNo == transferNo.Trim());
        if (tr is null) return null;
        if (tr.Status != StockTransferStatus.Draft)
            throw new InvalidOperationException($"Phiếu {tr.TransferNo} ở trạng thái {tr.Status} — chỉ xuất chuyển từ Draft.");

        var lines = await db.StockTransferLines.Where(l => l.OrgId == Org && l.TransferId == tr.Id).ToListAsync();
        var parts = await db.Parts.Where(p => p.OrgId == Org && lines.Select(x => x.Sku).Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);

        foreach (var l in lines)
        {
            if (!parts.TryGetValue(l.Sku, out var p) || (p.StockQty - p.ReservedQty) < l.SentQty)
                throw new InvalidOperationException($"Không đủ tồn khả dụng {l.Sku} để điều chuyển.");
        }

        foreach (var l in lines)
        {
            var p = parts[l.Sku];
            p.StockQty -= l.SentQty;
            RecordMove(p, "TRANSFER_OUT", -l.SentQty, tr.TransferNo, tr.FromWarehouseCode,
                $"Xuất điều chuyển {tr.FromWarehouseCode} → {tr.ToWarehouseCode} (In-Transit)", "Điều vận kho");
        }
        tr.Status = StockTransferStatus.InTransit;
        tr.DispatchedAt = DateTime.Now;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { tr.TransferNo, status = tr.Status.ToString(), tr.DispatchedAt };
    }

    public async Task<object?> ReceiveTransferAsync(string transferNo, ReceiveTransferDto dto)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var tr = await db.StockTransfers.FirstOrDefaultAsync(x => x.OrgId == Org && x.TransferNo == transferNo.Trim());
        if (tr is null) return null;
        if (tr.Status != StockTransferStatus.InTransit)
            throw new InvalidOperationException($"Chỉ nhận điều chuyển khi đang InTransit (hiện tại: {tr.Status}).");

        var lines = await db.StockTransferLines.Where(l => l.OrgId == Org && l.TransferId == tr.Id).ToListAsync();
        var lineMap = lines.ToDictionary(l => l.Sku, StringComparer.OrdinalIgnoreCase);
        var parts = await db.Parts.Where(p => p.OrgId == Org && lines.Select(x => x.Sku).Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);

        bool hasDiscrepancy = false;
        foreach (var rl in dto.Lines)
        {
            if (!lineMap.TryGetValue(rl.Sku.Trim(), out var line)) continue;
            if (rl.ReceivedQty < 0 || rl.DamagedQty < 0 || rl.ReceivedQty + rl.DamagedQty > line.SentQty)
                throw new InvalidOperationException($"Số lượng nhận/hỏng của {line.Sku} vượt quá số gửi ({line.SentQty}).");

            line.ReceivedQty = rl.ReceivedQty;
            line.DamagedQty = rl.DamagedQty;
            if (rl.ReceivedQty != line.SentQty || rl.DamagedQty > 0) hasDiscrepancy = true;

            if (rl.ReceivedQty > 0 && parts.TryGetValue(line.Sku, out var p))
            {
                p.StockQty += rl.ReceivedQty;
                RecordMove(p, "TRANSFER_IN", rl.ReceivedQty, tr.TransferNo, tr.ToWarehouseCode,
                    $"Nhận điều chuyển từ {tr.FromWarehouseCode} → {tr.ToWarehouseCode}" + (rl.DamagedQty > 0 ? $" (Hỏng {rl.DamagedQty})" : ""), "Thủ kho nhận");
            }
        }

        tr.Status = hasDiscrepancy ? StockTransferStatus.Discrepancy : StockTransferStatus.Received;
        tr.ReceivedAt = DateTime.Now;
        if (!string.IsNullOrWhiteSpace(dto.DiscrepancyNote)) tr.DiscrepancyNote = dto.DiscrepancyNote.Trim();
        else if (hasDiscrepancy && string.IsNullOrWhiteSpace(tr.DiscrepancyNote))
            tr.DiscrepancyNote = "Phát hiện chênh lệch / hư hỏng khi kiểm nhận tại kho đích.";

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { tr.TransferNo, status = tr.Status.ToString(), tr.DiscrepancyNote, tr.ReceivedAt };
    }

    public async Task<object?> CancelTransferAsync(string transferNo)
    {
        var tr = await db.StockTransfers.FirstOrDefaultAsync(x => x.OrgId == Org && x.TransferNo == transferNo.Trim());
        if (tr is null) return null;
        if (tr.Status != StockTransferStatus.Draft)
            throw new InvalidOperationException("Chỉ hủy được phiếu điều chuyển ở trạng thái Draft.");
        tr.Status = StockTransferStatus.Cancelled;
        await db.SaveChangesAsync();
        return new { tr.TransferNo, status = tr.Status.ToString() };
    }

    // ===== 4. CYCLE COUNT / STOCK-TAKE & SHRINKAGE APPROVAL =====
    public async Task<object> ListCycleCountsAsync(string? status = null)
    {
        var q = db.CycleCountSheets.AsNoTracking().Where(x => x.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<CycleCountStatus>(status, true, out var st))
            q = q.Where(x => x.Status == st);
        var items = await q.OrderByDescending(x => x.Id).Take(200).ToListAsync();
        var ids = items.Select(x => x.Id).ToList();
        var lineCounts = await db.CycleCountLines.AsNoTracking().Where(l => ids.Contains(l.CycleCountId))
            .GroupBy(l => l.CycleCountId).Select(g => new { Id = g.Key, Lines = g.Count() }).ToDictionaryAsync(x => x.Id, x => x.Lines);
        return new
        {
            count = items.Count,
            items = items.Select(c => new
            {
                c.Id, c.CountNo, c.WarehouseCode, c.AbcScope, c.BlindCount, status = c.Status.ToString(),
                c.TotalSystemQty, c.TotalCountedQty, c.TotalVarianceQty, c.TotalVarianceValue,
                c.Note, c.CreatedBy, c.ApprovedBy, c.CreatedAt, c.SubmittedAt, c.ApprovedAt,
                lineCount = lineCounts.TryGetValue(c.Id, out var lc) ? lc : 0
            })
        };
    }

    public async Task<object?> GetCycleCountAsync(string countNo)
    {
        var cc = await db.CycleCountSheets.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == Org && x.CountNo == countNo.Trim());
        if (cc is null) return null;
        var lines = await db.CycleCountLines.AsNoTracking().Where(l => l.OrgId == Org && l.CycleCountId == cc.Id).OrderBy(l => l.Sku).ToListAsync();
        var hideSystem = cc.BlindCount && cc.Status is CycleCountStatus.Scheduled or CycleCountStatus.Counting;
        return new
        {
            cc.Id, cc.CountNo, cc.WarehouseCode, cc.AbcScope, cc.BlindCount, status = cc.Status.ToString(),
            TotalSystemQty = hideSystem ? (int?)null : cc.TotalSystemQty,
            cc.TotalCountedQty,
            TotalVarianceQty = hideSystem ? (int?)null : cc.TotalVarianceQty,
            TotalVarianceValue = hideSystem ? (decimal?)null : cc.TotalVarianceValue,
            cc.Note, cc.CreatedBy, cc.ApprovedBy, cc.CreatedAt, cc.SubmittedAt, cc.ApprovedAt,
            lines = lines.Select(l => new
            {
                l.Id, l.Sku, l.PartName, l.LocationBin,
                SystemQty = hideSystem ? (int?)null : l.SystemQty,
                l.CountedQty,
                VarianceQty = hideSystem ? (int?)null : l.VarianceQty,
                l.UnitCost,
                VarianceValue = hideSystem ? (decimal?)null : l.VarianceValue,
                l.Reason
            })
        };
    }

    public async Task<object> CreateCycleCountAsync(CreateCycleCountDto dto)
    {
        var wh = string.IsNullOrWhiteSpace(dto.WarehouseCode) ? "KHO-PT01" : dto.WarehouseCode.Trim().ToUpperInvariant();
        var q = db.Parts.AsNoTracking().Where(p => p.OrgId == Org);
        if (wh != "ALL") q = q.Where(p => p.WarehouseCode == wh);
        if (dto.AbcScope is "A" or "B" or "C") q = q.Where(p => p.AbcClass == dto.AbcScope);
        if (dto.Skus is { Count: > 0 })
        {
            var skuSet = dto.Skus.Select(s => s.Trim().ToUpperInvariant()).ToHashSet();
            q = q.Where(p => skuSet.Contains(p.Sku));
        }
        var parts = await q.OrderBy(p => p.Sku).Take(50).ToListAsync();
        if (parts.Count == 0) throw new InvalidOperationException("Không có phụ tùng nào khớp phạm vi kiểm kê.");

        var countNo = "CC-" + DateTime.Now.ToString("yyMMddHHmmss");
        var cc = new CycleCountSheet
        {
            OrgId = Org, CountNo = countNo, WarehouseCode = wh, AbcScope = dto.AbcScope,
            BlindCount = dto.BlindCount, Status = CycleCountStatus.Scheduled,
            TotalSystemQty = parts.Sum(p => p.StockQty), TotalCountedQty = parts.Sum(p => p.StockQty),
            Note = dto.Note?.Trim(), CreatedBy = "Trưởng kho"
        };
        db.CycleCountSheets.Add(cc);
        await db.SaveChangesAsync();

        var lines = parts.Select(p => new CycleCountLine
        {
            OrgId = Org, CycleCountId = cc.Id, Sku = p.Sku, PartName = p.Name, LocationBin = p.LocationBin,
            SystemQty = p.StockQty, CountedQty = p.StockQty, VarianceQty = 0, UnitCost = p.CostPrice, VarianceValue = 0
        }).ToList();
        db.CycleCountLines.AddRange(lines);
        await db.SaveChangesAsync();
        return new { cc.CountNo, cc.WarehouseCode, status = cc.Status.ToString(), lines = lines.Count };
    }

    public async Task<object?> StartCycleCountAsync(string countNo)
    {
        var cc = await db.CycleCountSheets.FirstOrDefaultAsync(x => x.OrgId == Org && x.CountNo == countNo.Trim());
        if (cc is null) return null;
        if (cc.Status != CycleCountStatus.Scheduled)
            throw new InvalidOperationException($"Chỉ bắt đầu kiểm đếm từ trạng thái Scheduled (hiện tại: {cc.Status}).");
        cc.Status = CycleCountStatus.Counting;
        await db.SaveChangesAsync();
        return new { cc.CountNo, status = cc.Status.ToString() };
    }

    public async Task<object?> SubmitCycleCountAsync(string countNo, SubmitCycleCountDto dto)
    {
        var cc = await db.CycleCountSheets.FirstOrDefaultAsync(x => x.OrgId == Org && x.CountNo == countNo.Trim());
        if (cc is null) return null;
        if (cc.Status is not (CycleCountStatus.Scheduled or CycleCountStatus.Counting or CycleCountStatus.Rejected))
            throw new InvalidOperationException($"Phiếu {cc.CountNo} ở trạng thái {cc.Status} — không thể nộp kết quả đếm.");

        var lines = await db.CycleCountLines.Where(l => l.OrgId == Org && l.CycleCountId == cc.Id).ToListAsync();
        var lineMap = lines.ToDictionary(l => l.Sku, StringComparer.OrdinalIgnoreCase);

        foreach (var sl in dto.Lines)
        {
            if (!lineMap.TryGetValue(sl.Sku.Trim(), out var line)) continue;
            if (sl.CountedQty < 0) throw new InvalidOperationException($"Số đếm thực tế của {line.Sku} không được âm.");
            line.CountedQty = sl.CountedQty;
            line.VarianceQty = sl.CountedQty - line.SystemQty;
            line.VarianceValue = line.VarianceQty * line.UnitCost;
            line.Reason = sl.Reason?.Trim();
        }

        cc.TotalSystemQty = lines.Sum(l => l.SystemQty);
        cc.TotalCountedQty = lines.Sum(l => l.CountedQty);
        cc.TotalVarianceQty = lines.Sum(l => l.VarianceQty);
        cc.TotalVarianceValue = lines.Sum(l => l.VarianceValue);
        if (!string.IsNullOrWhiteSpace(dto.Note)) cc.Note = dto.Note.Trim();
        cc.Status = CycleCountStatus.Submitted;
        cc.SubmittedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return new { cc.CountNo, status = cc.Status.ToString(), cc.TotalVarianceQty, cc.TotalVarianceValue };
    }

    public async Task<object?> ApproveCycleCountAsync(string countNo, ApproveCycleCountDto dto)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var cc = await db.CycleCountSheets.FirstOrDefaultAsync(x => x.OrgId == Org && x.CountNo == countNo.Trim());
        if (cc is null) return null;
        if (cc.Status != CycleCountStatus.Submitted)
            throw new InvalidOperationException($"Chỉ duyệt chênh lệch khi phiếu ở trạng thái Submitted (hiện tại: {cc.Status}).");

        if (!dto.Approve)
        {
            cc.Status = CycleCountStatus.Rejected;
            if (!string.IsNullOrWhiteSpace(dto.Note)) cc.Note = dto.Note.Trim();
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return new { cc.CountNo, status = cc.Status.ToString() };
        }

        var lines = await db.CycleCountLines.Where(l => l.OrgId == Org && l.CycleCountId == cc.Id).ToListAsync();
        var parts = await db.Parts.Where(p => p.OrgId == Org && lines.Select(x => x.Sku).Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);

        foreach (var l in lines.Where(x => x.VarianceQty != 0))
        {
            if (!parts.TryGetValue(l.Sku, out var p)) continue;
            p.StockQty = Math.Max(0, p.StockQty + l.VarianceQty);
            RecordMove(p, "CYCLE_ADJUST", l.VarianceQty, cc.CountNo, cc.WarehouseCode,
                $"Duyệt chênh lệch kiểm kê {cc.CountNo}: {(l.VarianceQty > 0 ? "+" : "")}{l.VarianceQty} ({l.Reason ?? "Kiểm kê chu kỳ"})",
                dto.ApprovedBy ?? "Kế toán trưởng");
        }

        cc.Status = CycleCountStatus.Approved;
        cc.ApprovedBy = string.IsNullOrWhiteSpace(dto.ApprovedBy) ? "Giám đốc Kho" : dto.ApprovedBy.Trim();
        cc.ApprovedAt = DateTime.Now;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new { cc.CountNo, status = cc.Status.ToString(), cc.TotalVarianceQty, cc.TotalVarianceValue, cc.ApprovedAt };
    }

    // ===== 5. BI REPORTS =====
    public async Task<object> ReportValuationAbcAsync(string? warehouse = null, string? category = null)
    {
        var q = db.Parts.AsNoTracking().Where(p => p.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(warehouse)) q = q.Where(p => p.WarehouseCode == warehouse.Trim());
        if (!string.IsNullOrWhiteSpace(category)) q = q.Where(p => p.Category == category.Trim());

        var parts = (await q.ToListAsync()).OrderByDescending(p => p.CostPrice * p.StockQty).ToList();
        var totalCost = parts.Sum(p => p.CostPrice * p.StockQty);
        var totalSell = parts.Sum(p => p.Price * p.StockQty);

        var abcSummary = new[] { "A", "B", "C" }.Select(cls =>
        {
            var g = parts.Where(p => p.AbcClass == cls).ToList();
            var cost = g.Sum(p => p.CostPrice * p.StockQty);
            return new
            {
                abcClass = cls,
                skuCount = g.Count,
                units = g.Sum(p => p.StockQty),
                costValue = cost,
                sellValue = g.Sum(p => p.Price * p.StockQty),
                sharePct = totalCost > 0 ? Math.Round(cost * 100m / totalCost, 1) : 0m
            };
        }).ToList();

        var catSummary = parts.GroupBy(p => p.Category).Select(g => new
        {
            category = g.Key,
            skuCount = g.Count(),
            units = g.Sum(p => p.StockQty),
            costValue = g.Sum(p => p.CostPrice * p.StockQty),
            sellValue = g.Sum(p => p.Price * p.StockQty),
            grossMarginPct = g.Sum(p => p.Price * p.StockQty) > 0
                ? Math.Round((g.Sum(p => p.Price * p.StockQty) - g.Sum(p => p.CostPrice * p.StockQty)) * 100m / g.Sum(p => p.Price * p.StockQty), 1)
                : 0m
        }).OrderByDescending(x => x.costValue).ToList();

        return new
        {
            totalSkus = parts.Count,
            totalUnits = parts.Sum(p => p.StockQty),
            totalCostValue = totalCost,
            totalSellValue = totalSell,
            potentialGrossProfit = totalSell - totalCost,
            abcSummary,
            catSummary,
            items = parts.Select(p => new
            {
                p.Sku, p.OemCode, p.Name, p.Category, p.WarehouseCode, p.AbcClass,
                p.StockQty, p.CostPrice, p.Price,
                costValue = p.CostPrice * p.StockQty,
                sellValue = p.Price * p.StockQty,
                sharePct = totalCost > 0 ? Math.Round((p.CostPrice * p.StockQty) * 100m / totalCost, 2) : 0m
            })
        };
    }

    public async Task<object> ReportAgingDeadStockAsync(int minDays = 0, string? warehouse = null)
    {
        var now = DateTime.Now;
        var q = db.Parts.AsNoTracking().Where(p => p.OrgId == Org && p.StockQty > 0);
        if (!string.IsNullOrWhiteSpace(warehouse)) q = q.Where(p => p.WarehouseCode == warehouse.Trim());

        var rows = (await q.ToListAsync()).Select(p =>
        {
            var refDate = p.LastMovedAt ?? p.CreatedAt;
            var days = Math.Max(0, (int)(now - refDate).TotalDays);
            var bucket = days <= 30 ? "0-30 ngày" : days <= 90 ? "31-90 ngày" : days <= 180 ? "91-180 ngày" : ">180 ngày (Dead)";
            return new
            {
                p.Sku, p.OemCode, p.Name, p.Category, p.WarehouseCode, p.LocationBin, p.AbcClass,
                p.StockQty, p.Unit, p.CostPrice, costValue = p.CostPrice * p.StockQty,
                daysIdle = days, bucket, isSlowOrDead = days >= 90, lastMovedAt = refDate
            };
        }).Where(x => x.daysIdle >= minDays).OrderByDescending(x => x.daysIdle).ToList();

        var buckets = new[] { "0-30 ngày", "31-90 ngày", "91-180 ngày", ">180 ngày (Dead)" }.Select(b => new
        {
            bucket = b,
            skuCount = rows.Count(r => r.bucket == b),
            units = rows.Where(r => r.bucket == b).Sum(r => r.StockQty),
            costValue = rows.Where(r => r.bucket == b).Sum(r => r.costValue)
        }).ToList();

        return new
        {
            totalSlowDeadSkus = rows.Count(r => r.isSlowOrDead),
            totalSlowDeadValue = rows.Where(r => r.isSlowOrDead).Sum(r => r.costValue),
            buckets,
            items = rows
        };
    }

    public async Task<object> ReportStockoutBackorderAsync()
    {
        var onOrderBySku = await db.PurchaseOrderLines.AsNoTracking()
            .Join(db.PurchaseOrders.AsNoTracking().Where(po => po.OrgId == Org && (po.Status == PurchaseOrderStatus.Approved || po.Status == PurchaseOrderStatus.Ordered || po.Status == PurchaseOrderStatus.PartiallyReceived)),
                l => l.PurchaseOrderId, po => po.Id, (l, po) => new { l.Sku, Pending = l.OrderedQty - l.ReceivedQty })
            .GroupBy(x => x.Sku).Select(g => new { Sku = g.Key, Qty = g.Sum(x => x.Pending) })
            .ToDictionaryAsync(x => x.Sku, x => x.Qty, StringComparer.OrdinalIgnoreCase);

        var alerts = (await db.Parts.AsNoTracking().Where(p => p.OrgId == Org && (p.StockQty <= p.MinStock || (p.StockQty - p.ReservedQty) <= p.ReorderPoint))
            .OrderBy(p => p.StockQty - p.ReservedQty).ToListAsync())
            .Select(p =>
            {
                var avail = Math.Max(0, p.StockQty - p.ReservedQty);
                var onOrder = onOrderBySku.TryGetValue(p.Sku, out var q) ? q : 0;
                var deficit = Math.Max(0, p.ReorderPoint - (avail + onOrder));
                var severity = avail == 0 ? "Stockout" : avail <= p.MinStock ? "Critical" : "Warning";
                return new
                {
                    p.Sku, p.OemCode, p.Name, p.Category, p.WarehouseCode, p.PreferredSupplierCode,
                    p.StockQty, p.ReservedQty, availableQty = avail, p.MinStock, p.ReorderPoint, p.MaxStock,
                    onOrderQty = onOrder, netDeficit = deficit, severity,
                    estimatedLostRevenue = deficit * p.Price,
                    suggestedBuyQty = Math.Max(10, p.MaxStock - (avail + onOrder))
                };
            }).ToList();

        return new
        {
            stockoutCount = alerts.Count(a => a.severity == "Stockout"),
            criticalCount = alerts.Count(a => a.severity == "Critical"),
            warningCount = alerts.Count(a => a.severity == "Warning"),
            totalEstimatedLostRevenue = alerts.Sum(a => a.estimatedLostRevenue),
            items = alerts
        };
    }
}
