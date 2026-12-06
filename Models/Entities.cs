namespace MiniParts.Models;

public sealed class Org
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Phụ tùng (master) — OEM SKU + giá + tồn kho + mức tồn tối thiểu.</summary>
public sealed class Part
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Sku { get; set; } = "";
    public string? OemCode { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "Bảo dưỡng";
    public string Unit { get; set; } = "Cái";
    public string? LocationBin { get; set; }
    public decimal CostPrice { get; set; }
    public decimal Price { get; set; }
    public int StockQty { get; set; }
    public int MinStock { get; set; } = 10;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

/// <summary>Thẻ kho phụ tùng (Stock Card): ghi nhận mọi biến động Nhập/Xuất/Điều chỉnh tồn.</summary>
public sealed class StockMovement
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Sku { get; set; } = "";
    public string PartName { get; set; } = "";
    public string MovementType { get; set; } = "IN"; // IN | OUT | ADJUST | ORDER_OUT | ORDER_CANCEL
    public int Qty { get; set; }                     // dương khi nhập, âm khi xuất
    public int BalanceAfter { get; set; }
    public string? RefNo { get; set; }
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public string? Note { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime At { get; set; } = DateTime.Now;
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
