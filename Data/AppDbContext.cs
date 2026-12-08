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

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Org>().HasIndex(x => x.ApiKey).IsUnique();
        b.Entity<PartCategory>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<Warehouse>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<WarehouseBin>().HasIndex(x => new { x.OrgId, x.WarehouseCode, x.BinCode }).IsUnique();
        b.Entity<Supplier>().HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
        b.Entity<Dealer>().HasIndex(x => new { x.OrgId, x.DealerCode }).IsUnique();
        b.Entity<Part>().HasIndex(x => new { x.OrgId, x.Sku }).IsUnique();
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
    }
}
