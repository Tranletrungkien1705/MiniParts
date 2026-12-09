namespace MiniParts.Models;

// =====================================================================
// P2 ENTERPRISE ENTITIES (ASN/LANDED COST, WAVE PICK, KIT-BOM,
// QUALITY CLAIM, RECALL CAMPAIGN, ISSUED TT78 E-INVOICE)
// =====================================================================

/// <summary>Thông báo giao hàng trước (ASN) & Lô nhập khẩu kèm phân bổ Landed Cost.</summary>
public sealed class ImportShipment
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public string ShipmentCode { get; set; } = "";
    public long SupplierId { get; set; }
    public long? PurchaseOrderId { get; set; }
    public string ContainerNo { get; set; } = "";
    public string BillOfLadingNo { get; set; } = "";
    public string VesselOrFlight { get; set; } = "";
    public DateTime EtaDate { get; set; } = DateTime.UtcNow.AddDays(14);
    public DateTime? ReceivedDate { get; set; }
    public string Status { get; set; } = "Planned"; // Planned | InTransit | Arrived | CustomsCleared | Received
    public string PackingListJson { get; set; } = "[]";
    public decimal TotalFobValue { get; set; }
    public decimal FreightCost { get; set; }
    public decimal InsuranceCost { get; set; }
    public decimal ImportDutyCost { get; set; }
    public decimal PortHandlingCost { get; set; }
    public decimal TotalLandedCost { get; set; }
    public bool LandedCostAllocated { get; set; }
    public string? Notes { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Chi tiết dòng hàng trong lô nhập khẩu / ASN.</summary>
public sealed class ImportShipmentLine
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public long ShipmentId { get; set; }
    public long PartId { get; set; }
    public string PartCode { get; set; } = "";
    public string PartName { get; set; } = "";
    public int ExpectedQty { get; set; }
    public int ReceivedQty { get; set; }
    public decimal UnitFobPrice { get; set; }
    public decimal AllocatedLandedUnitCost { get; set; }
    public string BoxOrPalletNo { get; set; } = "";
}

/// <summary>Phiếu lấy hàng gộp theo đợt (Wave Picking) + xác nhận giao hàng POD.</summary>
public sealed class WavePickBatch
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public string WaveCode { get; set; } = "";
    public long WarehouseId { get; set; }
    public string AssignedPicker { get; set; } = "";
    public string Status { get; set; } = "Open"; // Open | Picking | Packed | Dispatched
    public int TotalLines { get; set; }
    public int PickedLines { get; set; }
    public string? PodSignedBy { get; set; }
    public DateTime? PodSignedAt { get; set; }
    public string? PodNotes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Dòng chi tiết lấy hàng theo đợt (ưu tiên FEFO & quét mã vạch).</summary>
public sealed class WavePickLine
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public long WaveId { get; set; }
    public string SourceDocType { get; set; } = "B2B"; // B2B | RO | StockOut
    public string SourceDocCode { get; set; } = "";
    public long PartId { get; set; }
    public string PartCode { get; set; } = "";
    public string SuggestedBinCode { get; set; } = "";
    public string LotNumber { get; set; } = "DEFAULT";
    public DateTime? ExpiryDate { get; set; }
    public int RequiredQty { get; set; }
    public int PickedQty { get; set; }
    public string? ScannedBarcode { get; set; }
    public bool IsPicked { get; set; }
}

/// <summary>Định mức bộ phụ tùng bảo dưỡng định kỳ (Kit / BOM).</summary>
public sealed class PartKitBom
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public long KitPartId { get; set; }
    public string KitPartCode { get; set; } = "";
    public string KitName { get; set; } = "";
    public long ComponentPartId { get; set; }
    public string ComponentPartCode { get; set; } = "";
    public int ComponentQty { get; set; } = 1;
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Khiếu nại chất lượng phụ tùng (Quality Claim).</summary>
public sealed class PartQualityClaim
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public string ClaimCode { get; set; } = "";
    public long PartId { get; set; }
    public string PartCode { get; set; } = "";
    public string LotNumber { get; set; } = "";
    public long? DealerId { get; set; }
    public string? RepairOrderCode { get; set; }
    public string DefectCategory { get; set; } = "Lỗi sản xuất"; // Lỗi sản xuất | Hư hỏng vận chuyển | Sai thông số | Lỗi bao bì
    public int QtyAffected { get; set; }
    public decimal ClaimAmount { get; set; }
    public string Status { get; set; } = "Submitted"; // Submitted | Inspecting | Approved | Rejected | Settled
    public string? EvidenceNotes { get; set; }
    public string? ResolutionNotes { get; set; }
    public string CreatedBy { get; set; } = "system";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Chiến dịch thu hồi phụ tùng lỗi theo lô (Recall Campaign).</summary>
public sealed class PartRecallCampaign
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public string RecallCode { get; set; } = "";
    public string Title { get; set; } = "";
    public long PartId { get; set; }
    public string PartCode { get; set; } = "";
    public string AffectedLotPattern { get; set; } = "";
    public string Severity { get; set; } = "Cao"; // Cao | Trung bình | Thấp
    public DateTime IssuedDate { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "Active"; // Active | Closed
    public long? QuarantineWarehouseId { get; set; }
    public int AffectedQty { get; set; }
    public int QuarantinedQty { get; set; }
    public string? Notes { get; set; }
}

/// <summary>Hóa đơn điện tử TT78 đã phát hành (lưu DB thật kèm XML & chữ ký SHA-256).</summary>
public sealed class IssuedEInvoice
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public string InvoiceNo { get; set; } = "";
    public string InvoiceSeries { get; set; } = "C26TPT";
    public string FormNo { get; set; } = "1";
    public long? SalesInvoiceId { get; set; }
    public long? B2BOrderId { get; set; }
    public string BuyerName { get; set; } = "";
    public string BuyerTaxCode { get; set; } = "";
    public string BuyerAddress { get; set; } = "";
    public long? OrgCertId { get; set; }
    public long? EInvoiceConfigId { get; set; }
    public decimal Subtotal { get; set; }
    public decimal VatAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string TaxAuthorityCode { get; set; } = "";
    public string Status { get; set; } = "Draft"; // Draft | Signed | SentToCqt | Accepted | Cancelled
    public string XmlPayload { get; set; } = "";
    public string SignedHashSha256 { get; set; } = "";
    public string IssuedBy { get; set; } = "system";
    public DateTime IssuedAt { get; set; } = DateTime.UtcNow;
}
