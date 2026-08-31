namespace MiniParts.Models;

public sealed class Org
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Phụ tùng (master) — SKU + giá + tồn kho.</summary>
public sealed class Part
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "Cái";
    public decimal Price { get; set; }
    public int StockQty { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public enum PartsOrderStatus { Draft = 0, Confirmed = 1, Shipped = 2, Cancelled = 3 }

/// <summary>Đơn đặt phụ tùng của đại lý (B2B).</summary>
public sealed class PartsOrder
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string OrderNo { get; set; } = "";
    public string DealerCode { get; set; } = "";
    public PartsOrderStatus Status { get; set; } = PartsOrderStatus.Draft;
    public decimal Total { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? ShippedAt { get; set; }
}

public sealed class PartsOrderLine
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long OrderId { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public int Qty { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
}
