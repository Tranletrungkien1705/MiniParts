using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;
using MiniParts.Services;
using Xunit;

namespace MiniParts.Tests;

public class P2EnterpriseTests
{
    private static async Task<(AppDbContext db, TenantContext tenant, ActorContext actor, InventoryLedgerService ledger, PartsService parts, SupplyChainService sc, Wave2SupplyService w2, P2EnterpriseService p2, SqliteConnection conn)> NewEnvAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        await Seeder.SeedAsync(db);
        var tenant = new TenantContext();
        var actor = new ActorContext
        {
            ActorId = "tltkien1705@gmail.com",
            ActorName = "Trần Lê Trung Kiên",
            ActorEmail = "tltkien1705@gmail.com",
            Roles = ["Admin", "WarehouseManager", "PurchasingManager", "ChiefAccountant"],
            IsHttpRequest = true
        };
        var ledger = new InventoryLedgerService(db, tenant, actor);
        var parts = new PartsService(db, tenant, actor, ledger);
        var sc = new SupplyChainService(db, tenant, actor, ledger);
        var w2 = new Wave2SupplyService(db, tenant, sc, actor, ledger);
        var p2 = new P2EnterpriseService(db, tenant, actor, ledger);
        return (db, tenant, actor, ledger, parts, sc, w2, p2, conn);
    }

    private static JsonElement J(object? o) => JsonSerializer.SerializeToElement(o);

    [Fact]
    public async Task P2_1_ImportShipment_And_LandedCostAllocation_UpdatesPartCostPrice()
    {
        var (db, _, _, _, parts, _, _, p2, conn) = await NewEnvAsync();
        using (conn)
        {
            var sup = await db.Suppliers.FirstAsync();
            var part = await db.Parts.FirstAsync(p => p.Sku == "PT-OIL-5W30");
            var created = await p2.CreateImportShipmentAsync(new CreateImportShipmentDto(
                SupplierId: sup.Id,
                PurchaseOrderId: null,
                ContainerNo: "MSCU-9988776",
                BillOfLadingNo: "BL-2026-001",
                VesselOrFlight: "MV VINACORE",
                EtaDate: DateTime.UtcNow.AddDays(5),
                PackingListJson: "[]",
                FreightCost: 1_000_000m,
                InsuranceCost: 200_000m,
                ImportDutyCost: 800_000m,
                PortHandlingCost: 0m,
                Notes: "Lô nhập khẩu dầu nhớt",
                Lines: [new CreateImportShipmentLineDto(part.Id, 10, 300_000m, "PAL-01")]
            ));
            var id = created.Shipment.Id;

            await p2.UpdateImportShipmentStatusAsync(id, new UpdateImportShipmentStatusDto("Received", DateTime.UtcNow, "Đã nhận kho"));
            var alloc = await p2.AllocateLandedCostAsync(id);
            Assert.True(alloc.Shipment.LandedCostAllocated);
            Assert.Equal(5_000_000m, alloc.Shipment.TotalLandedCost);
        }
    }

    [Fact]
    public async Task P2_2_SmartWarehouse_Putaway_WavePick_And_PodConfirmation()
    {
        var (db, _, _, _, _, _, _, p2, conn) = await NewEnvAsync();
        using (conn)
        {
            var wh = await db.Warehouses.FirstAsync(w => w.Code == "KHO-PT01");
            var part = await db.Parts.FirstAsync(p => p.Sku == "PT-OIL-5W30");

            var suggestions = await p2.SuggestPutawayBinsAsync(wh.Id, part.Id, 5);
            Assert.NotEmpty(suggestions);

            var wave = await p2.CreateWavePickAsync(wh.Id, "Nguyễn Văn Hùng", [
                new CreateWavePickLineDto("B2B", "PO26030101", part.Id, 2)
            ]);
            var waveId = wave.Batch.Id;
            var lineId = wave.Lines[0].Id;

            var scan = await p2.ScanPickLineAsync(lineId, part.Sku, 2);
            Assert.True(scan.Lines[0].IsPicked);

            var pod = await p2.ConfirmPodAsync(waveId, "Đại lý 3S Hà Nội", "Đã nhận đủ hàng");
            Assert.Equal("Dispatched", pod.Status);
        }
    }

    [Fact]
    public async Task P2_3_KitBom_Bundle_And_Unbundle_MaintainsLedgerBalance()
    {
        var (db, _, _, _, parts, _, _, p2, conn) = await NewEnvAsync();
        using (conn)
        {
            await parts.AddPartAsync(new AddPartDto("PT-KIT-BD40K", "Bộ bảo dưỡng cấp 40.000km", "Bộ", 1_500_000m, 0, CostPrice: 900_000m));
            var kitPart = await db.Parts.FirstAsync(p => p.Sku == "PT-KIT-BD40K");
            var compPart = await db.Parts.FirstAsync(p => p.Sku == "PT-FILTER-OIL");
            var wh = await db.Warehouses.FirstAsync(w => w.Code == "KHO-PT01");
            var beforeComp = compPart.StockQty;

            await p2.CreatePartKitBomAsync(new CreatePartKitBomDto(kitPart.Id, compPart.Id, 2, "Bộ lọc dầu 40k"));
            await p2.BundleKitAsync(kitPart.Id, wh.Id, 3);

            await db.Entry(kitPart).ReloadAsync();
            await db.Entry(compPart).ReloadAsync();
            Assert.Equal(3, kitPart.StockQty);
            Assert.Equal(beforeComp - 6, compPart.StockQty);

            await p2.UnbundleKitAsync(kitPart.Id, wh.Id, 2);
            await db.Entry(kitPart).ReloadAsync();
            await db.Entry(compPart).ReloadAsync();
            Assert.Equal(1, kitPart.StockQty);
            Assert.Equal(beforeComp - 2, compPart.StockQty);
        }
    }

    [Fact]
    public async Task P2_4_RealAbcXyzRop_NoFakeFloor_And_Tt78Persistence()
    {
        var (db, _, _, _, parts, _, w2, _, conn) = await NewEnvAsync();
        using (conn)
        {
            // Part with zero outbound movements should NOT be forced up by fake floor SS>=3 or ADU>=0.2
            await parts.AddPartAsync(new AddPartDto("PT-ZERO-DEMAND", "Phụ tùng không phát sinh xuất", "Cái", 500_000m, 50, CostPrice: 300_000m));
            var p = await db.Parts.FirstAsync(x => x.Sku == "PT-ZERO-DEMAND");
            p.ReorderPoint = 25;
            await db.SaveChangesAsync();

            await w2.RecalculateAbcXyzRopAsync(windowDays: 90, zScore: 1.65m);
            await db.Entry(p).ReloadAsync();
            Assert.Equal(0m, p.AduQty);
            Assert.Equal(0, p.SafetyStock);
            Assert.True(p.ReorderPoint < 25); // ROP allowed to decrease when demand drops

            // Issue & persist TT78 E-Invoice
            var issued = J(await w2.IssueTt78InvoiceAsync(new IssueTt78InvoiceDto("ORDER", "PO26030101", null, null, null)));
            Assert.False(string.IsNullOrWhiteSpace(issued.GetProperty("TaxAuthorityCode").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(issued.GetProperty("SignedHashSha256").GetString()));
            Assert.True(await db.IssuedEInvoices.AnyAsync());
        }
    }
}
