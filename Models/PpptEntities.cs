namespace MiniParts.Models;

/// <summary>Địa chỉ dịch vụ hóa đơn điện tử lấy từ biến môi trường QINVOICE_URL (không fix cứng trong mã nguồn).</summary>
public static class EInvoiceDefaults
{
    public static string ApiEndpoint
    {
        get
        {
            var baseUrl = Environment.GetEnvironmentVariable("QINVOICE_URL")?.Trim().TrimEnd('/');
            return string.IsNullOrEmpty(baseUrl) ? "" : baseUrl + "/api/v1/tt78";
        }
    }
}

// =====================================================================
// P0 & P1 PPPT DMS PARTS ENTITIES (20/20 CONTROLLERS + ACCOUNTING + BO)
// =====================================================================

/// <summary>Bộ đếm số chứng từ tuần tự không trùng theo Org + Loại chứng từ + Kỳ YYYYMM.</summary>
public sealed class DocumentSequence
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string DocType { get; set; } = ""; // PO | PR | GRN | SO | RO | TRF | CC | RMA | CN | SOO | SHP | PINV | RCP | QTE | RPC | RPP | OSD
    public string PeriodYm { get; set; } = ""; // YYYYMM
    public int LastNumber { get; set; }
}

/// <summary>MstUserMapInventory — Phân quyền tầm nhìn & hạn mức duyệt theo từng Kho và Người dùng.</summary>
public sealed class UserWarehouseScope
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string UserEmail { get; set; } = "";
    public string FullName { get; set; } = "";
    public string WarehouseCode { get; set; } = "KHO-PT01"; // "*" = tất cả kho
    public string Role { get; set; } = "Staff"; // Admin | WarehouseManager | PurchasingManager | ChiefAccountant | SalesManager | Staff
    public bool CanView { get; set; } = true;
    public bool CanCreate { get; set; } = true;
    public bool CanApprove { get; set; } = false;
    public decimal MaxOverrideAmount { get; set; } = 0m;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>MstInventoryType — Danh mục Loại kho.</summary>
public sealed class InventoryTypeMaster
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = ""; // HUB | BRANCH | WORKSHOP | QUARANTINE | IN_TRANSIT | CONSIGNMENT
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool AllowOutboundSale { get; set; } = true;
    public bool IsActive { get; set; } = true;
}

/// <summary>MstInventoryLevelType — Danh mục Cấp kho (Cấp 1 Trung tâm, Cấp 2 Vùng, Cấp 3 Đại lý/Xưởng).</summary>
public sealed class InventoryLevelTypeMaster
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = ""; // CAP-1 | CAP-2 | CAP-3
    public string Name { get; set; } = "";
    public int LevelOrder { get; set; } = 1;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>MstChannel — Danh mục Kênh bán hàng PPPT.</summary>
public sealed class SalesChannelMaster
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = ""; // DEALER_B2B | WORKSHOP_3S | WARRANTY_OEM | RETAIL_COUNTER | FLEET
    public string Name { get; set; } = "";
    public decimal DefaultDiscountPct { get; set; }
    public string? PriceListCode { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>MstStockOutOrderType — Master Loại yêu cầu xuất kho.</summary>
public sealed class StockOutOrderTypeMaster
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = ""; // XK-BAN | XK-XUONG | XK-BH | XK-NOIBO | XK-HUY | XK-TRACU
    public string Name { get; set; } = "";
    public string DefaultDebitAccount { get; set; } = "632";
    public bool RequiresApproval { get; set; } = true;
    public bool IsActive { get; set; } = true;
}

