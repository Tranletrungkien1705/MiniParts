using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;

namespace MiniParts.Services;

public record AddPartDto(string Sku, string Name, string? Unit, decimal Price, int StockQty);
public record AdjustStockDto(int Delta);
public record OrderLineDto(string Sku, int Qty);
public record CreateOrderDto(string DealerCode, List<OrderLineDto> Lines, string? OrderNo);

public interface IPartsService
{
    Task<object> AddPartAsync(AddPartDto dto);
    Task<object> ListPartsAsync(string? q);
    Task<object?> AdjustStockAsync(string sku, int delta);
    Task<object> CreateOrderAsync(CreateOrderDto dto);
    Task<object?> ConfirmOrderAsync(string orderNo);
    Task<object?> ShipOrderAsync(string orderNo);
    Task<object> ListOrdersAsync(string? status, string? dealer);
    Task<object?> OrderDetailAsync(string orderNo);
}

public sealed class PartsService(AppDbContext db, ITenantContext tenant) : IPartsService
{
    private Guid Org => tenant.OrgId;

    public async Task<object> AddPartAsync(AddPartDto dto)
    {
        var sku = dto.Sku.Trim().ToUpperInvariant();
        var p = await db.Parts.FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == sku);
        if (p is null)
        {
            p = new Part { OrgId = Org, Sku = sku, Name = dto.Name.Trim(), Unit = dto.Unit ?? "Cái", Price = dto.Price, StockQty = dto.StockQty };
            db.Parts.Add(p);
        }
        else { p.Name = dto.Name.Trim(); p.Unit = dto.Unit ?? p.Unit; p.Price = dto.Price; p.StockQty = dto.StockQty; }
        await db.SaveChangesAsync();
        return new { p.Sku, p.Name, p.Unit, p.Price, p.StockQty };
    }

    public async Task<object> ListPartsAsync(string? q)
    {
        var query = db.Parts.Where(p => p.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(p => p.Sku.Contains(q) || p.Name.Contains(q));
        var items = await query.OrderBy(p => p.Sku).Take(500)
            .Select(p => new { p.Sku, p.Name, p.Unit, p.Price, p.StockQty }).ToListAsync();
        return new { count = items.Count, items };
    }

    public async Task<object?> AdjustStockAsync(string sku, int delta)
    {
        sku = sku.Trim().ToUpperInvariant();
        var p = await db.Parts.FirstOrDefaultAsync(x => x.OrgId == Org && x.Sku == sku);
        if (p is null) return null;
        p.StockQty += delta;
        await db.SaveChangesAsync();
        return new { p.Sku, p.StockQty };
    }

    public async Task<object> CreateOrderAsync(CreateOrderDto dto)
    {
        if (dto.Lines is null || dto.Lines.Count == 0) throw new InvalidOperationException("Đơn phải có ít nhất 1 dòng.");
        var skus = dto.Lines.Select(l => l.Sku.Trim().ToUpperInvariant()).Distinct().ToList();
        var parts = await db.Parts.Where(p => p.OrgId == Org && skus.Contains(p.Sku)).ToDictionaryAsync(p => p.Sku);
        var missing = skus.Except(parts.Keys).ToList();
        if (missing.Count > 0) throw new InvalidOperationException("SKU không tồn tại: " + string.Join(", ", missing));

        var orderNo = string.IsNullOrWhiteSpace(dto.OrderNo) ? "PO" + DateTime.Now.ToString("yyMMddHHmmss") : dto.OrderNo!.Trim();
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
        // Kiểm tra tồn trước khi trừ
        var shortage = lines.Where(l => !parts.ContainsKey(l.Sku) || parts[l.Sku].StockQty < l.Qty)
            .Select(l => $"{l.Sku} (cần {l.Qty}, còn {(parts.TryGetValue(l.Sku, out var pp) ? pp.StockQty : 0)})").ToList();
        if (shortage.Count > 0) throw new InvalidOperationException("Thiếu tồn: " + string.Join("; ", shortage));
        foreach (var l in lines) parts[l.Sku].StockQty -= l.Qty;   // trừ kho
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

    public async Task<object> ListOrdersAsync(string? status, string? dealer)
    {
        var q = db.Orders.Where(o => o.OrgId == Org);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<PartsOrderStatus>(status, true, out var st)) q = q.Where(o => o.Status == st);
        if (!string.IsNullOrWhiteSpace(dealer)) q = q.Where(o => o.DealerCode == dealer);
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
