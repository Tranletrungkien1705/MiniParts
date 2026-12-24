using Microsoft.EntityFrameworkCore;
using MiniParts.Models;

namespace MiniParts.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> opt) : DbContext(opt)
{
    public DbSet<Org> Orgs => Set<Org>();
    public DbSet<PartCategory> PartCategories => Set<PartCategory>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<WarehouseBin> WarehouseBins => Set<WarehouseBin>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Dealer> Dealers => Set<Dealer>();
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<PartsOrder> Orders => Set<PartsOrder>();
    public DbSet<PartsOrderLine> OrderLines => Set<PartsOrderLine>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<WorkshopRequisition> WorkshopRequisitions => Set<WorkshopRequisition>();
    public DbSet<WorkshopReqLine> WorkshopReqLines => Set<WorkshopReqLine>();
    public DbSet<StockTransfer> StockTransfers => Set<StockTransfer>();
    public DbSet<StockTransferLine> StockTransferLines => Set<StockTransferLine>();
    public DbSet<CycleCountSheet> CycleCountSheets => Set<CycleCountSheet>();
    public DbSet<CycleCountLine> CycleCountLines => Set<CycleCountLine>();

    // Wave 2-3 Enterprise Modules
    public DbSet<PartLot> PartLots => Set<PartLot>();
    public DbSet<PartBinBalance> PartBinBalances => Set<PartBinBalance>();
    public DbSet<BinTransfer> BinTransfers => Set<BinTransfer>();
    public DbSet<VehicleModel> VehicleModels => Set<VehicleModel>();
    public DbSet<PartFitment> PartFitments => Set<PartFitment>();
    public DbSet<PartSupersession> PartSupersessions => Set<PartSupersession>();
    public DbSet<PriceList> PriceLists => Set<PriceList>();
    public DbSet<PriceListItem> PriceListItems => Set<PriceListItem>();
    public DbSet<UnitMaster> UnitMasters => Set<UnitMaster>();
    public DbSet<AdjustmentReason> AdjustmentReasons => Set<AdjustmentReason>();
    public DbSet<CarrierMaster> CarrierMasters => Set<CarrierMaster>();
    public DbSet<PurchaseRequisition> PurchaseRequisitions => Set<PurchaseRequisition>();
    public DbSet<PurchaseRequisitionLine> PurchaseRequisitionLines => Set<PurchaseRequisitionLine>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();
    public DbSet<CoreReturn> CoreReturns => Set<CoreReturn>();
    public DbSet<SalesReturn> SalesReturns => Set<SalesReturn>();
    public DbSet<SalesReturnLine> SalesReturnLines => Set<SalesReturnLine>();
    public DbSet<EntityAuditLog> EntityAuditLogs => Set<EntityAuditLog>();

    // P0 & P1 PPPT DMS Parts Enterprise Modules
    public DbSet<DocumentSequence> DocumentSequences => Set<DocumentSequence>();
    public DbSet<UserWarehouseScope> UserWarehouseScopes => Set<UserWarehouseScope>();
    public DbSet<InventoryTypeMaster> InventoryTypeMasters => Set<InventoryTypeMaster>();
    public DbSet<InventoryLevelTypeMaster> InventoryLevelTypeMasters => Set<InventoryLevelTypeMaster>();
    public DbSet<SalesChannelMaster> SalesChannelMasters => Set<SalesChannelMaster>();
    public DbSet<StockOutOrderTypeMaster> StockOutOrderTypeMasters => Set<StockOutOrderTypeMaster>();
    public DbSet<OrgDigitalCert> OrgDigitalCerts => Set<OrgDigitalCert>();
    public DbSet<EInvoiceSysConfig> EInvoiceSysConfigs => Set<EInvoiceSysConfig>();
    public DbSet<PriceChangeRequest> PriceChangeRequests => Set<PriceChangeRequest>();
    public DbSet<PriceChangeRequestLine> PriceChangeRequestLines => Set<PriceChangeRequestLine>();
    public DbSet<PriceQuoteRequest> PriceQuoteRequests => Set<PriceQuoteRequest>();
    public DbSet<PriceQuoteRequestLine> PriceQuoteRequestLines => Set<PriceQuoteRequestLine>();
    public DbSet<StockOutOrder> StockOutOrders => Set<StockOutOrder>();
    public DbSet<StockOutOrderLine> StockOutOrderLines => Set<StockOutOrderLine>();
    public DbSet<ShippingNote> ShippingNotes => Set<ShippingNote>();
    public DbSet<ShippingNoteLine> ShippingNoteLines => Set<ShippingNoteLine>();
    public DbSet<PurchaseInvoiceDocument> PurchaseInvoiceDocuments => Set<PurchaseInvoiceDocument>();
    public DbSet<PurchaseInvoiceDocumentLine> PurchaseInvoiceDocumentLines => Set<PurchaseInvoiceDocumentLine>();
    public DbSet<PartsQuotation> PartsQuotations => Set<PartsQuotation>();
    public DbSet<PartsQuotationLine> PartsQuotationLines => Set<PartsQuotationLine>();
    public DbSet<BackorderAllocation> BackorderAllocations => Set<BackorderAllocation>();
    public DbSet<SalesInvoice> SalesInvoices => Set<SalesInvoice>();
    public DbSet<DealerPaymentReceipt> DealerPaymentReceipts => Set<DealerPaymentReceipt>();
    public DbSet<CreditNote> CreditNotes => Set<CreditNote>();
    public DbSet<InventoryPeriod> InventoryPeriods => Set<InventoryPeriod>();
    public DbSet<PeriodClosingSnapshot> PeriodClosingSnapshots => Set<PeriodClosingSnapshot>();
    public DbSet<InventoryJournalEntry> InventoryJournalEntries => Set<InventoryJournalEntry>();
    public DbSet<OsdClaim> OsdClaims => Set<OsdClaim>();
    public DbSet<PriceSyncJobRun> PriceSyncJobRuns => Set<PriceSyncJobRun>();

