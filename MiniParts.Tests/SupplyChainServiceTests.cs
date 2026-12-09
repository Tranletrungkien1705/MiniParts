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
    private static async Task<(AppDbContext db, PartsService parts, SupplyChainService sc, Wave2SupplyService w2, SqliteConnection conn)> NewCtxAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        await Seeder.SeedAsync(db);
        var tenant = new TenantContext();
        var sc = new SupplyChainService(db, tenant);
        return (db, new PartsService(db, tenant), sc, new Wave2SupplyService(db, tenant, sc), conn);
    }

    private static JsonElement J(object? o) => JsonSerializer.SerializeToElement(o);

    [Fact]
    public async Task PurchaseOrder_StateMachine_And_WeightedAverageCost_Updates()
    {
        var (db, partsSvc, sc, _, conn) = await NewCtxAsync();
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
        var (_, _, sc, _, conn) = await NewCtxAsync();
        using (conn)
        {
            var res = J(await sc.AutoGeneratePurchaseOrderFromReorderAsync());
            Assert.True(res.GetProperty("createdCount").GetInt32() >= 1);
        }
    }

    [Fact]
    public async Task WorkshopRequisition_Reserve_Issue_ReturnUnused_Lifecycle()
    {
        var (db, partsSvc, sc, _, conn) = await NewCtxAsync();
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
        var (db, partsSvc, sc, _, conn) = await NewCtxAsync();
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
        var (db, partsSvc, sc, _, conn) = await NewCtxAsync();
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
        var (_, partsSvc, sc, _, conn) = await NewCtxAsync();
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

    [Fact]
    public async Task SupersessionChain_BinTransfer_And_BatteryRecharge_Work()
    {
        var (_, _, _, w2, conn) = await NewCtxAsync();
        using (conn)
        {
            var chain = J(await w2.TraceSupersessionChainAsync("58101-OLD"));
            Assert.True(chain.GetProperty("isSuperseded").GetBoolean());
            Assert.Equal("PT-BRAKE-RR", chain.GetProperty("latestSku").GetString());
            Assert.True(chain.GetProperty("chain").GetArrayLength() >= 3);

            var inv = J(await w2.ListBinLotInventoryAsync("KHO-PT01"));
            Assert.True(inv.GetProperty("rechargeDueCount").GetInt32() >= 2);
            var firstDueId = inv.GetProperty("lots").EnumerateArray().First(l => l.GetProperty("rechargeAlert").GetBoolean()).GetProperty("Id").GetInt64();
            var recharged = J(await w2.RechargeBatteryLotAsync(firstDueId));
            Assert.Equal("Active", recharged.GetProperty("Status").GetString());

            var bt = J(await w2.ExecuteBinTransferAsync(new BinTransferDto("PT-OIL-5W30", "KHO-PT01", "A1-01", "A1-05", 5, "LOT-SH2601A")));
            Assert.Equal("A1-05", bt.GetProperty("ToBinCode").GetString());
        }
    }

    [Fact]
    public async Task Replenishment_AbcXyz_PrToPo_GrnIqcPutaway_And_3WayMatch_Work()
    {
        var (db, _, sc, w2, conn) = await NewCtxAsync();
        using (conn)
        {
            var rec = J(await w2.RecalculateAbcXyzRopAsync());
            Assert.Equal(28, rec.GetProperty("updatedSkus").GetInt32());

            var prs = J(await w2.CreatePrFromRopAsync("NCC-BOSCH", "Test Planner"));
            Assert.True(prs.GetProperty("createdCount").GetInt32() >= 1);
            var prNo = prs.GetProperty("items")[0].GetProperty("PrNo").GetString()!;

            var app = J(await w2.ApprovePurchaseRequisitionAsync(prNo, "GĐ Test"));
            Assert.Equal("Approved", app.GetProperty("Status").GetString());

            var conv = J(await w2.ConvertPrToPoAsync(prNo));
            Assert.Equal("ConvertedToPo", conv.GetProperty("Status").GetString());
            var poNo = conv.GetProperty("poNo").GetString()!;

            await sc.TransitionPurchaseOrderAsync(poNo, "approve");
            await sc.TransitionPurchaseOrderAsync(poNo, "order");
            var grn = J(await w2.CreateGrnFromPoAsync(new CreateGrnFromPoDto(poNo, "HD-TEST-99")));
            var grnNo = grn.GetProperty("GrnNo").GetString()!;
            var grnDetail = J(await w2.GetGrnAsync(grnNo));
            var firstLine = grnDetail.GetProperty("lines")[0];
            var sku = firstLine.GetProperty("Sku").GetString()!;
            var ordQty = firstLine.GetProperty("OrderedQty").GetInt32();

            var prevQty = (await db.Parts.FirstAsync(p => p.Sku == sku)).StockQty;
            await w2.InspectGrnIqcAsync(grnNo, new IqcInspectDto([new IqcLineDto(sku, Math.Max(1, ordQty - 1), 1, "D1-01", "LOT-TEST-IQC")]));
            var posted = J(await w2.PostPutawayGrnAsync(grnNo));
            Assert.Equal("Posted", posted.GetProperty("Status").GetString());

            var afterQty = (await db.Parts.AsNoTracking().FirstAsync(p => p.Sku == sku)).StockQty;
            Assert.Equal(prevQty + Math.Max(1, ordQty - 1), afterQty);

            var poTotal = (await db.PurchaseOrders.AsNoTracking().FirstAsync(p => p.PoNo == poNo)).GrandTotal;
            var match = J(await w2.VerifyThreeWayMatchAsync(grnNo, new ThreeWayMatchDto("HD-TEST-99", poTotal)));
            Assert.Equal("Matched", match.GetProperty("MatchStatus").GetString());
        }
    }

    [Fact]
    public async Task CoreReturn_CreditOverride_Rma_Tt78Xml_And_All6BiReports_Work()
    {
        var (db, partsSvc, _, w2, conn) = await NewCtxAsync();
        using (conn)
        {
            // Core Return lifecycle
            var cr = J(await w2.AddCoreReturnAsync(new AddCoreReturnDto("REQ-RO-001", "RO26030101", "PT-BATT-60AH", "Nguyễn Văn Hùng")));
            var coreNo = cr.GetProperty("CoreNo").GetString()!;
            await w2.TransitionCoreReturnAsync(coreNo, new TransitionCoreDto("receive"));
            var oem = J(await w2.TransitionCoreReturnAsync(coreNo, new TransitionCoreDto("return-oem", "WC-99")));
            Assert.Equal("ReturnedToOem", oem.GetProperty("Status").GetString());

            // Credit Override allows blocked dealer order confirm
            var ordBlocked = J(await partsSvc.CreateOrderAsync(new CreateOrderDto("VN005", [new OrderLineDto("PT-OIL-5W30", 1)], "SO-OVR-01")));
            Assert.Equal("Draft", ordBlocked.GetProperty("status").GetString());
            await Assert.ThrowsAsync<InvalidOperationException>(() => partsSvc.ConfirmOrderAsync("SO-OVR-01"));
            await w2.OverrideOrderCreditAsync("SO-OVR-01", new OverrideCreditDto("GĐ bảo lãnh công nợ"));
            var confirmed = J(await partsSvc.ConfirmOrderAsync("SO-OVR-01"));
            Assert.Equal("Confirmed", confirmed.GetProperty("status").GetString());

            // RMA Sales Return
            var preRet = (await db.Parts.AsNoTracking().FirstAsync(p => p.Sku == "PT-OIL-5W30")).StockQty;
            var rma = J(await w2.CreateSalesReturnAsync(new CreateSalesReturnDto("PO26030101", "Đặt dư", [new SalesReturnLineDto("PT-OIL-5W30", 2)])));
            var rmaNo = rma.GetProperty("RmaNo").GetString()!;
            await w2.ProcessSalesReturnAsync(rmaNo, "restock");
            Assert.Equal(preRet + 2, (await db.Parts.AsNoTracking().FirstAsync(p => p.Sku == "PT-OIL-5W30")).StockQty);

            // TT78 & PXK-KVCNB XML
            var xmlB2b = J(await w2.PreviewTt78XmlAsync("order", "PO26030101"));
            Assert.True(xmlB2b.GetProperty("passedAll").GetBoolean());
            Assert.Contains("<PBan>2.1.0</PBan>", xmlB2b.GetProperty("xml").GetString());
            var xmlTrf = J(await w2.PreviewTt78XmlAsync("transfer", "TRF-WH-260301"));
            Assert.True(xmlTrf.GetProperty("passedAll").GetBoolean());
            Assert.Equal("PXK-KVCNB", xmlTrf.GetProperty("docType").GetString());

            // All Wave 2-3 BI Reports
            Assert.Equal(9, J(await w2.ReportAbcXyzMatrixAsync()).GetProperty("matrix").GetArrayLength());
            Assert.True(J(await w2.ReportFillRateBackorderAsync()).GetProperty("firstTimeFillRatePct").GetDecimal() >= 0);
            Assert.True(J(await w2.ReportNxtTt200Async()).GetProperty("items").GetArrayLength() >= 28);
            Assert.True(J(await w2.ReportB2BRevenueArAsync()).GetProperty("totalNetRevenue").GetDecimal() > 0);
            Assert.True(J(await w2.ReportVendorWorkshopAsync()).GetProperty("avgVendorOtifPct").GetDecimal() > 0);
        }
    }
}
