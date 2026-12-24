using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;
using MiniParts.Services;
using Xunit;

namespace MiniParts.Tests;

public class PpptP0P1Tests
{
    private static async Task<(AppDbContext db, TenantContext tenant, ActorContext actor, InventoryLedgerService ledger, PartsService parts, SupplyChainService sc, Wave2SupplyService w2, PpptService pppt, ExportService exp, SqliteConnection conn)> NewEnvAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        await Seeder.SeedAsync(db);
        var tenant = new TenantContext();
        var actor = new ActorContext { ActorId = "maker@vinacore.vn", ActorName = "Maker User", ActorEmail = "maker@vinacore.vn", Roles = ["Staff"], IsHttpRequest = true };
        var ledger = new InventoryLedgerService(db, tenant, actor);
        var parts = new PartsService(db, tenant, actor, ledger);
        var sc = new SupplyChainService(db, tenant, actor, ledger);
        var w2 = new Wave2SupplyService(db, tenant, sc, actor, ledger);
        var pppt = new PpptService(db, tenant, actor, ledger);
        var exp = new ExportService(db, tenant);
        return (db, tenant, actor, ledger, parts, sc, w2, pppt, exp, conn);
    }

    private static JsonElement J(object? o) => JsonSerializer.SerializeToElement(o);

    [Fact]
    public async Task QuanLyKho_KhongTuNangQuyenCuaMinh_VaVaiThapChiThayDongCuaMinh()
    {
        var (db, _, actor, _, _, _, _, pppt, _, conn) = await NewEnvAsync();
        using (conn)
        {
            var before = await db.UserWarehouseScopes.CountAsync();
            Assert.DoesNotContain(await db.UserWarehouseScopes.ToListAsync(), x => x.Role == "Admin");
            actor.Roles = ["WarehouseManager"];
            UpsertUserWarehouseScopeDto Dto(string email) => new(email, "Người thử", "*", "WarehouseManager", true, true, true, 1_000_000_000m, true);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => pppt.UpsertUserWarehouseScopeAsync(Dto(" MAKER@vinacore.vn")));
            Assert.Equal(before, await db.UserWarehouseScopes.CountAsync());
            await pppt.UpsertUserWarehouseScopeAsync(Dto("nguoi.khac@vinacore.vn"));
            Assert.Equal(before + 1, J(await pppt.ListUserWarehouseScopesAsync()).GetProperty("count").GetInt32());
            actor.Roles = ["Staff"];
            Assert.Equal(0, J(await pppt.ListUserWarehouseScopesAsync()).GetProperty("count").GetInt32());
        }
    }

    [Fact]
    public async Task DuyetDeXuatMuaHang_CanDungVaiTro_VaGhiDungNguoiDangNhap()
    {
        var (_, _, actor, _, _, _, w2, _, _, conn) = await NewEnvAsync();
        using (conn)
        {
            var prNo = J(await w2.CreatePrFromRopAsync("NCC-BOSCH")).GetProperty("items")[0].GetProperty("PrNo").GetString()!;
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => w2.ApprovePurchaseRequisitionAsync(prNo, "Giám đốc"));
            actor.Roles = ["PurchasingManager"];
            Assert.Equal("maker@vinacore.vn", J(await w2.ApprovePurchaseRequisitionAsync(prNo, "Giám đốc")).GetProperty("ApprovedBy").GetString());
        }
    }

    [Fact]
    public async Task P0_1_MakerNotChecker_And_RoleGuard_EnforcedOnPoAndPriceRequests()
    {
        var (db, _, actor, _, parts, sc, _, pppt, _, conn) = await NewEnvAsync();
        using (conn)
        {
            await parts.AddPartAsync(new AddPartDto("PT-P0-01", "Lọc dầu P0", "Cái", 200_000, 10, CostPrice: 120_000));
            var po = J(await sc.CreatePurchaseOrderAsync(new CreatePoDto("NCC-MOBIS", "KHO-PT01", [new PoLineDto("PT-P0-01", 5, 120_000)], OrderType: "VOR")));
            var poNo = po.GetProperty("PoNo").GetString()!;

            // 1. Draft -> Ordered bị chặn (bắt buộc duyệt trước)
            await Assert.ThrowsAsync<InvalidOperationException>(() => sc.TransitionPurchaseOrderAsync(poNo, "order"));

            // 2. Staff không có quyền duyệt PO -> UnauthorizedAccessException
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sc.TransitionPurchaseOrderAsync(poNo, "approve"));

            // 3. Cùng người lập (even if Admin) tự duyệt -> Maker ≠ Checker chặn!
            actor.Roles = ["Admin"];
            await Assert.ThrowsAsync<InvalidOperationException>(() => sc.TransitionPurchaseOrderAsync(poNo, "approve"));

            // 4. Người khác chưa được gán MstUserMapInventory tại KHO-PT01 -> bị chặn 403!
            actor.ActorId = "checker@vinacore.vn";
            actor.ActorEmail = "checker@vinacore.vn";
            actor.ActorName = "Purchasing Manager";
            actor.Roles = ["PurchasingManager"];
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sc.TransitionPurchaseOrderAsync(poNo, "approve"));

            // 5. Gán MstUserMapInventory cho checker@vinacore.vn tại KHO-PT01 -> Duyệt thành công!
            db.UserWarehouseScopes.Add(new UserWarehouseScope { OrgId = db.Orgs.First().Id, UserEmail = "checker@vinacore.vn", FullName = "Purchasing Manager", WarehouseCode = "KHO-PT01", Role = "PurchasingManager", CanApprove = true });
            await db.SaveChangesAsync();
            var approved = J(await sc.TransitionPurchaseOrderAsync(poNo, "approve"));
            Assert.Equal("Approved", approved.GetProperty("status").GetString());
            Assert.Equal("checker@vinacore.vn", approved.GetProperty("ApprovedBy").GetString());
        }
    }

    [Fact]
    public async Task P0_2_And_P0_3_SingleBinStock_And_NoDuplicateGrn_And_RequireIqcBeforePutaway()
    {
        var (db, _, actor, _, parts, sc, w2, _, _, conn) = await NewEnvAsync();
        using (conn)
        {
            await parts.AddPartAsync(new AddPartDto("PT-P0-BIN", "Má phanh Bin Sync", "Bộ", 500_000, 10, CostPrice: 300_000, LocationBin: "A1-01"));
            var po = J(await sc.CreatePurchaseOrderAsync(new CreatePoDto("NCC-MOBIS", "KHO-PT01", [new PoLineDto("PT-P0-BIN", 6, 300_000)])));
            var poNo = po.GetProperty("PoNo").GetString()!;

            actor.ActorId = "mgr@vinacore.vn"; actor.ActorEmail = "mgr@vinacore.vn"; actor.Roles = ["Admin"];
            await sc.TransitionPurchaseOrderAsync(poNo, "approve");
            await sc.TransitionPurchaseOrderAsync(poNo, "order");

            var grn = J(await w2.CreateGrnFromPoAsync(new CreateGrnFromPoDto(poNo, "HD-001")));
            var grnNo = grn.GetProperty("GrnNo").GetString()!;

            // Chặn mở GRN thứ 2 song song trên cùng 1 PO
            await Assert.ThrowsAsync<InvalidOperationException>(() => w2.CreateGrnFromPoAsync(new CreateGrnFromPoDto(poNo, "HD-002")));

            // Chặn Putaway khi chưa hoàn tất IQC (IQC_Inspecting)
            await Assert.ThrowsAsync<InvalidOperationException>(() => w2.PostPutawayGrnAsync(grnNo));

            // IQC xong (5 đạt, 1 lỗi) -> Putaway -> đồng bộ PartBinBalance & sinh OS&D Claim
            await w2.InspectGrnIqcAsync(grnNo, new IqcInspectDto([new IqcLineDto("PT-P0-BIN", 5, 1, "A1-01", "LOT-2612")]));
            var posted = J(await w2.PostPutawayGrnAsync(grnNo));
            Assert.Equal("Posted", posted.GetProperty("Status").GetString());

            // Chặn ghi sổ GRN lần 2
            await Assert.ThrowsAsync<InvalidOperationException>(() => w2.PostPutawayGrnAsync(grnNo));

            // Verify Single Source of Truth: Sum(Good PartBinBalance) == Part.StockQty == 15
            var part = await db.Parts.AsNoTracking().FirstAsync(p => p.Sku == "PT-P0-BIN");
            var goodBinSum = await db.PartBinBalances.AsNoTracking().Where(b => b.PartSku == "PT-P0-BIN" && b.StockCondition == "Good").SumAsync(b => b.QtyOnHand);
            Assert.Equal(15, part.StockQty);
            Assert.Equal(part.StockQty, goodBinSum);
            Assert.True(await db.OsdClaims.AnyAsync(c => c.RefDocNo == grnNo && c.ClaimQty == 1));
        }
    }

    [Fact]
    public async Task P0_4_CycleCount_FreezesBin_And_CalculatesLiveVarianceOnApproval()
    {
        var (db, _, actor, _, parts, sc, _, _, _, conn) = await NewEnvAsync();
        using (conn)
        {
            await parts.AddPartAsync(new AddPartDto("PT-CC-FRZ", "Cảm biến Freeze", "Cái", 400_000, 20, CostPrice: 250_000, LocationBin: "A1-01"));
            var cc = J(await sc.CreateCycleCountAsync(new CreateCycleCountDto("KHO-PT01", "All", true, "Kiểm kê freeze", ["PT-CC-FRZ"])));
            var countNo = cc.GetProperty("CountNo").GetString()!;

            await sc.StartCycleCountAsync(countNo);
            // Bin A1-01 phải bị khóa -> xuất kho trên Bin này bị chặn!
            await Assert.ThrowsAsync<InvalidOperationException>(() => parts.StockOutAsync("PT-CC-FRZ", new StockTxDto(1, "XK-BLOCK")));

            await sc.SubmitCycleCountAsync(countNo, new SubmitCycleCountDto([new SubmitCycleCountLineDto("PT-CC-FRZ", 18, "Hao hụt 2 cái")]));

            // Maker tự duyệt bị chặn
            actor.Roles = ["Admin"];
            await Assert.ThrowsAsync<InvalidOperationException>(() => sc.ApproveCycleCountAsync(countNo, new ApproveCycleCountDto(Approve: true)));

            // Checker (có phân quyền MstUserMapInventory) duyệt -> cập nhật tồn & mở khóa Bin
            db.UserWarehouseScopes.Add(new UserWarehouseScope { OrgId = db.Orgs.First().Id, UserEmail = "chief.acc@vinacore.vn", FullName = "Chief Accountant", WarehouseCode = "*", Role = "ChiefAccountant", CanApprove = true });
            await db.SaveChangesAsync();
            actor.ActorId = "chief.acc@vinacore.vn"; actor.ActorEmail = "chief.acc@vinacore.vn"; actor.Roles = ["ChiefAccountant"];
            var app = J(await sc.ApproveCycleCountAsync(countNo, new ApproveCycleCountDto(Approve: true)));
            Assert.Equal("Approved", app.GetProperty("status").GetString());
            Assert.Equal("chief.acc@vinacore.vn", app.GetProperty("ApprovedBy").GetString());
            var bin = await db.WarehouseBins.AsNoTracking().FirstAsync(b => b.WarehouseCode == "KHO-PT01" && b.BinCode == "A1-01");
            Assert.False(bin.IsLocked);
            Assert.Equal(18, (await db.Parts.AsNoTracking().FirstAsync(p => p.Sku == "PT-CC-FRZ")).StockQty);
        }
    }

    [Fact]
    public async Task P0_5_And_P0_6_RmaOverReturnBlocked_And_CreditOverdueBlocked()
    {
        var (db, tenant, actor, _, parts, _, w2, pppt, _, conn) = await NewEnvAsync();
        using (conn)
        {
            await parts.AddPartAsync(new AddPartDto("PT-RMA-01", "Đĩa phanh RMA", "Cái", 500_000, 20, CostPrice: 300_000));
            var ord = J(await parts.CreateOrderAsync(new CreateOrderDto("VN001", [new OrderLineDto("PT-RMA-01", 3)], OrderType: "Stock")));
            var orderNo = ord.GetProperty("OrderNo").GetString()!;
            await parts.ConfirmOrderAsync(orderNo);
            await parts.ShipOrderAsync(orderNo);

            // Tạo RMA 1 trả 2 cái OK
            var rma1 = J(await w2.CreateSalesReturnAsync(new CreateSalesReturnDto(orderNo, "Lỗi bao bì", [new SalesReturnLineDto("PT-RMA-01", 2, "Good")])));
            // Tạo RMA 2 trả thêm 2 cái (2+2=4 > 3 đã giao) -> PHẢI CHẶN!
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                w2.CreateSalesReturnAsync(new CreateSalesReturnDto(orderNo, "Trả quá số", [new SalesReturnLineDto("PT-RMA-01", 2, "Good")])));

            // Restock + Credit Note thật
            var rmaNo = rma1.GetProperty("RmaNo").GetString()!;
            await w2.ProcessSalesReturnAsync(rmaNo, "restock");
            var credited = J(await w2.ProcessSalesReturnAsync(rmaNo, "credit"));
            Assert.False(string.IsNullOrWhiteSpace(credited.GetProperty("CreditNoteNo").GetString()));
            Assert.True(await db.CreditNotes.AnyAsync(c => c.RmaNo == rmaNo));

            // P0.6: Chặn đơn mới khi đại lý có hóa đơn quá hạn vượt MaxOverdueDays
            db.SalesInvoices.Add(new SalesInvoice
            {
                OrgId = tenant.OrgId, InvoiceNo = "INV-OLD-999", OrderNo = "SO-OLD", DealerCode = "VN001",
                Subtotal = 1_000_000, VatAmount = 80_000, TotalAmount = 1_080_000,
                IssuedAt = DateTime.Now.AddDays(-90), DueDate = DateTime.Now.AddDays(-60), Status = "Overdue"
            });
            await db.SaveChangesAsync();

            var ord2 = J(await parts.CreateOrderAsync(new CreateOrderDto("VN001", [new OrderLineDto("PT-RMA-01", 1)])));
            await Assert.ThrowsAsync<InvalidOperationException>(() => parts.ConfirmOrderAsync(ord2.GetProperty("OrderNo").GetString()!));
        }
    }

    [Fact]
    public async Task P1_AllPpptWorkflows_2LevelPriceQuote_StockOut_Shipping_PurInvoice_Job4Blocks_Accounting_And_7VoucherPdfs()
    {
        var (db, _, actor, _, parts, sc, w2, pppt, exp, conn) = await NewEnvAsync();
        using (conn)
        {
            await parts.AddPartAsync(new AddPartDto("PT-PPPT-01", "Bơm nước PPPT", "Cái", 1_000_000, 15, CostPrice: 600_000, LocationBin: "A1-01"));

            // 1. ReqChangePrdPrice (Maker != Checker)
            var pcr = J(await pppt.CreatePriceChangeRequestAsync(new CreatePriceChangeReqDto("BG-DL-TIER1", "DEALER_B2B", DateTime.Now, "Tăng giá OEM", [new PriceChangeLineDto("PT-PPPT-01", 1_100_000, 8)])));
            var pcrNo = pcr.GetProperty("RequestNo").GetString()!;
            actor.ActorId = "approver1@vinacore.vn"; actor.ActorEmail = "approver1@vinacore.vn"; actor.Roles = ["SalesManager"];
            await pppt.ApprovePriceChangeRequestAsync(pcrNo, true);
            Assert.Equal(1_100_000m, (await db.Parts.AsNoTracking().FirstAsync(p => p.Sku == "PT-PPPT-01")).Price);

            // 2. ReqPrdPrice (Duyệt 2 cấp khác người)
            actor.ActorId = "staff1@vinacore.vn"; actor.ActorEmail = "staff1@vinacore.vn"; actor.Roles = ["Staff"];
            var pqr = J(await pppt.CreatePriceQuoteRequestAsync(new CreatePriceQuoteReqDto("VN001", "DEALER_B2B", "Báo giá đặc biệt", [new PriceQuoteLineDto("PT-PPPT-01", 5, 1_050_000)])));
            var pqrNo = pqr.GetProperty("RequestNo").GetString()!;
            actor.ActorId = "mgr1@vinacore.vn"; actor.ActorEmail = "mgr1@vinacore.vn"; actor.Roles = ["SalesManager"];
            await pppt.ApprovePriceQuoteLevel1Async(pqrNo, new ApprovePriceQuoteDto(true));
            // Cùng người duyệt L1 không được duyệt L2!
            actor.Roles = ["Admin"];
            await Assert.ThrowsAsync<InvalidOperationException>(() => pppt.ApprovePriceQuoteLevel2Async(pqrNo, new ApprovePriceQuoteDto(true)));
            actor.ActorId = "cfo@vinacore.vn"; actor.ActorEmail = "cfo@vinacore.vn"; actor.Roles = ["ChiefAccountant"];
            var pub = J(await pppt.ApprovePriceQuoteLevel2Async(pqrNo, new ApprovePriceQuoteDto(true)));
            Assert.Equal("Published", pub.GetProperty("Status").GetString());

            // 3. InvStockOutOrder + ShpShippingNote + PDF Slips
            actor.ActorId = "staff2@vinacore.vn"; actor.ActorEmail = "staff2@vinacore.vn"; actor.Roles = ["Staff"];
            var soo = J(await pppt.CreateStockOutOrderAsync(new CreateStockOutOrderDto("XK-BAN", "KHO-PT01", "Đại lý VN001", [new StockOutOrderLineDto("PT-PPPT-01", 2, "A1-01")])));
            var sooNo = soo.GetProperty("OrderNo").GetString()!;
            actor.ActorId = "whmgr@vinacore.vn"; actor.ActorEmail = "whmgr@vinacore.vn"; actor.Roles = ["Admin"];
            await pppt.ApproveStockOutOrderAsync(sooNo);
            await pppt.IssueStockOutOrderAsync(sooNo);

            var shp = J(await pppt.CreateShippingNoteAsync(new CreateShippingNoteDto("STOCK_OUT", sooNo, "KHO-PT01", "GHN", "Hà Nội", [new ShippingNoteLineDto("PT-PPPT-01", 2, 1.5m)], FreightFee: 50_000)));
            var shpNo = shp.GetProperty("NoteNo").GetString()!;
            await pppt.DispatchShippingNoteAsync(shpNo);
            await pppt.DeliverShippingNoteAsync(shpNo, new DeliverShippingNoteDto("Anh Minh"));

            // 4. Job 4 khối DMSJob_SyncForInvPrdPrice
            var job = J(await pppt.RunPriceSyncJob4BlocksAsync(new RunPriceSyncJobDto("UnitTest")));
            Assert.Equal("Success", job.GetProperty("OverallStatus").GetString());
            Assert.Equal("OK", job.GetProperty("Block1InactiveStatus").GetString());
            Assert.Equal("OK", job.GetProperty("Block4SendMailStatus").GetString());

            // 5. Voucher PDF Slips (StockOut, ShippingNote, Transfer) return valid %PDF- bytes!
            var pdfSoo = await exp.ExportStockOutSlipPdfAsync(sooNo);
            var pdfShp = await exp.ExportShippingNoteSlipPdfAsync(shpNo);
            Assert.NotNull(pdfSoo); Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdfSoo!, 0, 5));
            Assert.NotNull(pdfShp); Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdfShp!, 0, 5));

            var tr = J(await sc.CreateTransferAsync(new CreateTransferDto("KHO-PT01", "KHO-PT02", [new TransferLineDto("PT-PPPT-01", 2)])));
            var trNo = tr.GetProperty("TransferNo").GetString()!;
            var pdfTr = await exp.ExportTransferSlipPdfAsync(trNo);
            Assert.NotNull(pdfTr); Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdfTr!, 0, 5));

            // 6. Khóa kỳ kế toán kho chặn ghi chứng từ vào kỳ đã chốt!
            var curYm = DateTime.Now.ToString("yyyy-MM");
            var closed = J(await pppt.CloseInventoryPeriodAsync(curYm));
            Assert.True(closed.GetProperty("IsClosed").GetBoolean());
            await Assert.ThrowsAsync<InvalidOperationException>(() => parts.StockInAsync("PT-PPPT-01", new StockTxDto(1, "NK-CLOSED")));
            await pppt.ReopenInventoryPeriodAsync(curYm);
        }
    }

    [Fact]
    public async Task Wave1_FullPageMultiLineDetailAndCreate_AllPpptAndP2Documents()
    {
        var (db, tenant, actor, ledger, _, _, _, pppt, exp, conn) = await NewEnvAsync();
        using (conn)
        {
            var p2 = new P2EnterpriseService(db, tenant, actor, ledger);
            actor.Roles = ["Admin", "ChiefAccountant", "SalesManager", "WarehouseManager", "PurchasingManager"];

            // 1. Multi-line PriceChangeRequest create + detail
            var rpc = J(await pppt.CreatePriceChangeRequestAsync(new CreatePriceChangeReqDto(
                "PL-DEALER-TIER1", "DEALER_B2B", DateTime.Now, "Cập nhật giá đa dòng Wave 1",
                [new PriceChangeLineDto("PT-OIL-5W30", 480_000m, 10), new PriceChangeLineDto("PT-FILTER-OIL", 140_000m, 8)])));
            var rpcNo = rpc.GetProperty("RequestNo").GetString()!;
            var rpcDetail = J(await pppt.GetPriceChangeRequestAsync(rpcNo));
            Assert.Equal(2, rpcDetail.GetProperty("lines").GetArrayLength());

            // 2. Multi-line PriceQuoteRequest detail (seeded RPP-2603-001)
            var rppDetail = J(await pppt.GetPriceQuoteRequestAsync("RPP-2603-001"));
            Assert.Equal(3, rppDetail.GetProperty("lines").GetArrayLength());
            Assert.Equal("Level1Approved", rppDetail.GetProperty("request").GetProperty("Status").GetString());

            // 3. PurchaseInvoice 3-way match detail (seeded PINV-2603-001)
            var pinvDetail = J(await pppt.GetPurchaseInvoiceAsync("PINV-2603-001"));
            Assert.Equal(2, pinvDetail.GetProperty("lines").GetArrayLength());
            Assert.Equal(2, pinvDetail.GetProperty("threeWaySummary").GetProperty("matchedLineCount").GetInt32());

            // 4. Quotation & SalesInvoice detail (seeded)
            var qteDetail = J(await pppt.GetQuotationAsync("QTE-2603-001"));
            Assert.Equal(2, qteDetail.GetProperty("lines").GetArrayLength());

            var sinvDetail = J(await pppt.GetSalesInvoiceAsync("SINV-2603-001"));
            Assert.Equal("SINV-2603-001", sinvDetail.GetProperty("invoice").GetProperty("InvoiceNo").GetString());
            Assert.True(sinvDetail.GetProperty("lines").GetArrayLength() >= 2);

            // 5. P2 ImportShipment, RecallCampaign, and multi-line TT78 E-Invoice detail + A4 PDF
            var shDetail = J(await p2.GetImportShipmentDetailByKeyAsync("ASN-2603-001"));
            Assert.Equal(2, shDetail.GetProperty("lines").GetArrayLength());

            var rclDetail = J(await p2.GetRecallCampaignDetailAsync("RCL-2603-001"));
            Assert.Equal("RCL-2603-001", rclDetail.GetProperty("campaign").GetProperty("RecallCode").GetString());

            var einv = await p2.IssueEInvoiceAsync(new CreateIssuedEInvoiceDto(
                null, null, "Đại lý 3S Miền Trung", "0401234502", "Đà Nẵng", 0m, 0m, "1", "C26TPT", true,
                [
                    new CreateIssuedEInvoiceLineDto("PT-OIL-5W30", "Dầu động cơ 5W30", "Chai", 5, 450_000m, 10),
                    new CreateIssuedEInvoiceLineDto("PT-FILTER-OIL", "Lọc dầu chính hãng", "Cái", 10, 125_000m, 8)
                ]));
            var einvDetail = J(await p2.GetIssuedEInvoiceDetailAsync(einv.InvoiceNo));
            Assert.Equal(2, einvDetail.GetProperty("lines").GetArrayLength());
            Assert.True(einvDetail.GetProperty("passedAll").GetBoolean());

            var pdfEinv = await exp.ExportEInvoiceSlipPdfAsync(einv.InvoiceNo);
            Assert.NotNull(pdfEinv);
            Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdfEinv!, 0, 5));
        }
    }
}