    // P2 Enterprise Modules
    public DbSet<ImportShipment> ImportShipments => Set<ImportShipment>();
    public DbSet<ImportShipmentLine> ImportShipmentLines => Set<ImportShipmentLine>();
    public DbSet<WavePickBatch> WavePickBatches => Set<WavePickBatch>();
    public DbSet<WavePickLine> WavePickLines => Set<WavePickLine>();
    public DbSet<PartKitBom> PartKitBoms => Set<PartKitBom>();
    public DbSet<PartQualityClaim> PartQualityClaims => Set<PartQualityClaim>();
    public DbSet<PartRecallCampaign> PartRecallCampaigns => Set<PartRecallCampaign>();
    public DbSet<IssuedEInvoice> IssuedEInvoices => Set<IssuedEInvoice>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Org>().HasIndex(x => x.ApiKey).IsUnique();
        b.Entity<PartCategory>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<Warehouse>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<WarehouseBin>().HasIndex(x => new { x.OrgId, x.WarehouseCode, x.BinCode }).IsUnique();
        b.Entity<Supplier>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<Dealer>().HasIndex(x => new { x.OrgId, x.DealerCode }).IsUnique();
        b.Entity<Part>().HasIndex(x => new { x.OrgId, x.Sku }).IsUnique();
        b.Entity<MediaAsset>().HasIndex(x => new { x.OwnerType, x.OwnerId });
        b.Entity<StockMovement>().HasIndex(x => new { x.OrgId, x.Sku });
        b.Entity<PartsOrder>().HasIndex(x => new { x.OrgId, x.OrderNo }).IsUnique();
        b.Entity<PartsOrder>().Property(x => x.Status).HasConversion<int>();
        b.Entity<PurchaseOrder>().HasIndex(x => new { x.OrgId, x.PoNo }).IsUnique();
        b.Entity<PurchaseOrder>().Property(x => x.Status).HasConversion<int>();
        b.Entity<WorkshopRequisition>().HasIndex(x => new { x.OrgId, x.ReqNo }).IsUnique();
        b.Entity<WorkshopRequisition>().Property(x => x.Status).HasConversion<int>();
        b.Entity<StockTransfer>().HasIndex(x => new { x.OrgId, x.TransferNo }).IsUnique();
        b.Entity<StockTransfer>().Property(x => x.Status).HasConversion<int>();
        b.Entity<CycleCountSheet>().HasIndex(x => new { x.OrgId, x.CountNo }).IsUnique();
        b.Entity<CycleCountSheet>().Property(x => x.Status).HasConversion<int>();

