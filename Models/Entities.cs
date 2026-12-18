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
    public string InventoryLevelCode { get; set; } = "CAP-1"; // CAP-1 | CAP-2 | CAP-3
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
    public string XyzClass { get; set; } = "X"; // X | Y | Z
    public decimal AduQty { get; set; } = 1.5m;
    public int SafetyStock { get; set; } = 6;
    public bool RequiresCoreReturn { get; set; }
    public bool IsHazmat { get; set; }
    public DateTime? LastMovedAt { get; set; }
    public string? ImageUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

/// <summary>Ảnh lưu bền vững trong DB (base64) — phục vụ qua GET /api/v1/media/{id}.</summary>
public sealed class MediaAsset
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string OwnerType { get; set; } = "";
    public string OwnerId { get; set; } = "";
    public string ContentType { get; set; } = "image/png";
    public string Base64Data { get; set; } = "";
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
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
    public string OrderType { get; set; } = "Stock"; // Stock | VOR | Warranty | Campaign
    public string? PriceListCode { get; set; }
    public PartsOrderStatus Status { get; set; } = PartsOrderStatus.Draft;
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal Total { get; set; }
    public bool CreditOverrideApproved { get; set; }
    public string? CreditOverrideBy { get; set; }
    public DateTime? CreditOverrideAt { get; set; }
    public string? CreditOverrideReason { get; set; }
    public string? InvoiceNo { get; set; }
    public string? CreatedBy { get; set; }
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
    public string? OriginalSku { get; set; }
    public string Name { get; set; } = "";
    public int Qty { get; set; }
    public int AllocatedQty { get; set; }
    public int DeliveredQty { get; set; }
    public int BackorderQty { get; set; }
    public decimal ListPrice { get; set; }
    public decimal DiscountPct { get; set; }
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
    public string OrderType { get; set; } = "Stock"; // Stock | VOR | Warranty | Campaign
    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Draft;
    public bool IsAutoReorder { get; set; }
    public decimal Subtotal { get; set; }
    public decimal VatTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public string? Note { get; set; }
    public DateTime? ExpectedDate { get; set; }
    public string? CreatedBy { get; set; }
    public string? ApprovedBy { get; set; }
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
    public string PayerType { get; set; } = "Customer"; // Customer | Warranty | Insurance | Internal
    public string? WarrantyClaimNo { get; set; }
    public bool IsSettled { get; set; }
    public DateTime? SettledAt { get; set; }
    public string? CreatedBy { get; set; }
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
    public string? OsdClaimNo { get; set; }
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

// ===== WAVE 2-3 ENTERPRISE ENTITIES =====
public sealed class PartLot
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string PartSku { get; set; } = "";
    public string LotNo { get; set; } = "";
    public DateTime ManufacturedDate { get; set; } = DateTime.Now.AddMonths(-2);
    public DateTime? ExpiryDate { get; set; }
    public DateTime? LastChargeDate { get; set; }
    public string? SupplierCode { get; set; }
    public string? GrnNo { get; set; }
    public string Status { get; set; } = "Active"; // Active | RechargeDue | Expired | Quarantine
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class PartBinBalance
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string PartSku { get; set; } = "";
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public string BinCode { get; set; } = "A1-01";
    public string LotNo { get; set; } = "DEFAULT";
    public string StockCondition { get; set; } = "Good"; // Good | Quarantine | Damaged | Core
    public int QtyOnHand { get; set; }
    public int QtyReserved { get; set; }
    public DateTime? LastCountedAt { get; set; }
}

public sealed class BinTransfer
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string TransferNo { get; set; } = "";
    public string PartSku { get; set; } = "";
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public string FromBinCode { get; set; } = "";
    public string ToBinCode { get; set; } = "";
    public string LotNo { get; set; } = "DEFAULT";
    public string StockCondition { get; set; } = "Good";
    public int Qty { get; set; }
    public string? Reason { get; set; }
    public string? ExecutedBy { get; set; }
    public DateTime ExecutedAt { get; set; } = DateTime.Now;
}

public sealed class VehicleModel
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Brand { get; set; } = "";
    public string ModelName { get; set; } = "";
    public int YearFrom { get; set; } = 2020;
    public int YearTo { get; set; } = 2026;
    public string EngineCode { get; set; } = "";
    public string FuelType { get; set; } = "ICE"; // ICE | HEV | PHEV | BEV
    public string VinPrefix { get; set; } = "";
}

public sealed class PartFitment
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string PartSku { get; set; } = "";
    public long VehicleModelId { get; set; }
    public string ModelLabel { get; set; } = "";
    public string PositionNote { get; set; } = "";
    public int QtyPerVehicle { get; set; } = 1;
}

public sealed class PartSupersession
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string OldSku { get; set; } = "";
    public string NewSku { get; set; } = "";
    public string Direction { get; set; } = "OneWay"; // OneWay | TwoWay
    public DateTime EffectiveDate { get; set; } = DateTime.Now;
    public string Reason { get; set; } = "";
}

public sealed class PriceList
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Channel { get; set; } = "Dealer_B2B"; // Workshop_Retail | Dealer_B2B | Warranty | Internal
    public decimal DiscountDefaultPct { get; set; }
    public DateTime ValidFrom { get; set; } = DateTime.Now.AddMonths(-1);
    public DateTime? ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class PriceListItem
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string PriceListCode { get; set; } = "";
    public string PartSku { get; set; } = "";
    public int MinQty { get; set; } = 1;
    public decimal UnitPrice { get; set; }
    public decimal DiscountPct { get; set; }
    public decimal NetPrice { get; set; }
}