/// <summary>MstOrgCKS — Quản lý Chữ ký số đơn vị (Serial, Nhà cung cấp CA, Hiệu lực).</summary>
public sealed class OrgDigitalCert
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string CertCode { get; set; } = "";
    public string SerialNumber { get; set; } = "";
    public string SubjectName { get; set; } = "";
    public string TaxCode { get; set; } = "";
    public string IssuerCa { get; set; } = "VNPT-CA";
    public DateTime ValidFrom { get; set; } = DateTime.Now.AddMonths(-6);
    public DateTime ValidTo { get; set; } = DateTime.Now.AddYears(2);
    public bool IsDefault { get; set; }
    public string Status { get; set; } = "Active"; // Active | Revoked | Expired
}

/// <summary>MstSysConfigOSQInvoice — Cấu hình kết nối HĐĐT OSQInvoice (không hardcode mẫu số/MST).</summary>
public sealed class EInvoiceSysConfig
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string SellerTaxCode { get; set; } = "0108123499";
    public string SellerName { get; set; } = "Công ty Phân phối Phụ tùng Chính hãng VinaCore";
    public string SellerAddress { get; set; } = "KCN Bắc Thăng Long, Đông Anh, Hà Nội";
    public string InvoiceFormNo { get; set; } = "1";
    public string InvoiceSerial { get; set; } = "C26TPT";
    public string ProviderName { get; set; } = "QInvoice / Hilo CQT";
    public string ApiEndpoint { get; set; } = EInvoiceDefaults.ApiEndpoint;
    public bool AutoSignEnabled { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    public string? UpdatedBy { get; set; }
}

// ===== 1. GIÁ SẢN PHẨM: ReqChangePrdPrice & ReqPrdPrice (DUYỆT 2 CẤP) =====

/// <summary>ReqChangePrdPrice — Đề nghị đổi giá bán phụ tùng (Maker ≠ Checker, duyệt xong tự cập nhật bảng giá).</summary>
public sealed class PriceChangeRequest
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string RequestNo { get; set; } = "";
    public string PriceListCode { get; set; } = "BG-DL-TIER1";
    public string ChannelCode { get; set; } = "DEALER_B2B";
    public DateTime EffectiveDate { get; set; } = DateTime.Now;
    public string Reason { get; set; } = "";
    public string Status { get; set; } = "Draft"; // Draft | Submitted | Approved | Rejected
    public string CreatedBy { get; set; } = "system";
    public string? ApprovedBy { get; set; }
    public string? RejectReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ApprovedAt { get; set; }
}

public sealed class PriceChangeRequestLine
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long RequestId { get; set; }
    public string PartSku { get; set; } = "";
    public string PartName { get; set; } = "";
    public decimal OldPrice { get; set; }
    public decimal NewPriceBeforeVat { get; set; }
    public int VatRate { get; set; } = 8;
    public decimal NewPriceAfterVat { get; set; }
    public decimal ChangePct { get; set; }
}

/// <summary>ReqPrdPrice — Đề nghị cung cấp giá (Duyệt 2 cấp: Cấp 1 Kinh doanh/PT -> Cấp 2 Giám đốc/Tài chính).</summary>
public sealed class PriceQuoteRequest
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string RequestNo { get; set; } = "";
    public string DealerCode { get; set; } = "";
    public string ChannelCode { get; set; } = "DEALER_B2B";
    public string Purpose { get; set; } = "";
    public string Status { get; set; } = "Draft"; // Draft | Submitted | Level1Approved | Level2Approved | Published | Rejected
    public string CreatedBy { get; set; } = "system";
    public string? Level1ApprovedBy { get; set; }
    public DateTime? Level1ApprovedAt { get; set; }
    public string? Level2ApprovedBy { get; set; }
    public DateTime? Level2ApprovedAt { get; set; }
    public string? RejectReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class PriceQuoteRequestLine
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long RequestId { get; set; }
    public string PartSku { get; set; } = "";
    public string PartName { get; set; } = "";
    public int Qty { get; set; } = 1;
    public decimal CostPrice { get; set; }
    public decimal ProposedPrice { get; set; }
    public decimal ApprovedPrice { get; set; }
    public decimal MarginPct { get; set; }
}

