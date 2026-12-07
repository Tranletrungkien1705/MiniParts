using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;

namespace MiniParts.Services;

public record AddPartDto(string Sku, string Name, string? Unit, decimal Price, int StockQty, string? OemCode = null, string? Category = null, string? LocationBin = null, decimal? CostPrice = null, int? MinStock = null);
public record AdjustStockDto(int Delta, string? RefNo = null, string? Note = null);
public record StockTxDto(int Qty, string? RefNo = null, string? Note = null, string? CreatedBy = null);
public record OrderLineDto(string Sku, int Qty);
public record CreateOrderDto(string DealerCode, List<OrderLineDto> Lines, string? OrderNo = null);

public interface IPartsService
{
    Task<object> AddPartAsync(AddPartDto dto);
    Task<object> ListPartsAsync(string? q, string? category = null, bool? lowStockOnly = null);
    Task<object?> PartDetailAsync(string sku);
    Task<object?> AdjustStockAsync(string sku, int delta, string? refNo = null, string? note = null);
    Task<object?> StockInAsync(string sku, StockTxDto dto);
    Task<object?> StockOutAsync(string sku, StockTxDto dto);
    Task<object> StockCardAsync(string? sku, int take = 100);
    Task<object> ReorderAlertsAsync();
    Task<object> StatsAsync();
    Task<object> CreateOrderAsync(CreateOrderDto dto);
    Task<object?> ConfirmOrderAsync(string orderNo);
    Task<object?> ShipOrderAsync(string orderNo);
    Task<object?> CancelOrderAsync(string orderNo);
    Task<object> ListOrdersAsync(string? status, string? dealer);
    Task<object?> OrderDetailAsync(string orderNo);
}

public sealed class PartsService(AppDbContext db, ITenantContext tenant) : IPartsService
{
    private Guid Org => tenant.OrgId;

    private void RecordMove(Part p, string type, int delta, string? refNo, string? note, string? by = null)
    {
        db.StockMovements.Add(new StockMovement
        {
            OrgId = Org, Sku = p.Sku, PartName = p.Name, MovementType = type,
            Qty = delta, BalanceAfter = p.StockQty, RefNo = refNo,
            WarehouseCode = "KHO-PT01", Note = note, CreatedBy = by ?? "Hệ thống", At = DateTime.Now
        });
    }