        b.Entity<PartLot>().HasIndex(x => new { x.OrgId, x.PartSku, x.LotNo }).IsUnique();
        b.Entity<PartBinBalance>().HasIndex(x => new { x.OrgId, x.PartSku, x.WarehouseCode, x.BinCode, x.LotNo, x.StockCondition }).IsUnique();
        b.Entity<PriceList>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<UnitMaster>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<AdjustmentReason>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<CarrierMaster>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<PurchaseRequisition>().HasIndex(x => new { x.OrgId, x.PrNo }).IsUnique();
        b.Entity<GoodsReceipt>().HasIndex(x => new { x.OrgId, x.GrnNo }).IsUnique();
        b.Entity<CoreReturn>().HasIndex(x => new { x.OrgId, x.CoreNo }).IsUnique();
        b.Entity<SalesReturn>().HasIndex(x => new { x.OrgId, x.RmaNo }).IsUnique();
        b.Entity<EntityAuditLog>().HasIndex(x => new { x.OrgId, x.EntityType, x.EntityId });
        b.Entity<EntityAuditLog>().HasIndex(x => new { x.OrgId, x.CreatedAtUtc });

        b.Entity<DocumentSequence>().HasIndex(x => new { x.OrgId, x.DocType, x.PeriodYm }).IsUnique();
        b.Entity<UserWarehouseScope>().HasIndex(x => new { x.OrgId, x.UserEmail, x.WarehouseCode }).IsUnique();
        b.Entity<InventoryTypeMaster>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<InventoryLevelTypeMaster>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<SalesChannelMaster>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<StockOutOrderTypeMaster>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<OrgDigitalCert>().HasIndex(x => new { x.OrgId, x.CertCode }).IsUnique();
        b.Entity<EInvoiceSysConfig>().HasIndex(x => x.OrgId).IsUnique();
        b.Entity<PriceChangeRequest>().HasIndex(x => new { x.OrgId, x.RequestNo }).IsUnique();
        b.Entity<PriceQuoteRequest>().HasIndex(x => new { x.OrgId, x.RequestNo }).IsUnique();
        b.Entity<StockOutOrder>().HasIndex(x => new { x.OrgId, x.OrderNo }).IsUnique();
        b.Entity<ShippingNote>().HasIndex(x => new { x.OrgId, x.NoteNo }).IsUnique();
        b.Entity<PurchaseInvoiceDocument>().HasIndex(x => new { x.OrgId, x.DocNo }).IsUnique();
        b.Entity<PartsQuotation>().HasIndex(x => new { x.OrgId, x.QuoteNo }).IsUnique();
        b.Entity<SalesInvoice>().HasIndex(x => new { x.OrgId, x.InvoiceNo }).IsUnique();
        b.Entity<DealerPaymentReceipt>().HasIndex(x => new { x.OrgId, x.ReceiptNo }).IsUnique();
        b.Entity<CreditNote>().HasIndex(x => new { x.OrgId, x.CreditNoteNo }).IsUnique();
        b.Entity<InventoryPeriod>().HasIndex(x => new { x.OrgId, x.PeriodYm }).IsUnique();
        b.Entity<PeriodClosingSnapshot>().HasIndex(x => new { x.OrgId, x.PeriodYm, x.WarehouseCode, x.PartSku }).IsUnique();
        b.Entity<InventoryJournalEntry>().HasIndex(x => new { x.OrgId, x.JournalNo }).IsUnique();
        b.Entity<OsdClaim>().HasIndex(x => new { x.OrgId, x.ClaimNo }).IsUnique();
        b.Entity<PriceSyncJobRun>().HasIndex(x => new { x.OrgId, x.Tid }).IsUnique();

        b.Entity<ImportShipment>().HasIndex(x => new { x.TenantId, x.ShipmentCode }).IsUnique();
        b.Entity<WavePickBatch>().HasIndex(x => new { x.TenantId, x.WaveCode }).IsUnique();
        b.Entity<PartQualityClaim>().HasIndex(x => new { x.TenantId, x.ClaimCode }).IsUnique();
        b.Entity<PartRecallCampaign>().HasIndex(x => new { x.TenantId, x.RecallCode }).IsUnique();
        b.Entity<IssuedEInvoice>().HasIndex(x => new { x.TenantId, x.InvoiceNo }).IsUnique();

        // Chỉ một lượt thắng khi hai yêu cầu cùng đổi tồn hoặc trạng thái: UPDATE kèm giá trị cũ, lệch thì DbUpdateConcurrencyException.
        foreach (var p in b.Model.GetEntityTypes().SelectMany(e => e.GetProperties()).Where(p => p.Name is "QtyOnHand" or "QtyReserved" or "Status" or "LastNumber"))
            p.IsConcurrencyToken = true;
    }
}