// ===== 2. KHO & VẬN CHUYỂN: InvStockOutOrder & ShpShippingNote =====

/// <summary>InvStockOutOrder — Phiếu Yêu cầu xuất kho đa dòng có loại phiếu & duyệt Maker≠Checker.</summary>
public sealed class StockOutOrder
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string OrderNo { get; set; } = "";
    public string OrderTypeCode { get; set; } = "XK-BAN";
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public string? RefDocNo { get; set; } // Mã đơn B2B / RO / Chuyển kho
    public string ReceiverName { get; set; } = "";
    public string Status { get; set; } = "Draft"; // Draft | Submitted | Approved | Issued | Cancelled
    public decimal TotalCost { get; set; }
    public string? Note { get; set; }
    public string CreatedBy { get; set; } = "system";
    public string? ApprovedBy { get; set; }
    public string? IssuedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ApprovedAt { get; set; }
    public DateTime? IssuedAt { get; set; }
}

public sealed class StockOutOrderLine
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long StockOutOrderId { get; set; }
    public string PartSku { get; set; } = "";
    public string PartName { get; set; } = "";
    public string BinCode { get; set; } = "A1-01";
    public int RequestedQty { get; set; }
    public int IssuedQty { get; set; }
    public decimal UnitCost { get; set; }
    public decimal LineTotal { get; set; }
}

/// <summary>ShpShippingNote — Phiếu vận chuyển gắn Đơn B2B / Yêu cầu xuất kho / Chuyển kho + POD.</summary>
public sealed class ShippingNote
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string NoteNo { get; set; } = "";
    public string RefType { get; set; } = "B2B_ORDER"; // B2B_ORDER | STOCK_OUT | TRANSFER
    public string RefDocNo { get; set; } = "";
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public string ShipMethodCode { get; set; } = "GHN";
    public string CarrierName { get; set; } = "";
    public string? TrackingNo { get; set; }
    public string? DriverName { get; set; }
    public string? VehiclePlate { get; set; }
    public string DestinationAddress { get; set; } = "";
    public decimal FreightFee { get; set; }
    public decimal CodAmount { get; set; }
    public int PackageCount { get; set; } = 1;
    public decimal TotalWeightKg { get; set; }
    public string Status { get; set; } = "Created"; // Created | Dispatched | InTransit | Delivered | Failed
    public string? PodSignedBy { get; set; }
    public DateTime? DispatchedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class ShippingNoteLine
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long ShippingNoteId { get; set; }
    public string PartSku { get; set; } = "";
    public string PartName { get; set; } = "";
    public int Qty { get; set; }
    public decimal WeightKg { get; set; }
}

// ===== 3. CHỨNG TỪ HÓA ĐƠN MUA HÀNG: PurInvoiceDocument =====

/// <summary>PurInvoiceDocument — Chứng từ Hóa đơn mua hàng đa dòng đối khớp 3 bên PO ↔ GRN ↔ Invoice + ghi AP 331.</summary>
public sealed class PurchaseInvoiceDocument
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string DocNo { get; set; } = "";
    public string SupplierInvoiceNo { get; set; } = "";
    public string SupplierInvoiceSerial { get; set; } = "1C26TAA";
    public DateTime InvoiceDate { get; set; } = DateTime.Now;
    public DateTime DueDate { get; set; } = DateTime.Now.AddDays(30);
    public string SupplierCode { get; set; } = "";
    public string SupplierName { get; set; } = "";
    public string PoNo { get; set; } = "";
    public string GrnNo { get; set; } = "";
    public decimal Subtotal { get; set; }
    public decimal VatAmount { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal VarianceAmount { get; set; }
    public string MatchStatus { get; set; } = "Pending"; // Pending | Matched | DiscrepancyBlocked | PostedAP
    public string Status { get; set; } = "Draft"; // Draft | Verified | Posted | Paid | Cancelled
    public string CreatedBy { get; set; } = "system";
    public string? VerifiedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? PostedAt { get; set; }
}