    public async Task<object> AddPartAsync(AddPartDto dto)
    {
        if (dto.Price < 0) throw new InvalidOperationException("Giá bán không được âm.");
        if (dto.StockQty < 0) throw new InvalidOperationException("Số lượng tồn không được âm.");
        var sku = dto.Sku.Trim().ToUpperInvariant();
        var p = await db.Parts.FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == sku);
        if (p is null)
        {
            p = new Part
            {
                OrgId = Org, Sku = sku, OemCode = dto.OemCode?.Trim(), Name = dto.Name.Trim(),
                Category = string.IsNullOrWhiteSpace(dto.Category) ? "Bảo dưỡng" : dto.Category.Trim(),
                Unit = string.IsNullOrWhiteSpace(dto.Unit) ? "Cái" : dto.Unit.Trim(),
                LocationBin = dto.LocationBin?.Trim(), CostPrice = dto.CostPrice ?? Math.Round(dto.Price * 0.72m, 0),
                Price = dto.Price, StockQty = dto.StockQty, MinStock = Math.Max(0, dto.MinStock ?? 10),
                UpdatedAt = DateTime.Now
            };
            db.Parts.Add(p);
            if (p.StockQty > 0) RecordMove(p, "IN", p.StockQty, "NK-MOI", "Khởi tạo tồn kho SKU mới");
        }
        else
        {
            p.Name = dto.Name.Trim();
            if (!string.IsNullOrWhiteSpace(dto.OemCode)) p.OemCode = dto.OemCode.Trim();
            if (!string.IsNullOrWhiteSpace(dto.Category)) p.Category = dto.Category.Trim();
            if (!string.IsNullOrWhiteSpace(dto.Unit)) p.Unit = dto.Unit.Trim();
            if (!string.IsNullOrWhiteSpace(dto.LocationBin)) p.LocationBin = dto.LocationBin.Trim();
            if (dto.CostPrice.HasValue) p.CostPrice = dto.CostPrice.Value;
            if (dto.MinStock.HasValue) p.MinStock = Math.Max(0, dto.MinStock.Value);
            p.Price = dto.Price;
            if (p.StockQty != dto.StockQty)
            {
                var delta = dto.StockQty - p.StockQty;
                p.StockQty = dto.StockQty;
                RecordMove(p, "ADJUST", delta, "DC-MASTER", "Cập nhật tồn kho từ danh mục");
            }
            p.UpdatedAt = DateTime.Now;
        }
        await db.SaveChangesAsync();
        return new { p.Sku, p.OemCode, p.Name, p.Category, p.Unit, p.LocationBin, p.CostPrice, p.Price, p.StockQty, p.MinStock, lowStock = p.StockQty <= p.MinStock };
    }

    public async Task<object> ListPartsAsync(string? q, string? category = null, bool? lowStockOnly = null)
    {
        var query = db.Parts.Where(p => p.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var kw = $"%{q.Trim()}%";
            query = db.Database.IsNpgsql()
                ? query.Where(p => EF.Functions.ILike(p.Sku, kw) || EF.Functions.ILike(p.Name, kw) || (p.OemCode != null && EF.Functions.ILike(p.OemCode, kw)))
                : query.Where(p => EF.Functions.Like(p.Sku, kw) || EF.Functions.Like(p.Name, kw) || (p.OemCode != null && EF.Functions.Like(p.OemCode, kw)));
        }
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(p => p.Category == category.Trim());
        if (lowStockOnly == true) query = query.Where(p => p.StockQty <= p.MinStock);

        var items = await query.OrderBy(p => p.Sku).Take(500)
            .Select(p => new
            {
                p.Sku, p.OemCode, p.Name, p.Category, p.Unit, p.LocationBin, p.CostPrice, p.Price,
                p.StockQty, p.MinStock, lowStock = p.StockQty <= p.MinStock,
                stockValue = p.Price * p.StockQty, p.UpdatedAt
            }).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object?> PartDetailAsync(string sku)
    {
        sku = sku.Trim().ToUpperInvariant();
        var p = await db.Parts.FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == sku);
        if (p is null) return null;
        var moves = await db.StockMovements.Where(m => m.OrgId == Org && m.Sku == sku).OrderByDescending(m => m.Id).Take(50)
            .Select(m => new { m.Id, m.MovementType, m.Qty, m.BalanceAfter, m.RefNo, m.WarehouseCode, m.Note, m.CreatedBy, m.At }).ToListAsync();
        return new
        {
            p.Sku, p.OemCode, p.Name, p.Category, p.Unit, p.LocationBin, p.CostPrice, p.Price,
            p.StockQty, p.MinStock, lowStock = p.StockQty <= p.MinStock, stockValue = p.Price * p.StockQty,
            p.CreatedAt, p.UpdatedAt, movements = moves
        };
    }

    public async Task<object?> AdjustStockAsync(string sku, int delta, string? refNo = null, string? note = null)
    {
        sku = sku.Trim().ToUpperInvariant();
        var p = await db.Parts.FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == sku);
        if (p is null) return null;
        if (p.StockQty + delta < 0)
            throw new InvalidOperationException($"Không đủ tồn kho {sku}: hiện có {p.StockQty}, yêu cầu trừ {Math.Abs(delta)}.");
        p.StockQty += delta;
        p.UpdatedAt = DateTime.Now;
        RecordMove(p, delta >= 0 ? "IN" : "OUT", delta, refNo ?? "ADJ-" + DateTime.Now.ToString("yyMMddHHmm"), note ?? "Điều chỉnh tồn kho");
        await db.SaveChangesAsync();
        return new { p.Sku, p.StockQty, lowStock = p.StockQty <= p.MinStock };
    }

    public async Task<object?> StockInAsync(string sku, StockTxDto dto)
    {
        if (dto.Qty <= 0) throw new InvalidOperationException("Số lượng nhập kho phải > 0.");
        sku = sku.Trim().ToUpperInvariant();
        var p = await db.Parts.FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == sku);
        if (p is null) return null;
        p.StockQty += dto.Qty;
        p.UpdatedAt = DateTime.Now;
        var refNo = string.IsNullOrWhiteSpace(dto.RefNo) ? "NK" + DateTime.Now.ToString("yyMMddHHmmss") : dto.RefNo.Trim();
        RecordMove(p, "IN", dto.Qty, refNo, dto.Note ?? "Nhập kho phụ tùng", dto.CreatedBy);
        await db.SaveChangesAsync();
        return new { p.Sku, p.Name, added = dto.Qty, p.StockQty, refNo, lowStock = p.StockQty <= p.MinStock };
    }

    public async Task<object?> StockOutAsync(string sku, StockTxDto dto)
    {
        if (dto.Qty <= 0) throw new InvalidOperationException("Số lượng xuất kho phải > 0.");
        sku = sku.Trim().ToUpperInvariant();
        var p = await db.Parts.FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == sku);
        if (p is null) return null;
        if (p.StockQty < dto.Qty)
            throw new InvalidOperationException($"Tồn kho {p.Sku} không đủ để xuất: hiện còn {p.StockQty} {p.Unit}, yêu cầu xuất {dto.Qty}.");
        p.StockQty -= dto.Qty;
        p.UpdatedAt = DateTime.Now;
        var refNo = string.IsNullOrWhiteSpace(dto.RefNo) ? "XK" + DateTime.Now.ToString("yyMMddHHmmss") : dto.RefNo.Trim();
        RecordMove(p, "OUT", -dto.Qty, refNo, dto.Note ?? "Xuất kho phụ tùng", dto.CreatedBy);
        await db.SaveChangesAsync();
        return new { p.Sku, p.Name, issued = dto.Qty, p.StockQty, refNo, lowStock = p.StockQty <= p.MinStock };
    }

    public async Task<object> StockCardAsync(string? sku, int take = 100)
    {
        var q = db.StockMovements.Where(m => m.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(sku)) { var s = sku.Trim().ToUpperInvariant(); q = q.Where(m => m.Sku == s); }
        var items = await q.OrderByDescending(m => m.Id).Take(Math.Clamp(take, 1, 500))
            .Select(m => new { m.Id, m.Sku, m.PartName, m.MovementType, m.Qty, m.BalanceAfter, m.RefNo, m.WarehouseCode, m.Note, m.CreatedBy, m.At })
            .ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object> ReorderAlertsAsync()
    {
        var items = await db.Parts.Where(p => p.OrgId == Org && p.StockQty <= p.MinStock).OrderBy(p => p.StockQty)
            .Select(p => new
            {
                p.Sku, p.OemCode, p.Name, p.Category, p.Unit, p.LocationBin,
                p.StockQty, p.MinStock, deficit = Math.Max(0, p.MinStock - p.StockQty),
                suggestedOrderQty = Math.Max(10, p.MinStock * 2 - p.StockQty), p.CostPrice
            }).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object> StatsAsync()
    {
        var parts = await db.Parts.Where(p => p.OrgId == Org).ToListAsync();
        var orders = await db.Orders.Where(o => o.OrgId == Org).ToListAsync();
        var byCategory = parts.GroupBy(p => p.Category).Select(g => new { category = g.Key, count = g.Count(), qty = g.Sum(x => x.StockQty) }).ToList();
        return new
        {
            totalSkus = parts.Count,
            totalUnits = parts.Sum(p => p.StockQty),
            inventoryValue = parts.Sum(p => p.Price * p.StockQty),
            lowStockCount = parts.Count(p => p.StockQty <= p.MinStock),
            outOfStockCount = parts.Count(p => p.StockQty == 0),
            ordersTotal = orders.Count,
            ordersDraft = orders.Count(o => o.Status == PartsOrderStatus.Draft),
            ordersConfirmed = orders.Count(o => o.Status == PartsOrderStatus.Confirmed),
            ordersShipped = orders.Count(o => o.Status == PartsOrderStatus.Shipped),
            byCategory
        };
    }

    public async Task<object> CreateOrderAsync(CreateOrderDto dto)
    {
        if (dto.Lines is null || dto.Lines.Count == 0) throw new InvalidOperationException("Đơn phải có ít nhất 1 dòng.");
        var skus = dto.Lines.Select(l => l.Sku.Trim().ToUpperInvariant()).Distinct().ToList();
        var parts = await db.Parts.Where(p => p.OrgId == Org && skus.Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);
        var missing = skus.Except(parts.Keys).ToList();
        if (missing.Count > 0) throw new InvalidOperationException("SKU không tồn tại: " + string.Join(", ", missing));

        var orderNo = string.IsNullOrWhiteSpace(dto.OrderNo) ? "PO" + DateTime.Now.ToString("yyMMddHHmmss") + Random.Shared.Next(10, 99) : dto.OrderNo!.Trim();
        var order = new PartsOrder { OrgId = Org, OrderNo = orderNo, DealerCode = dto.DealerCode.Trim(), Status = PartsOrderStatus.Draft };
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        decimal total = 0;
        foreach (var l in dto.Lines)
        {
            var p = parts[l.Sku.Trim().ToUpperInvariant()];
            var qty = Math.Max(1, l.Qty);
            var lineTotal = p.Price * qty;
            total += lineTotal;
            db.OrderLines.Add(new PartsOrderLine { OrgId = Org, OrderId = order.Id, Sku = p.Sku, Name = p.Name, Qty = qty, UnitPrice = p.Price, LineTotal = lineTotal });
        }
        order.Total = total;
        await db.SaveChangesAsync();
        return new { order.OrderNo, order.DealerCode, order.Total, lines = dto.Lines.Count, status = order.Status.ToString() };
    }

    public async Task<object?> ConfirmOrderAsync(string orderNo)
    {
        orderNo = orderNo.Trim();
        var order = await db.Orders.FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == orderNo);
        if (order is null || order.Status != PartsOrderStatus.Draft) return null;
        var lines = await db.OrderLines.Where(l => l.OrgId == Org && l.OrderId == order.Id).ToListAsync();
        var parts = await db.Parts.Where(p => p.OrgId == Org && lines.Select(x => x.Sku).Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);
        var shortage = lines.Where(l => !parts.ContainsKey(l.Sku) || parts[l.Sku].StockQty < l.Qty)
            .Select(l => $"{l.Sku} (cần {l.Qty}, còn {(parts.TryGetValue(l.Sku, out var pp) ? pp.StockQty : 0)})").ToList();
        if (shortage.Count > 0) throw new InvalidOperationException("Thiếu tồn: " + string.Join("; ", shortage));
        foreach (var l in lines)
        {
            var p = parts[l.Sku];
            p.StockQty -= l.Qty;
            p.UpdatedAt = DateTime.Now;
            RecordMove(p, "ORDER_OUT", -l.Qty, order.OrderNo, $"Xuất theo đơn đại lý {order.DealerCode}");
        }
        order.Status = PartsOrderStatus.Confirmed; order.ConfirmedAt = DateTime.Now;
        await db.SaveChangesAsync();
        return new { order.OrderNo, status = order.Status.ToString(), order.Total, order.ConfirmedAt };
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
        var order = await db.Orders.FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == orderNo);
        if (order is null) return null;
        if (order.Status is PartsOrderStatus.Shipped or PartsOrderStatus.Cancelled)
            throw new InvalidOperationException($"Đơn {order.OrderNo} ở trạng thái {order.Status} — không thể hủy.");
        if (order.Status == PartsOrderStatus.Confirmed)
        {
            var lines = await db.OrderLines.Where(l => l.OrgId == Org && l.OrderId == order.Id).ToListAsync();
            var parts = await db.Parts.Where(p => p.OrgId == Org && lines.Select(x => x.Sku).Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);
            foreach (var l in lines)
            {
                if (parts.TryGetValue(l.Sku, out var p))
                {
                    p.StockQty += l.Qty;
                    p.UpdatedAt = DateTime.Now;
                    RecordMove(p, "ORDER_CANCEL", l.Qty, order.OrderNo, $"Hoàn kho do hủy đơn {order.OrderNo}");
                }
            }
        }
        order.Status = PartsOrderStatus.Cancelled;
        await db.SaveChangesAsync();
        return new { order.OrderNo, status = order.Status.ToString() };
    }

    public async Task<object> ListOrdersAsync(string? status, string? dealer)
    {
        var q = db.Orders.Where(o => o.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<PartsOrderStatus>(status, true, out var st)) q = q.Where(o => o.Status == st);
        if (!string.IsNullOrWhiteSpace(dealer)) q = q.Where(o => o.DealerCode == dealer.Trim());
        var items = await q.OrderByDescending(o => o.Id).Take(500)
            .Select(o => new { o.OrderNo, o.DealerCode, status = o.Status.ToString(), o.Total, o.CreatedAt, o.ConfirmedAt, o.ShippedAt }).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object?> OrderDetailAsync(string orderNo)
    {
        orderNo = orderNo.Trim();
        var order = await db.Orders.FirstOrDefaultAsync(o => o.OrgId == Org && o.OrderNo == orderNo);
        if (order is null) return null;
        var lines = await db.OrderLines.Where(l => l.OrgId == Org && l.OrderId == order.Id)
            .Select(l => new { l.Sku, l.Name, l.Qty, l.UnitPrice, l.LineTotal }).ToListAsync();
        return new { order.OrderNo, order.DealerCode, status = order.Status.ToString(), order.Total, order.CreatedAt, order.ConfirmedAt, order.ShippedAt, lines };
    }
}
