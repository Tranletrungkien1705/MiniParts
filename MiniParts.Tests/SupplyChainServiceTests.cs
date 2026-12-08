using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;
using MiniParts.Services;
using Xunit;

namespace MiniParts.Tests;

public class SupplyChainServiceTests
{
    private static async Task<(AppDbContext db, PartsService parts, SupplyChainService sc, SqliteConnection conn)> NewCtxAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        await Seeder.SeedAsync(db);
        var tenant = new TenantContext();
        return (db, new PartsService(db, tenant), new SupplyChainService(db, tenant), conn);
    }

    private static JsonElement J(object? o) => JsonSerializer.SerializeToElement(o);

    [Fact]
    public async Task PurchaseOrder_StateMachine_And_WeightedAverageCost_Updates()
    {
        var (db, partsSvc, sc, conn) = await NewCtxAsync();
        using (conn)
        {
            await partsSvc.AddPartAsync(new AddPartDto("PT-MAC-01", "Lọc dầu MAC", "Cái", 150_000, 10, CostPrice: 100_000, MinStock: 12));

            var po = J(await sc.CreatePurchaseOrderAsync(new CreatePoDto(
                "NCC-MOBIS",
                "KHO-PT01",
                [new PoLineDto("PT-MAC-01", 10, 200_000)])));
            var poNo = po.GetProperty("PoNo").GetString()!;
            Assert.Equal("Draft", po.GetProperty("status").GetString());

            var app = J(await sc.TransitionPurchaseOrderAsync(poNo, "approve"));
            Assert.Equal("Approved", app.GetProperty("status").GetString());

            var ord = J(await sc.TransitionPurchaseOrderAsync(poNo, "order"));
            Assert.Equal("Ordered", ord.GetProperty("status").GetString());

            // Partial receive 4 units at 200,000: (10*100,000 + 4*200,000) / 14 = 128,571
            var r1 = J(await sc.ReceivePurchaseOrderAsync(poNo, new ReceivePoDto([new ReceivePoLineDto("PT-MAC-01", 4)])));
            Assert.Equal("PartiallyReceived", r1.GetProperty("status").GetString());
            var p1 = await db.Parts.FirstAsync(p => p.Sku == "PT-MAC-01");
            Assert.Equal(14, p1.StockQty);
            Assert.Equal(128_571m, p1.CostPrice);

            // Receive remaining 6 units at 200,000: (14*128,571 + 6*200,000) / 20 = 150,000
            var r2 = J(await sc.ReceivePurchaseOrderAsync(poNo, new ReceivePoDto([new ReceivePoLineDto("PT-MAC-01", 6)])));
            Assert.Equal("Received", r2.GetProperty("status").GetString());
            await db.Entry(p1).ReloadAsync();
            Assert.Equal(20, p1.StockQty);
            Assert.Equal(150_000m, p1.CostPrice);
        }
    }

    [Fact]
    public async Task AutoReorder_GeneratesSupplierPOs_FromMinMaxRop()
    {
        var (_, _, sc, conn) = await NewCtxAsync();
        using (conn)
        {
            var res = J(await sc.AutoGeneratePurchaseOrderFromReorderAsync());
            Assert.True(res.GetProperty("createdCount").GetInt32() >= 1);
        }
    }

    [Fact]
    public async Task WorkshopRequisition_Reserve_Issue_ReturnUnused_Lifecycle()
    {
        var (db, partsSvc, sc, conn) = await NewCtxAsync();
        using (conn)
        {
            await partsSvc.AddPartAsync(new AddPartDto("PT-WR-01", "Bugi Xưởng", "Chiếc", 240_000, 10, CostPrice: 160_000));

            var wr = J(await sc.CreateWorkshopReqAsync(new CreateWorkshopReqDto(
                "RO2603999", "Lê Hương", "Nguyễn Hùng",
                [new WorkshopLineDto("PT-WR-01", 4)], Priority: "VOR")));
            var reqNo = wr.GetProperty("ReqNo").GetString()!;
            Assert.Equal("Requested", wr.GetProperty("status").GetString());

            // Reserve 4 -> ReservedQty = 4, StockQty still 10
            var rsv = J(await sc.ReserveWorkshopReqAsync(reqNo));
            Assert.Equal("Reserved", rsv.GetProperty("status").GetString());
            var p = await db.Parts.FirstAsync(x => x.Sku == "PT-WR-01");
            Assert.Equal(10, p.StockQty);
            Assert.Equal(4, p.ReservedQty);

            // Issue -> StockQty = 6, ReservedQty = 0
            var iss = J(await sc.IssueWorkshopReqAsync(reqNo));
            Assert.Equal("Issued", iss.GetProperty("status").GetString());
            await db.Entry(p).ReloadAsync();
            Assert.Equal(6, p.StockQty);
            Assert.Equal(0, p.ReservedQty);

            // Return 1 unused -> StockQty = 7, status = ReturnedUnused
            var ret = J(await sc.ReturnWorkshopReqAsync(reqNo, new ReturnWorkshopReqDto([new ReturnWorkshopLineDto("PT-WR-01", 1)])));
            Assert.Equal("ReturnedUnused", ret.GetProperty("status").GetString());
            await db.Entry(p).ReloadAsync();
            Assert.Equal(7, p.StockQty);
        }
    }

    [Fact]
    public async Task StockTransfer_DispatchInTransit_And_ReceiveWithDiscrepancy()
    {
        var (db, partsSvc, sc, conn) = await NewCtxAsync();
        using (conn)
        {
            await partsSvc.AddPartAsync(new AddPartDto("PT-TRF-01", "Lọc gió điều chuyển", "Cái", 300_000, 20, CostPrice: 200_000));

            var tr = J(await sc.CreateTransferAsync(new CreateTransferDto(
                "KHO-PT01", "KHO-PT02", [new TransferLineDto("PT-TRF-01", 10)], "Vận tải Test", "VT-99")));
            var trNo = tr.GetProperty("TransferNo").GetString()!;
            Assert.Equal("Draft", tr.GetProperty("status").GetString());

            var disp = J(await sc.DispatchTransferAsync(trNo));
            Assert.Equal("InTransit", disp.GetProperty("status").GetString());
            var p = await db.Parts.FirstAsync(x => x.Sku == "PT-TRF-01");
            Assert.Equal(10, p.StockQty);

            // Receive 9 good, 1 damaged -> Discrepancy, stock = 19
            var rec = J(await sc.ReceiveTransferAsync(trNo, new ReceiveTransferDto([new ReceiveTransferLineDto("PT-TRF-01", 9, 1)], "Vỡ 1 cái")));
            Assert.Equal("Discrepancy", rec.GetProperty("status").GetString());
            await db.Entry(p).ReloadAsync();
            Assert.Equal(19, p.StockQty);
        }
    }

    [Fact]
    public async Task CycleCount_BlindCount_Submit_And_ApproveShrinkage()
    {
        var (db, partsSvc, sc, conn) = await NewCtxAsync();
        using (conn)
        {
            await partsSvc.AddPartAsync(new AddPartDto("PT-CC-01", "Cảm biến kiểm kê", "Cái", 500_000, 15, CostPrice: 350_000));

            var cc = J(await sc.CreateCycleCountAsync(new CreateCycleCountDto("KHO-PT01", "All", true, "Kiểm kê test", ["PT-CC-01"])));
            var countNo = cc.GetProperty("CountNo").GetString()!;
            await sc.StartCycleCountAsync(countNo);

            // Blind count hides SystemQty
            var detailCounting = J(await sc.GetCycleCountAsync(countNo));
            Assert.Equal(JsonValueKind.Null, detailCounting.GetProperty("TotalSystemQty").ValueKind);

            // Submit 13 (shrinkage -2)
            var sub = J(await sc.SubmitCycleCountAsync(countNo, new SubmitCycleCountDto([new SubmitCycleCountLineDto("PT-CC-01", 13, "Thất thoát 2 cái")])));
            Assert.Equal("Submitted", sub.GetProperty("status").GetString());
            Assert.Equal(-2, sub.GetProperty("TotalVarianceQty").GetInt32());

            var app = J(await sc.ApproveCycleCountAsync(countNo, new ApproveCycleCountDto("Kế toán trưởng", true)));
            Assert.Equal("Approved", app.GetProperty("status").GetString());
            var p = await db.Parts.FirstAsync(x => x.Sku == "PT-CC-01");
            Assert.Equal(13, p.StockQty);
        }
    }

    [Fact]
    public async Task MasterData_Crud_And_BiReports_Work()
    {
        var (_, partsSvc, sc, conn) = await NewCtxAsync();
        using (conn)
        {
            await sc.UpsertWarehouseAsync(new UpsertWarehouseDto("KHO-TEST", "Kho Test", "Branch", "HCM", "TP.HCM"));
            await sc.UpsertBinAsync(new UpsertBinDto("KHO-TEST", "Z1", "T1-01"));
            await sc.UpsertSupplierAsync(new UpsertSupplierDto("NCC-TEST", "NCC Test"));
            await sc.UpsertDealerAsync(new UpsertDealerDto("DL-TEST", "Đại lý Test"));
            await sc.UpsertCategoryAsync(new UpsertCategoryDto("CAT-TEST", "Nhóm Test"));

            Assert.True(J(await sc.ListWarehousesAsync("KHO-TEST")).GetProperty("count").GetInt32() >= 1);
            Assert.True(J(await sc.ListBinsAsync("KHO-TEST")).GetProperty("count").GetInt32() >= 1);
            Assert.True(J(await sc.ListSuppliersAsync("NCC-TEST")).GetProperty("count").GetInt32() >= 1);
            Assert.True(J(await sc.ListDealersAsync("DL-TEST")).GetProperty("count").GetInt32() >= 1);
            Assert.True(J(await sc.ListCategoriesAsync("CAT-TEST")).GetProperty("count").GetInt32() >= 1);

            var val = J(await sc.ReportValuationAbcAsync());
            Assert.True(val.GetProperty("totalCostValue").GetDecimal() > 0);
            var aging = J(await sc.ReportAgingDeadStockAsync(90));
            Assert.True(aging.GetProperty("totalSlowDeadSkus").GetInt32() >= 1);
            var stockout = J(await sc.ReportStockoutBackorderAsync());
            Assert.True(stockout.GetProperty("items").GetArrayLength() >= 1);

            await partsSvc.AddPartAsync(new AddPartDto("PT-DEL-01", "Xóa thử", "Cái", 100_000, 1));
            Assert.True(await partsSvc.DeletePartAsync("PT-DEL-01"));
        }
    }
}