public sealed class PurchaseInvoiceDocumentLine
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long PurchaseInvoiceId { get; set; }
    public string PartSku { get; set; } = "";
    public string PartName { get; set; } = "";
    public int PoQty { get; set; }
    public int GrnAcceptedQty { get; set; }
    public int InvoiceQty { get; set; }
    public decimal PoUnitCost { get; set; }
    public decimal InvoiceUnitCost { get; set; }
    public int VatRate { get; set; } = 8;
    public decimal LineSubtotal { get; set; }
    public decimal LineVat { get; set; }
    public decimal LineTotal { get; set; }
    public bool IsMatched { get; set; }
}

// ===== 4. BÁO GIÁ, BACKORDER, CÔNG NỢ AR THẬT, KẾ TOÁN KHO, OS&D & JOB ĐỒNG BỘ GIÁ =====

public sealed class PartsQuotation
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string QuoteNo { get; set; } = "";
    public string DealerCode { get; set; } = "";
    public string OrderType { get; set; } = "Stock"; // Stock | VOR | Warranty | Campaign
    public string PriceListCode { get; set; } = "BG-DL-TIER1";
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public DateTime ValidUntil { get; set; } = DateTime.Now.AddDays(15);
    public string Status { get; set; } = "Draft"; // Draft | Sent | Accepted | ConvertedToOrder | Expired
    public string? ConvertedOrderNo { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public sealed class PartsQuotationLine
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public long QuotationId { get; set; }
    public string Sku { get; set; } = "";
    public string OriginalSku { get; set; } = "";
    public string PartName { get; set; } = "";
    public int Qty { get; set; }
    public decimal ListPrice { get; set; }
    public decimal DiscountPct { get; set; }
    public decimal NetPrice { get; set; }
    public decimal LineTotal { get; set; }
}

/// <summary>Hàng đợi Backorder theo dòng đơn hàng & Đại lý — ưu tiên VOR > Warranty > Campaign > Stock khi GRN về.</summary>
public sealed class BackorderAllocation
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string OrderNo { get; set; } = "";
    public string DealerCode { get; set; } = "";
    public string OrderType { get; set; } = "Stock"; // VOR=1 | Warranty=2 | Campaign=3 | Stock=4
    public int PriorityRank { get; set; } = 4;
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public string PartSku { get; set; } = "";
    public string PartName { get; set; } = "";
    public int RequestedQty { get; set; }
    public int AllocatedQty { get; set; }
    public int RemainingQty { get; set; }
    public string Status { get; set; } = "Open"; // Open | PartiallyAllocated | Fulfilled | Cancelled
    public string? AllocatedByGrnNo { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? FulfilledAt { get; set; }
}

/// <summary>Hóa đơn bán hàng AR thật — căn cứ kiểm tra nợ quá hạn (MaxOverdueDays) & tuổi nợ AR Aging.</summary>
public sealed class SalesInvoice
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string InvoiceNo { get; set; } = "";
    public string OrderNo { get; set; } = "";
    public string DealerCode { get; set; } = "";
    public decimal Subtotal { get; set; }
    public decimal VatAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal CreditApplied { get; set; }
    public DateTime IssuedAt { get; set; } = DateTime.Now;
    public DateTime DueDate { get; set; } = DateTime.Now.AddDays(30);
    public string Status { get; set; } = "Unpaid"; // Unpaid | Partial | Paid | Overdue
    public string? TaxAuthorityCode { get; set; }
    public string? CertSerial { get; set; }
}

