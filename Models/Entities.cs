namespace MiniParts.Models;

public sealed class Org
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Nhóm phụ tùng & cấu hình thuế VAT / định mức mặc định.</summary>
public sealed class PartCategory
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int DefaultVatRate { get; set; } = 8;
    public int DefaultMinStock { get; set; } = 10;
    public string AbcPolicy { get; set; } = "B";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Kho hàng (Trung tâm phân phối, Chi nhánh, Kho xưởng, Kho cách ly).</summary>
public sealed class Warehouse
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string WarehouseType { get; set; } = "Hub"; // Hub | Branch | Workshop | Quarantine
    public string? Address { get; set; }
    public string? Province { get; set; }
    public string? ManagerName { get; set; }
    public string? Phone { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Vị trí kệ Bin trong kho.</summary>
public sealed class WarehouseBin
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public string ZoneCode { get; set; } = "A-Nhanh";
    public string BinCode { get; set; } = "";
    public string BinType { get; set; } = "Pick"; // Pick | Bulk | Receiving | Quarantine | Core
    public decimal MaxWeightKg { get; set; } = 500;
    public int OccupancyPct { get; set; } = 40;
    public bool AllowHazmat { get; set; }
    public bool IsLocked { get; set; }
    public string? Notes { get; set; }
}

/// <summary>Nhà cung cấp & Hãng OEM/OES.</summary>
public sealed class Supplier
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? TaxCode { get; set; }
    public string SupplierType { get; set; } = "OEM"; // OEM | OES | Aftermarket | Lubricant
    public string? ContactName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public int PaymentTermDays { get; set; } = 30;
    public int LeadTimeDays { get; set; } = 5;
    public decimal RatingScore { get; set; } = 4.6m;
    public decimal OnTimeRate { get; set; } = 94.5m;
    public string Status { get; set; } = "Active"; // Active | Suspended
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Đại lý B2B & Chính sách hạn mức công nợ.</summary>
public sealed class Dealer
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string DealerCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string? TaxCode { get; set; }
    public string DealerTier { get; set; } = "Tier1_3S"; // Tier1_3S | Tier2_Garage | Fleet_B2B
    public string? ContactName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public decimal CreditLimit { get; set; } = 500_000_000m;
    public decimal CurrentDebt { get; set; }
    public int MaxOverdueDays { get; set; } = 30;
    public string CreditStatus { get; set; } = "Normal"; // Normal | Warning | Blocked
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Phụ tùng (master) — OEM SKU + tương thích dòng xe + giá vốn MAC + tồn kho + Min/Max.</summary>
public sealed class Part
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Sku { get; set; } = "";
    public string? OemCode { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "Bảo dưỡng";
    public string Unit { get; set; } = "Cái";
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public string? LocationBin { get; set; }
    public string? CompatibleModels { get; set; }
    public string? PreferredSupplierCode { get; set; }
    public string? SupersededBySku { get; set; }
    public decimal CostPrice { get; set; }
    public decimal Price { get; set; }
    public int VatRate { get; set; } = 8;
    public int StockQty { get; set; }
    public int ReservedQty { get; set; }
    public int MinStock { get; set; } = 10;
    public int MaxStock { get; set; } = 100;
    public int ReorderPoint { get; set; } = 15;
    public int LeadTimeDays { get; set; } = 5;
    public string AbcClass { get; set; } = "B"; // A | B | C
    public bool RequiresCoreReturn { get; set; }
    public bool IsHazmat { get; set; }
    public DateTime? LastMovedAt { get; set; }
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
    public string MovementType { get; set; } = "IN"; // IN | OUT | ADJUST | ORDER_OUT | ORDER_CANCEL | PO_IN | WORKSHOP_OUT | WORKSHOP_RETURN | TRANSFER_OUT | TRANSFER_IN | CYCLE_ADJUST
    public int Qty { get; set; }                     // dương khi nhập, âm khi xuất
    public int BalanceAfter { get; set; }
    public decimal UnitCost { get; set; }
    public string? RefNo { get; set; }
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public string? BinCode { get; set; }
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
    public string? Note { get; set; }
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

// ===== CHUỖI CUNG ỨNG: MUA HÀNG NCC (PO) =====
public enum PurchaseOrderStatus
{
    Draft = 0,
    Approved = 1,
    Ordered = 2,
    PartiallyReceived = 3,
    Received = 4,
    Cancelled = 5
}

public sealed class PurchaseOrder
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string PoNo { get; set; } = "";
    public string SupplierCode { get; set; } = "";
    public string SupplierName { get; set; } = "";
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Draft;
    public bool IsAutoReorder { get; set; }
    public decimal Subtotal { get; set; }
    public decimal VatTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public string? Note { get; set; }
    public DateTime? ExpectedDate { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ApprovedAt { get; set; }
    public DateTime? OrderedAt { get; set; }
    public DateTime? ReceivedAt { get; set; }
}

public sealed class PurchaseOrderLine
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long PurchaseOrderId { get; set; }
    public string Sku { get; set; } = "";
    public string PartName { get; set; } = "";
    public string Unit { get; set; } = "Cái";
    public int OrderedQty { get; set; }
    public int ReceivedQty { get; set; }
    public decimal UnitCost { get; set; }
    public int VatRate { get; set; } = 8;
    public decimal LineTotal { get; set; }
}