public sealed class UnitMaster
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? BaseUnitCode { get; set; }
    public int ConversionFactor { get; set; } = 1;
    public string? Description { get; set; }
}

public sealed class AdjustmentReason
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string AccountCode { get; set; } = "632"; // 632 | 1381 | 3381 | 642
    public bool RequiresApproval { get; set; } = true;
    public decimal MaxAutoValue { get; set; } = 2_000_000m;
}

public sealed class CarrierMaster
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? TrackingUrlTemplate { get; set; }
    public string? ContactPhone { get; set; }
    public bool CodSupported { get; set; } = true;
    public int AvgTransitDays { get; set; } = 2;
}

public sealed class PurchaseRequisition
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string PrNo { get; set; } = "";
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public string SupplierCode { get; set; } = "";
    public string Status { get; set; } = "Draft"; // Draft | Approved | ConvertedToPo | Rejected
    public decimal TotalEstimatedCost { get; set; }
    public string RequestedBy { get; set; } = "Auto ROP Engine";
    public string? ApprovedBy { get; set; }
    public string? ConvertedPoNo { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ApprovedAt { get; set; }
}

public sealed class PurchaseRequisitionLine
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long PurchaseRequisitionId { get; set; }
    public string Sku { get; set; } = "";
    public string PartName { get; set; } = "";
    public int AvailableQty { get; set; }
    public int RopQty { get; set; }
    public int SuggestedQty { get; set; }
    public decimal UnitCost { get; set; }
    public decimal LineTotal { get; set; }
}

public sealed class GoodsReceipt
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string GrnNo { get; set; } = "";
    public string PoNo { get; set; } = "";
    public string SupplierCode { get; set; } = "";
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public string Status { get; set; } = "Receiving"; // Receiving | IQC_Inspecting | PutawayPending | Posted | Matched3Way
    public string? InvoiceNo { get; set; }
    public decimal InvoiceAmount { get; set; }
    public decimal PoAmount { get; set; }
    public decimal AcceptedAmount { get; set; }
    public decimal VariancePct { get; set; }
    public string MatchStatus { get; set; } = "Pending"; // Pending | Matched | DiscrepancyBlocked
    public string? InspectedBy { get; set; }
    public string? CreatedBy { get; set; }
    public int RowVersion { get; set; } = 1;
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? PostedAt { get; set; }
}

public sealed class GoodsReceiptLine
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long GoodsReceiptId { get; set; }
    public string Sku { get; set; } = "";
    public string PartName { get; set; } = "";
    public int OrderedQty { get; set; }
    public int ReceivedQty { get; set; }
    public int AcceptedQty { get; set; }
    public int RejectedQty { get; set; }
    public string TargetBinCode { get; set; } = "A1-01";
    public string LotNo { get; set; } = "";
    public decimal UnitCost { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public string? IqcNote { get; set; }
}

public sealed class CoreReturn
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string CoreNo { get; set; } = "";
    public string ReqNo { get; set; } = "";
    public string RoNo { get; set; } = "";
    public string Sku { get; set; } = "";
    public string PartName { get; set; } = "";
    public string TechnicianName { get; set; } = "";
    public string CoreBinCode { get; set; } = "X1-01";
    public int Qty { get; set; } = 1;
    public string Status { get; set; } = "PendingFromTech"; // PendingFromTech | ReceivedAtCoreBin | InspectedForWarranty | ReturnedToOem | Scrapped
    public decimal CoreValue { get; set; }
    public string? WarrantyClaimNo { get; set; }
    public string? InspectionNote { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ReceivedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
}

public sealed class SalesReturn
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string RmaNo { get; set; } = "";
    public string OrderNo { get; set; } = "";
    public string DealerCode { get; set; } = "";
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public string Status { get; set; } = "Requested"; // Requested | IQC_Checking | Restocked | CreditIssued
    public decimal TotalRefund { get; set; }
    public decimal RestockedAmount { get; set; }
    public string? CreditNoteNo { get; set; }
    public string Reason { get; set; } = "";
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ProcessedAt { get; set; }
}

public sealed class SalesReturnLine
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long SalesReturnId { get; set; }
    public string Sku { get; set; } = "";
    public string PartName { get; set; } = "";
    public int Qty { get; set; }
    public decimal UnitPrice { get; set; }
    public string Condition { get; set; } = "Good"; // Good | Quarantine
    public decimal LineRefund { get; set; }
}

/// <summary>Nhật ký kiểm toán cấp trường (Before / After Field-Level Audit Diff).</summary>
public sealed class EntityAuditLog
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string EntityType { get; set; } = ""; // Part | ReorderRule | CycleCount | PurchaseOrder
    public string EntityId { get; set; } = "";
    public string? EntityLabel { get; set; }
    public string Action { get; set; } = "Update"; // Create | Update | AdjustStock | UpdateReorderRule | PostVariance | GeneratePO | Approve | Reject | Delete
    public string ActionLabel { get; set; } = "Cập nhật";
    public string Actor { get; set; } = "system";
    public string ActorRole { get; set; } = "Admin";
    public string BeforeJson { get; set; } = "{}";
    public string AfterJson { get; set; } = "{}";
    public string FieldChangesJson { get; set; } = "[]";
    public int ChangedFieldCount { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