public sealed class DealerPaymentReceipt
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string ReceiptNo { get; set; } = "";
    public string DealerCode { get; set; } = "";
    public string? InvoiceNo { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = "BankTransfer"; // BankTransfer | Cash | VietQR
    public string? BankRef { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime PaidAt { get; set; } = DateTime.Now;
}

public sealed class CreditNote
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string CreditNoteNo { get; set; } = "";
    public string RmaNo { get; set; } = "";
    public string OrderNo { get; set; } = "";
    public string DealerCode { get; set; } = "";
    public decimal Amount { get; set; }
    public string Reason { get; set; } = "";
    public string IssuedBy { get; set; } = "system";
    public DateTime IssuedAt { get; set; } = DateTime.Now;
}

/// <summary>Kỳ kế toán kho (Khóa kỳ / Mở kỳ chống sửa ngược chứng từ kỳ đã chốt).</summary>
public sealed class InventoryPeriod
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string PeriodYm { get; set; } = ""; // YYYY-MM
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsClosed { get; set; }
    public string? ClosedBy { get; set; }
    public DateTime? ClosedAt { get; set; }
}

public sealed class PeriodClosingSnapshot
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string PeriodYm { get; set; } = "";
    public string WarehouseCode { get; set; } = "KHO-PT01";
    public string PartSku { get; set; } = "";
    public int ClosingQty { get; set; }
    public decimal ClosingUnitCost { get; set; }
    public decimal ClosingValue { get; set; }
}

/// <summary>Bút toán Kế toán Kho tự động (Nợ 156/632/131/1381/5212 – Có 331/511/3331/3381/156).</summary>
public sealed class InventoryJournalEntry
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string JournalNo { get; set; } = "";
    public string PeriodYm { get; set; } = "";
    public string RefType { get; set; } = ""; // GRN | B2B_SALE | RO_ISSUE | TRANSFER_OSD | CYCLE_COUNT | RMA_CREDIT | STOCK_OUT | AP_INVOICE | AR_RECEIPT
    public string RefNo { get; set; } = "";
    public string DebitAccount { get; set; } = "156";
    public string CreditAccount { get; set; } = "331";
    public decimal Amount { get; set; }
    public string Description { get; set; } = "";
    public string PostedBy { get; set; } = "system";
    public DateTime PostedAt { get; set; } = DateTime.Now;
}

/// <summary>Phiếu Khiếu nại Thừa/Thiếu/Hư hỏng (OS&D Claim) cho Chuyển kho & GRN IQC.</summary>
public sealed class OsdClaim
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string ClaimNo { get; set; } = "";
    public string SourceType { get; set; } = "TRANSFER"; // TRANSFER | GRN_IQC
    public string RefDocNo { get; set; } = "";
    public string PartSku { get; set; } = "";
    public string PartName { get; set; } = "";
    public string ClaimType { get; set; } = "Shortage"; // Shortage | Damaged | Overage
    public int ClaimQty { get; set; }
    public decimal ClaimValue { get; set; }
    public string Status { get; set; } = "Open"; // Open | Submitted | Resolved | Compensated
    public string? Note { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>DMSJob_SyncForInvPrdPrice — Nhật ký chạy Job 4 khối đồng bộ giá sang DMS40 + gửi mail.</summary>
public sealed class PriceSyncJobRun
{
    public long Id { get; set; }
    public Guid OrgId { get; set; }
    public string Tid { get; set; } = ""; // yyyyMMdd.HHmmss UTC
    public string TriggeredBy { get; set; } = "Scheduler-23h";
    public string OverallStatus { get; set; } = "Success"; // Success | PartialFailed | Failed
    public string Block1InactiveStatus { get; set; } = "OK";
    public int Block1Count { get; set; }
    public string Block2ActiveStatus { get; set; } = "OK";
    public int Block2Count { get; set; }
    public string Block3SendDmsStatus { get; set; } = "OK";
    public int Block3Count { get; set; }
    public string Block4SendMailStatus { get; set; } = "OK";
    public int TotalAttempts { get; set; } = 4;
    public bool EmailNotified { get; set; } = true;
    public string? LogDetail { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime FinishedAt { get; set; } = DateTime.UtcNow;
}