// ===== CHUỖI CUNG ỨNG: LĨNH PHỤ TÙNG XƯỞNG (WORKSHOP REQUISITION / PICK-TO-RO) =====
public enum WorkshopReqStatus
{
    Requested = 0,
    Reserved = 1,
    Issued = 2,
    ReturnedUnused = 3,
    Cancelled = 4
}

public sealed class WorkshopRequisition
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string ReqNo { get; set; } = "";
    public string RoNo { get; set; } = "";
    public string? Vin { get; set; }
    public string? LicensePlate { get; set; }
    public string? VehicleModel { get; set; }
    public string AdvisorName { get; set; } = "";
    public string TechnicianName { get; set; } = "";
    public string Priority { get; set; } = "Normal"; // Normal | VOR | PM
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public WorkshopReqStatus Status { get; set; } = WorkshopReqStatus.Requested;
    public decimal TotalCost { get; set; }
    public decimal TotalSell { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ReservedAt { get; set; }
    public DateTime? IssuedAt { get; set; }
    public DateTime? ReturnedAt { get; set; }
}

public sealed class WorkshopReqLine
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long RequisitionId { get; set; }
    public string Sku { get; set; } = "";
    public string PartName { get; set; } = "";
    public string Unit { get; set; } = "Cái";
    public string? LocationBin { get; set; }
    public int RequestedQty { get; set; }
    public int ReservedQty { get; set; }
    public int IssuedQty { get; set; }
    public int ReturnedQty { get; set; }
    public decimal UnitCost { get; set; }
    public decimal UnitPrice { get; set; }
    public bool RequiresCoreReturn { get; set; }
    public bool CoreReturned { get; set; }
}

// ===== CHUỖI CUNG ỨNG: ĐIỀU CHUYỂN LIÊN KHO (INTER-WAREHOUSE TRANSFER) =====
public enum StockTransferStatus
{
    Draft = 0,
    InTransit = 1,
    Received = 2,
    Discrepancy = 3,
    Cancelled = 4
}

public sealed class StockTransfer
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string TransferNo { get; set; } = "";
    public string FromWarehouseCode { get; set; } = "KHO-PT01";
    public string ToWarehouseCode { get; set; } = "KHO-PT02";
    public string? CarrierName { get; set; }
    public string? TrackingNo { get; set; }
    public StockTransferStatus Status { get; set; } = StockTransferStatus.Draft;
    public decimal TotalValue { get; set; }
    public string? Note { get; set; }
    public string? DiscrepancyNote { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? DispatchedAt { get; set; }
    public DateTime? ReceivedAt { get; set; }
}

public sealed class StockTransferLine
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long TransferId { get; set; }
    public string Sku { get; set; } = "";
    public string PartName { get; set; } = "";
    public string Unit { get; set; } = "Cái";
    public int SentQty { get; set; }
    public int ReceivedQty { get; set; }
    public int DamagedQty { get; set; }
    public decimal UnitCost { get; set; }
    public decimal LineValue { get; set; }
}

// ===== CHUỖI CUNG ỨNG: KIỂM KÊ CHU KỲ & DUYỆT HAO HỤT (CYCLE COUNT) =====
public enum CycleCountStatus
{
    Scheduled = 0,
    Counting = 1,
    Submitted = 2,
    Approved = 3,
    Rejected = 4
}

public sealed class CycleCountSheet
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string CountNo { get; set; } = "";
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public string AbcScope { get; set; } = "All"; // All | A | B | C
    public bool BlindCount { get; set; } = true;
    public CycleCountStatus Status { get; set; } = CycleCountStatus.Scheduled;
    public int TotalSystemQty { get; set; }
    public int TotalCountedQty { get; set; }
    public int TotalVarianceQty { get; set; }
    public decimal TotalVarianceValue { get; set; }
    public string? Note { get; set; }
    public string? CreatedBy { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? SubmittedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
}

public sealed class CycleCountLine
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long CycleCountId { get; set; }
    public string Sku { get; set; } = "";
    public string PartName { get; set; } = "";
    public string? LocationBin { get; set; }
    public int SystemQty { get; set; }
    public int CountedQty { get; set; }
    public int VarianceQty { get; set; }
    public decimal UnitCost { get; set; }
    public decimal VarianceValue { get; set; }
    public string? Reason { get; set; }
}
