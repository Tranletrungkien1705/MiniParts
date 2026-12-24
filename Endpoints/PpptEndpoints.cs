using MiniParts.Data;
using MiniParts.Models;
using MiniParts.Services;

namespace MiniParts.Endpoints;

public static class PpptEndpoints
{
    private static IResult HandleErr(Exception ex) => ex switch
    {
        UnauthorizedAccessException => Results.Json(new { error = ex.Message }, statusCode: 403),
        InvalidOperationException => Results.BadRequest(new { error = ex.Message }),
        NullReferenceException or ArgumentNullException or Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException => throw ex, // RequiredFields và middleware 409 xử lý
        _ => Results.Problem(ex.Message)
    };

    public static void MapPpptEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/v1/pppt").RequireAuthorization();

        // ===== MASTER DATA PPPT =====
        g.MapGet("/masters", async (IPpptService svc) => Results.Ok(await svc.ListPpptMastersAsync()));

        g.MapGet("/user-warehouses", async (IPpptService svc, string? email, string? warehouse) =>
            Results.Ok(await svc.ListUserWarehouseScopesAsync(email, warehouse)));
        g.MapPost("/user-warehouses", async (UpsertUserWarehouseScopeDto dto, IPpptService svc, IActorContext actor) =>
        {
            try { actor.EnsureRole("Phân quyền kho cho người dùng", "WarehouseManager"); return Results.Ok(await svc.UpsertUserWarehouseScopeAsync(dto)); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapDelete("/user-warehouses/{id:long}", async (long id, IPpptService svc, IActorContext actor) =>
        {
            try { actor.EnsureRole("Phân quyền kho cho người dùng", "WarehouseManager"); return await svc.DeleteUserWarehouseScopeAsync(id) ? Results.Ok(new { ok = true }) : Results.NotFound(); }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/masters/inventory-types", async (UpsertMasterCodeDto dto, IPpptService svc) => Results.Ok(await svc.UpsertInventoryTypeAsync(dto)));
        g.MapPost("/masters/inventory-levels", async (UpsertMasterCodeDto dto, IPpptService svc) => Results.Ok(await svc.UpsertInventoryLevelTypeAsync(dto)));
        g.MapPost("/masters/channels", async (UpsertMasterCodeDto dto, IPpptService svc) => Results.Ok(await svc.UpsertSalesChannelAsync(dto)));
        g.MapPost("/masters/stock-out-types", async (UpsertMasterCodeDto dto, IPpptService svc) => Results.Ok(await svc.UpsertStockOutOrderTypeAsync(dto)));
        g.MapPost("/masters/ship-methods", async (CarrierMaster dto, IPpptService svc) => Results.Ok(await svc.UpsertShipMethodAsync(dto)));
        g.MapPost("/masters/org-certs", async (UpsertOrgDigitalCertDto dto, IPpptService svc) =>
        {
            try { return Results.Ok(await svc.UpsertOrgDigitalCertAsync(dto)); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapGet("/masters/einvoice-config", async (IPpptService svc) => Results.Ok(await svc.GetEInvoiceConfigAsync()));
        g.MapPost("/masters/einvoice-config", async (UpsertEInvoiceConfigDto dto, IPpptService svc) =>
        {
            try { return Results.Ok(await svc.UpsertEInvoiceConfigAsync(dto)); }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 1. ReqChangePrdPrice (Đề nghị đổi giá bán) =====
        g.MapGet("/price-change-requests", async (IPpptService svc, string? status) =>
            Results.Ok(await svc.ListPriceChangeRequestsAsync(status)));
        g.MapGet("/price-change-requests/{key}", async (string key, IPpptService svc) =>
        {
            var r = await svc.GetPriceChangeRequestAsync(key);
            return r is null ? Results.NotFound(new { error = $"Không tìm thấy đề nghị đổi giá '{key}'." }) : Results.Ok(r);
        });
        g.MapPost("/price-change-requests", async (CreatePriceChangeReqDto dto, IPpptService svc) =>
        {
            try { return Results.Ok(await svc.CreatePriceChangeRequestAsync(dto)); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapPost("/price-change-requests/{requestNo}/submit", async (string requestNo, IPpptService svc) =>
        {
            try { var r = await svc.SubmitPriceChangeRequestAsync(requestNo); return r is null ? Results.NotFound() : Results.Ok(r); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapPost("/price-change-requests/{requestNo}/approve", async (string requestNo, ApproveSimpleDto? dto, IPpptService svc) =>
        {
            try { var r = await svc.ApprovePriceChangeRequestAsync(requestNo, dto?.Approve ?? true, dto?.RejectReason); return r is null ? Results.NotFound() : Results.Ok(r); }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 2. ReqPrdPrice (Đề nghị cung cấp giá - Duyệt 2 cấp) =====
        g.MapGet("/price-quote-requests", async (IPpptService svc, string? status) =>
            Results.Ok(await svc.ListPriceQuoteRequestsAsync(status)));
        g.MapGet("/price-quote-requests/{key}", async (string key, IPpptService svc) =>
        {
            var r = await svc.GetPriceQuoteRequestAsync(key);
            return r is null ? Results.NotFound(new { error = $"Không tìm thấy đề nghị cung cấp giá '{key}'." }) : Results.Ok(r);
        });
        g.MapPost("/price-quote-requests", async (CreatePriceQuoteReqDto dto, IPpptService svc) =>
        {
            try { return Results.Ok(await svc.CreatePriceQuoteRequestAsync(dto)); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapPost("/price-quote-requests/{requestNo}/submit", async (string requestNo, IPpptService svc) =>
        {
            try { var r = await svc.SubmitPriceQuoteRequestAsync(requestNo); return r is null ? Results.NotFound() : Results.Ok(r); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapPost("/price-quote-requests/{requestNo}/approve-l1", async (string requestNo, ApprovePriceQuoteDto? dto, IPpptService svc) =>
        {
            try { var r = await svc.ApprovePriceQuoteLevel1Async(requestNo, dto ?? new ApprovePriceQuoteDto()); return r is null ? Results.NotFound() : Results.Ok(r); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapPost("/price-quote-requests/{requestNo}/approve-l2", async (string requestNo, ApprovePriceQuoteDto? dto, IPpptService svc) =>
        {
            try { var r = await svc.ApprovePriceQuoteLevel2Async(requestNo, dto ?? new ApprovePriceQuoteDto()); return r is null ? Results.NotFound() : Results.Ok(r); }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 3. InvStockOutOrder (Yêu cầu xuất kho) =====
        g.MapGet("/stock-out-orders", async (IPpptService svc, string? status, string? warehouse) =>
            Results.Ok(await svc.ListStockOutOrdersAsync(status, warehouse)));
        g.MapGet("/stock-out-orders/{orderNo}", async (string orderNo, IPpptService svc) =>
        {
            var r = await svc.GetStockOutOrderAsync(orderNo);
            return r is null ? Results.NotFound() : Results.Ok(r);
        });
        g.MapPost("/stock-out-orders", async (CreateStockOutOrderDto dto, IPpptService svc) =>
        {
            try { return Results.Ok(await svc.CreateStockOutOrderAsync(dto)); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapPost("/stock-out-orders/{orderNo}/approve", async (string orderNo, IPpptService svc) =>
        {
            try { var r = await svc.ApproveStockOutOrderAsync(orderNo); return r is null ? Results.NotFound() : Results.Ok(r); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapPost("/stock-out-orders/{orderNo}/issue", async (string orderNo, IPpptService svc) =>
        {
            try { var r = await svc.IssueStockOutOrderAsync(orderNo); return r is null ? Results.NotFound() : Results.Ok(r); }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 4. ShpShippingNote (Phiếu vận chuyển + POD) =====
        g.MapGet("/shipping-notes", async (IPpptService svc, string? status) =>
            Results.Ok(await svc.ListShippingNotesAsync(status)));
        g.MapGet("/shipping-notes/{noteNo}", async (string noteNo, IPpptService svc) =>
        {
            var r = await svc.GetShippingNoteAsync(noteNo);
            return r is null ? Results.NotFound() : Results.Ok(r);
        });
        g.MapPost("/shipping-notes", async (CreateShippingNoteDto dto, IPpptService svc) =>
        {
            try { return Results.Ok(await svc.CreateShippingNoteAsync(dto)); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapPost("/shipping-notes/{noteNo}/dispatch", async (string noteNo, IPpptService svc) =>
        {
            try { var r = await svc.DispatchShippingNoteAsync(noteNo); return r is null ? Results.NotFound() : Results.Ok(r); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapPost("/shipping-notes/{noteNo}/deliver", async (string noteNo, DeliverShippingNoteDto dto, IPpptService svc) =>
        {
            try { var r = await svc.DeliverShippingNoteAsync(noteNo, dto); return r is null ? Results.NotFound() : Results.Ok(r); }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 5. PurInvoiceDocument (Hóa đơn mua hàng + đối khớp 3 bên theo dòng + AP 331) =====
        g.MapGet("/purchase-invoices", async (IPpptService svc, string? status) =>
            Results.Ok(await svc.ListPurchaseInvoicesAsync(status)));
        g.MapGet("/purchase-invoices/{docNo}", async (string docNo, IPpptService svc) =>
        {
            var r = await svc.GetPurchaseInvoiceAsync(docNo);
            return r is null ? Results.NotFound() : Results.Ok(r);
        });
        g.MapPost("/purchase-invoices", async (CreatePurchaseInvoiceDocDto dto, IPpptService svc) =>
        {
            try { return Results.Ok(await svc.CreatePurchaseInvoiceAsync(dto)); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapPost("/purchase-invoices/{docNo}/post-ap", async (string docNo, IPpptService svc) =>
        {
            try { var r = await svc.PostPurchaseInvoiceApAsync(docNo); return r is null ? Results.NotFound() : Results.Ok(r); }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 6. Báo giá B2B (Quotation -> Order) =====
        g.MapGet("/quotations", async (IPpptService svc, string? status) =>
            Results.Ok(await svc.ListQuotationsAsync(status)));
        g.MapGet("/quotations/{key}", async (string key, IPpptService svc) =>
        {
            var r = await svc.GetQuotationAsync(key);
            return r is null ? Results.NotFound(new { error = $"Không tìm thấy báo giá bán '{key}'." }) : Results.Ok(r);
        });
        g.MapPost("/quotations", async (CreateQuotationDto dto, IPpptService svc) =>
        {
            try { return Results.Ok(await svc.CreateQuotationAsync(dto)); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapPost("/quotations/{quoteNo}/convert", async (string quoteNo, IPpptService svc) =>
        {
            try { var r = await svc.ConvertQuotationToOrderAsync(quoteNo); return r is null ? Results.NotFound() : Results.Ok(r); }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 7. Công nợ AR thật (SalesInvoices + Receipts + CreditNotes) =====
        g.MapGet("/sales-invoices", async (IPpptService svc, string? dealerCode, string? status) =>
            Results.Ok(await svc.ListSalesInvoicesAsync(dealerCode, status)));
        g.MapGet("/sales-invoices/{key}", async (string key, IPpptService svc) =>
        {
            var r = await svc.GetSalesInvoiceAsync(key);
            return r is null ? Results.NotFound(new { error = $"Không tìm thấy hóa đơn bán hàng '{key}'." }) : Results.Ok(r);
        });
        g.MapPost("/dealer-receipts", async (RecordDealerReceiptDto dto, IPpptService svc) =>
        {
            try { return Results.Ok(await svc.RecordDealerPaymentAsync(dto)); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapGet("/credit-notes", async (IPpptService svc, string? dealerCode) =>
            Results.Ok(await svc.ListCreditNotesAsync(dealerCode)));

        // ===== 8. Kế toán kho (Khóa kỳ, NXT chốt kỳ, Nhật ký GL) =====
        g.MapGet("/accounting/periods", async (IPpptService svc) => Results.Ok(await svc.ListInventoryPeriodsAsync()));
        g.MapPost("/accounting/periods/close", async (ClosePeriodDto dto, IPpptService svc) =>
        {
            try { return Results.Ok(await svc.CloseInventoryPeriodAsync(dto.PeriodYm)); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapPost("/accounting/periods/reopen", async (ClosePeriodDto dto, IPpptService svc) =>
        {
            try { return Results.Ok(await svc.ReopenInventoryPeriodAsync(dto.PeriodYm)); }
            catch (Exception ex) { return HandleErr(ex); }
        });
        g.MapGet("/accounting/journals", async (IPpptService svc, string? periodYm, string? refType) =>
            Results.Ok(await svc.ListJournalEntriesAsync(periodYm, refType)));
        g.MapGet("/accounting/nxt-period", async (IPpptService svc, string? periodYm, string? warehouse) =>
            Results.Ok(await svc.ReportNxtByClosedPeriodAsync(string.IsNullOrWhiteSpace(periodYm) ? DateTime.Now.ToString("yyyy-MM") : periodYm, warehouse)));

        // ===== 9. 4 Báo cáo PPPT thật + OS&D Claims =====
        g.MapGet("/reports/distribution-bo", async (IPpptService svc, string? orderType, string? sku) =>
            Results.Ok(await svc.ReportDistributionBoAsync(orderType, sku)));
        g.MapGet("/reports/backorder-by-agent", async (IPpptService svc, string? dealerCode) =>
            Results.Ok(await svc.ReportBackorderByOrderAgentAsync(dealerCode)));
        g.MapGet("/reports/ability-supply-prd", async (IPpptService svc, string? supplierCode) =>
            Results.Ok(await svc.ReportAbilitySupplyPrdAsync(supplierCode)));
        g.MapGet("/reports/ord-order-so", async (IPpptService svc, DateTime? from, DateTime? to, string? supplierCode) =>
            Results.Ok(await svc.ReportOrdOrderSoAsync(from, to, supplierCode)));
        g.MapGet("/osd-claims", async (IPpptService svc, string? status) =>
            Results.Ok(await svc.ListOsdClaimsAsync(status)));
        g.MapPost("/osd-claims/{claimNo}/resolve", async (string claimNo, ResolveOsdDto dto, IPpptService svc) =>
        {
            try { var r = await svc.ResolveOsdClaimAsync(claimNo, dto.Status, dto.Note); return r is null ? Results.NotFound() : Results.Ok(r); }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 10. Job 4 khối DMSJob_SyncForInvPrdPrice =====
        g.MapGet("/jobs/price-sync", async (IPpptService svc) => Results.Ok(await svc.ListPriceSyncJobRunsAsync()));
        g.MapPost("/jobs/price-sync/run", async (RunPriceSyncJobDto? dto, IPpptService svc, CancellationToken ct) =>
            Results.Ok(await svc.RunPriceSyncJob4BlocksAsync(dto, ct)));

        // ===== P0.8: Dedicated Voucher PDF Slips =====
        app.MapGet("/api/v1/export/purchase-orders/{poNo}/slip.pdf", async (string poNo, IExportService exp, CancellationToken ct) =>
        {
            var bytes = await exp.ExportPoSlipPdfAsync(poNo, ct);
            return bytes is null ? Results.NotFound(new { poNo }) : Results.File(bytes, "application/pdf", $"phieu-po-{poNo}.pdf");
        }).RequireAuthorization();

        app.MapGet("/api/v1/export/grns/{grnNo}/slip.pdf", async (string grnNo, IExportService exp, CancellationToken ct) =>
        {
            var bytes = await exp.ExportGrnSlipPdfAsync(grnNo, ct);
            return bytes is null ? Results.NotFound(new { grnNo }) : Results.File(bytes, "application/pdf", $"phieu-grn-{grnNo}.pdf");
        }).RequireAuthorization();

        app.MapGet("/api/v1/export/workshop/{reqNo}/slip.pdf", async (string reqNo, IExportService exp, CancellationToken ct) =>
        {
            var bytes = await exp.ExportWorkshopSlipPdfAsync(reqNo, ct);
            return bytes is null ? Results.NotFound(new { reqNo }) : Results.File(bytes, "application/pdf", $"phieu-linh-xuong-{reqNo}.pdf");
        }).RequireAuthorization();

        app.MapGet("/api/v1/export/cycle-counts/{countNo}/slip.pdf", async (string countNo, IExportService exp, CancellationToken ct) =>
        {
            var bytes = await exp.ExportCycleCountSlipPdfAsync(countNo, ct);
            return bytes is null ? Results.NotFound(new { countNo }) : Results.File(bytes, "application/pdf", $"phieu-kiem-ke-{countNo}.pdf");
        }).RequireAuthorization();

        app.MapGet("/api/v1/export/stock-out-orders/{orderNo}/slip.pdf", async (string orderNo, IExportService exp, CancellationToken ct) =>
        {
            var bytes = await exp.ExportStockOutSlipPdfAsync(orderNo, ct);
            return bytes is null ? Results.NotFound(new { orderNo }) : Results.File(bytes, "application/pdf", $"phieu-xuat-kho-{orderNo}.pdf");
        }).RequireAuthorization();

        app.MapGet("/api/v1/export/shipping-notes/{noteNo}/slip.pdf", async (string noteNo, IExportService exp, CancellationToken ct) =>
        {
            var bytes = await exp.ExportShippingNoteSlipPdfAsync(noteNo, ct);
            return bytes is null ? Results.NotFound(new { noteNo }) : Results.File(bytes, "application/pdf", $"phieu-van-chuyen-{noteNo}.pdf");
        }).RequireAuthorization();

        app.MapGet("/api/v1/export/einvoices/{key}/slip.pdf", async (string key, IExportService exp, CancellationToken ct) =>
        {
            var bytes = await exp.ExportEInvoiceSlipPdfAsync(key, ct);
            return bytes is null ? Results.NotFound(new { key }) : Results.File(bytes, "application/pdf", $"hoa-don-dien-tu-{key}.pdf");
        }).RequireAuthorization();
    }
}

public sealed record ApproveSimpleDto(bool Approve = true, string? RejectReason = null);
public sealed record ResolveOsdDto(string Status, string? Note = null);
