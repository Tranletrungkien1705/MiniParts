using MiniParts.Services;

namespace MiniParts.Endpoints;

public static class Wave2Endpoints
{
    public static void MapWave2Endpoints(this IEndpointRouteBuilder app)
    {
        // Extended Masters
        app.MapGet("/api/v1/master/price-lists", async (IWave2SupplyService w2, string? q) => Results.Ok(await w2.ListPriceListsAsync(q))).RequireAuthorization();
        app.MapPost("/api/v1/master/price-lists", async (UpsertPriceListDto dto, IWave2SupplyService w2) =>
        {
            try { return Results.Ok(await w2.UpsertPriceListAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapPost("/api/v1/master/price-list-items", async (UpsertPriceListItemDto dto, IWave2SupplyService w2) =>
        {
            try { return Results.Ok(await w2.UpsertPriceListItemAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapDelete("/api/v1/master/price-lists/{id:long}", async (long id, IWave2SupplyService w2) =>
            await w2.DeletePriceListAsync(id) ? Results.Ok(new { deleted = true }) : Results.NotFound()).RequireAuthorization();

        app.MapGet("/api/v1/master/fitment-supersession", async (IWave2SupplyService w2, string? q) => Results.Ok(await w2.ListFitmentAndSupersessionAsync(q))).RequireAuthorization();
        app.MapPost("/api/v1/master/vehicle-models", async (UpsertVehicleModelDto dto, IWave2SupplyService w2) =>
        {
            try { return Results.Ok(await w2.UpsertVehicleModelAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapPost("/api/v1/master/fitments", async (UpsertFitmentDto dto, IWave2SupplyService w2) =>
        {
            try { return Results.Ok(await w2.UpsertFitmentAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapPost("/api/v1/master/supersessions", async (UpsertSupersessionDto dto, IWave2SupplyService w2) =>
        {
            try { return Results.Ok(await w2.UpsertSupersessionAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapGet("/api/v1/supersession/trace/{sku}", async (string sku, IWave2SupplyService w2) =>
            Results.Ok(await w2.TraceSupersessionChainAsync(sku))).RequireAuthorization();

        app.MapGet("/api/v1/master/reference-config", async (IWave2SupplyService w2) => Results.Ok(await w2.ListReferenceConfigAsync())).RequireAuthorization();
        app.MapPost("/api/v1/master/units", async (UpsertUnitDto dto, IWave2SupplyService w2) =>
        {
            try { return Results.Ok(await w2.UpsertUnitAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapPost("/api/v1/master/reasons", async (UpsertReasonDto dto, IWave2SupplyService w2) =>
        {
            try { return Results.Ok(await w2.UpsertReasonAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapPost("/api/v1/master/carriers", async (UpsertCarrierDto dto, IWave2SupplyService w2) =>
        {
            try { return Results.Ok(await w2.UpsertCarrierAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();

        // Bin & Lot Inventory
        app.MapGet("/api/v1/inventory/bin-lots", async (IWave2SupplyService w2, string? warehouseCode, string? condition, string? q) =>
            Results.Ok(await w2.ListBinLotInventoryAsync(warehouseCode, condition, q))).RequireAuthorization();
        app.MapPost("/api/v1/inventory/bin-transfer", async (BinTransferDto dto, IWave2SupplyService w2) =>
        {
            try { return Results.Ok(await w2.ExecuteBinTransferAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapPost("/api/v1/inventory/lots/{lotId:long}/recharge", async (long lotId, IWave2SupplyService w2) =>
        {
            var r = await w2.RechargeBatteryLotAsync(lotId);
            return r is null ? Results.NotFound() : Results.Ok(r);
        }).RequireAuthorization();

        // ABC-XYZ + PR Lifecycle
        app.MapPost("/api/v1/replenishment/recalculate", async (IWave2SupplyService w2, int? windowDays, decimal? zScore) =>
            Results.Ok(await w2.RecalculateAbcXyzRopAsync(windowDays ?? 90, zScore ?? 1.65m))).RequireAuthorization();
        app.MapGet("/api/v1/purchase-reqs", async (IWave2SupplyService w2, string? status) =>
            Results.Ok(await w2.ListPurchaseRequisitionsAsync(status))).RequireAuthorization();
        app.MapPost("/api/v1/purchase-reqs/from-rop", async (IWave2SupplyService w2, string? supplierCode, string? requestedBy) =>
        {
            try { return Results.Ok(await w2.CreatePrFromRopAsync(supplierCode, requestedBy)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapPost("/api/v1/purchase-reqs/{prNo}/approve", async (string prNo, IWave2SupplyService w2, string? approvedBy) =>
        {
            try
            {
                var r = await w2.ApprovePurchaseRequisitionAsync(prNo, approvedBy);
                return r is null ? Results.NotFound(new { prNo }) : Results.Ok(r);
            }
            catch (UnauthorizedAccessException ex) { return Results.Json(new { error = ex.Message }, statusCode: 403); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapPost("/api/v1/purchase-reqs/{prNo}/convert-to-po", async (string prNo, IWave2SupplyService w2) =>
        {
            try
            {
                var r = await w2.ConvertPrToPoAsync(prNo);
                return r is null ? Results.NotFound(new { prNo }) : Results.Ok(r);
            }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();

        // GRN + IQC + Putaway + 3-Way Match
        app.MapGet("/api/v1/grn", async (IWave2SupplyService w2, string? status) =>
            Results.Ok(await w2.ListGrnsAsync(status))).RequireAuthorization();
        app.MapGet("/api/v1/grn/{grnNo}", async (string grnNo, IWave2SupplyService w2) =>
        {
            var r = await w2.GetGrnAsync(grnNo);
            return r is null ? Results.NotFound(new { grnNo }) : Results.Ok(r);
        }).RequireAuthorization();
        app.MapPost("/api/v1/grn", async (CreateGrnFromPoDto dto, IWave2SupplyService w2) =>
        {
            try { return Results.Ok(await w2.CreateGrnFromPoAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapPost("/api/v1/grn/{grnNo}/iqc", async (string grnNo, IqcInspectDto dto, IWave2SupplyService w2) =>
        {
            try
            {
                var r = await w2.InspectGrnIqcAsync(grnNo, dto);
                return r is null ? Results.NotFound(new { grnNo }) : Results.Ok(r);
            }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapPost("/api/v1/grn/{grnNo}/putaway", async (string grnNo, IWave2SupplyService w2) =>
        {
            try
            {
                var r = await w2.PostPutawayGrnAsync(grnNo);
                return r is null ? Results.NotFound(new { grnNo }) : Results.Ok(r);
            }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapPost("/api/v1/grn/{grnNo}/three-way-match", async (string grnNo, ThreeWayMatchDto dto, IWave2SupplyService w2) =>
        {
            try
            {
                var r = await w2.VerifyThreeWayMatchAsync(grnNo, dto);
                return r is null ? Results.NotFound(new { grnNo }) : Results.Ok(r);
            }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();

        // Core Return
        app.MapGet("/api/v1/core-returns", async (IWave2SupplyService w2, string? status) =>
            Results.Ok(await w2.ListCoreReturnsAsync(status))).RequireAuthorization();
        app.MapPost("/api/v1/core-returns", async (AddCoreReturnDto dto, IWave2SupplyService w2) =>
        {
            try { return Results.Ok(await w2.AddCoreReturnAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapPost("/api/v1/core-returns/{coreNo}/transition", async (string coreNo, TransitionCoreDto dto, IWave2SupplyService w2) =>
        {
            try
            {
                var r = await w2.TransitionCoreReturnAsync(coreNo, dto);
                return r is null ? Results.NotFound(new { coreNo }) : Results.Ok(r);
            }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();

        // B2B Credit Override + RMA + TT78 XML
        app.MapPost("/api/orders/{orderNo}/override-credit", async (string orderNo, OverrideCreditDto dto, IWave2SupplyService w2) =>
        {
            try
            {
                var r = await w2.OverrideOrderCreditAsync(orderNo, dto);
                return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r);
            }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapGet("/api/v1/sales-returns", async (IWave2SupplyService w2, string? status) =>
            Results.Ok(await w2.ListSalesReturnsAsync(status))).RequireAuthorization();
        app.MapPost("/api/v1/sales-returns", async (CreateSalesReturnDto dto, IWave2SupplyService w2) =>
        {
            try { return Results.Ok(await w2.CreateSalesReturnAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapPost("/api/v1/sales-returns/{rmaNo}/{action}", async (string rmaNo, string action, IWave2SupplyService w2) =>
        {
            try
            {
                var r = await w2.ProcessSalesReturnAsync(rmaNo, action);
                return r is null ? Results.NotFound(new { rmaNo }) : Results.Ok(r);
            }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();
        app.MapGet("/api/v1/invoices/tt78/{docType}/{docNo}/xml", async (string docType, string docNo, IWave2SupplyService w2) =>
        {
            var r = await w2.PreviewTt78XmlAsync(docType, docNo);
            return r is null ? Results.NotFound(new { docType, docNo }) : Results.Ok(r);
        }).RequireAuthorization();
        app.MapGet("/api/wave2/tt78/invoices", async (IWave2SupplyService w2, string? status, int? take) =>
            Results.Ok(await w2.ListIssuedTt78InvoicesAsync(status, take ?? 100))).RequireAuthorization();
        app.MapPost("/api/wave2/tt78/issue", async (IssueTt78InvoiceDto dto, IWave2SupplyService w2) =>
        {
            try { return Results.Ok(await w2.IssueTt78InvoiceAsync(dto)); }
            catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
        }).RequireAuthorization();

        // Extended BI Reports
        app.MapGet("/api/v1/reports/abc-xyz", async (IWave2SupplyService w2, string? warehouse) =>
            Results.Ok(await w2.ReportAbcXyzMatrixAsync(warehouse))).RequireAuthorization();
        app.MapGet("/api/v1/reports/fillrate-backorder", async (IWave2SupplyService w2) =>
            Results.Ok(await w2.ReportFillRateBackorderAsync())).RequireAuthorization();
        app.MapGet("/api/v1/reports/nxt-tt200", async (IWave2SupplyService w2, string? warehouse, int? days) =>
            Results.Ok(await w2.ReportNxtTt200Async(warehouse, days ?? 30))).RequireAuthorization();
        app.MapGet("/api/v1/reports/b2b-ar", async (IWave2SupplyService w2) =>
            Results.Ok(await w2.ReportB2BRevenueArAsync())).RequireAuthorization();
        app.MapGet("/api/v1/reports/vendor-workshop", async (IWave2SupplyService w2) =>
            Results.Ok(await w2.ReportVendorWorkshopAsync())).RequireAuthorization();
    }
}
