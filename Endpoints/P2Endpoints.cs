using MiniParts.Data;
using MiniParts.Services;

namespace MiniParts.Endpoints;

public static class P2Endpoints
{
    private static IResult HandleErr(Exception ex) => ex switch
    {
        UnauthorizedAccessException => Results.Json(new { error = ex.Message }, statusCode: 403),
        InvalidOperationException => Results.BadRequest(new { error = ex.Message }),
        _ => Results.Problem(ex.Message)
    };

    public static void MapP2Endpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/p2").RequireAuthorization();

        // ===== 1. IMPORT SHIPMENT (ASN) & LANDED COST =====
        g.MapGet("/import-shipments", async (IP2EnterpriseService svc, string? status) =>
            Results.Ok(await svc.ListImportShipmentsAsync(status)));

        g.MapGet("/import-shipments/{id:long}", async (long id, IP2EnterpriseService svc) =>
        {
            var r = await svc.GetImportShipmentAsync(id);
            return r is null ? Results.NotFound(new { error = $"Không tìm thấy lô nhập khẩu ID {id}." }) : Results.Ok(r);
        });

        g.MapPost("/import-shipments", async (CreateImportShipmentDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Tạo lô nhập khẩu / ASN", "PurchasingManager", "WarehouseManager", "Staff");
                return Results.Ok(await svc.CreateImportShipmentAsync(dto));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPut("/import-shipments/{id:long}/status", async (long id, UpdateImportShipmentStatusDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Cập nhật trạng thái lô nhập khẩu", "PurchasingManager", "WarehouseManager", "Staff");
                return Results.Ok(await svc.UpdateImportShipmentStatusAsync(id, dto));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/import-shipments/{id:long}/allocate-landed-cost", async (long id, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Phân bổ chi phí nhập khẩu (Landed Cost)", "PurchasingManager", "ChiefAccountant", "WarehouseManager");
                return Results.Ok(await svc.AllocateLandedCostAsync(id));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 2. SMART WAREHOUSE (PUTAWAY, WAVE PICK FEFO, SCAN, POD) =====
        g.MapGet("/warehouse/suggest-putaway", async (long warehouseId, long partId, int qty, IP2EnterpriseService svc) =>
        {
            try { return Results.Ok(await svc.SuggestPutawayBinsAsync(warehouseId, partId, qty)); }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapGet("/wave-picks", async (IP2EnterpriseService svc, string? status, long? warehouseId) =>
            Results.Ok(await svc.ListWavePicksAsync(status, warehouseId)));

        g.MapGet("/wave-picks/{id:long}", async (long id, IP2EnterpriseService svc) =>
        {
            var r = await svc.GetWavePickAsync(id);
            return r is null ? Results.NotFound(new { error = $"Không tìm thấy phiếu lấy hàng gộp ID {id}." }) : Results.Ok(r);
        });

        g.MapPost("/wave-picks", async (CreateWavePickDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Tạo đợt lấy hàng gộp (Wave Pick)", "WarehouseManager", "Staff");
                return Results.Ok(await svc.CreateWavePickAsync(dto.WarehouseId, dto.AssignedPicker, dto.Lines));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/wave-picks/lines/{lineId:long}/scan", async (long lineId, ScanPickLineDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Quét mã vạch lấy hàng", "WarehouseManager", "Staff");
                return Results.Ok(await svc.ScanPickLineAsync(lineId, dto.Barcode, dto.Qty));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/wave-picks/{id:long}/confirm-pod", async (long id, ConfirmPodDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Xác nhận POD giao hàng", "WarehouseManager", "Staff");
                return Results.Ok(await svc.ConfirmPodAsync(id, dto.SignedBy, dto.Notes));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 3. KIT / BOM (BỘ PHỤ TÙNG BẢO DƯỠNG ĐỊNH KỲ) =====
        g.MapGet("/kit-boms", async (IP2EnterpriseService svc, long? kitPartId) =>
            Results.Ok(await svc.ListPartKitBomsAsync(kitPartId)));

        g.MapPost("/kit-boms", async (CreatePartKitBomDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Cấu hình bộ phụ tùng (Kit/BOM)", "WarehouseManager", "PurchasingManager");
                return Results.Ok(await svc.CreatePartKitBomAsync(dto));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapDelete("/kit-boms/{id:long}", async (long id, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Xóa định mức bộ phụ tùng (Kit/BOM)", "WarehouseManager", "PurchasingManager");
                return await svc.DeletePartKitBomAsync(id)
                    ? Results.Ok(new { deleted = true })
                    : Results.NotFound(new { error = $"Không tìm thấy định mức Kit/BOM ID {id}." });
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/kit-boms/bundle", async (KitBundleRequestDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Đóng gói bộ phụ tùng (Bundle Kit)", "WarehouseManager", "Staff");
                return Results.Ok(await svc.BundleKitAsync(dto.KitPartId, dto.WarehouseId, dto.Qty));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/kit-boms/unbundle", async (KitBundleRequestDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Tách bộ phụ tùng (Unbundle Kit)", "WarehouseManager", "Staff");
                return Results.Ok(await svc.UnbundleKitAsync(dto.KitPartId, dto.WarehouseId, dto.Qty));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 4. QUALITY CLAIM, RECALL CAMPAIGN & EXPIRY GUARD =====
        g.MapGet("/quality-claims", async (IP2EnterpriseService svc, string? status) =>
            Results.Ok(await svc.ListQualityClaimsAsync(status)));

        g.MapPost("/quality-claims", async (CreateQualityClaimDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Lập khiếu nại chất lượng phụ tùng", "WarehouseManager", "PurchasingManager", "SalesManager", "Staff");
                return Results.Ok(await svc.CreateQualityClaimAsync(dto));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/quality-claims/{id:long}/transition", async (long id, TransitionQualityClaimDto dto, IP2EnterpriseService svc) =>
        {
            try { return Results.Ok(await svc.TransitionQualityClaimAsync(id, dto)); }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapDelete("/quality-claims/{id:long}", async (long id, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Xóa phiếu khiếu nại chất lượng", "PurchasingManager", "WarehouseManager");
                return await svc.DeleteQualityClaimAsync(id)
                    ? Results.Ok(new { deleted = true })
                    : Results.NotFound(new { error = $"Không tìm thấy phiếu khiếu nại ID {id}." });
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapGet("/recall-campaigns", async (IP2EnterpriseService svc, string? status) =>
            Results.Ok(await svc.ListRecallCampaignsAsync(status)));

        g.MapPost("/recall-campaigns", async (CreateRecallCampaignDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Tạo chiến dịch thu hồi theo lô", "WarehouseManager", "PurchasingManager");
                return Results.Ok(await svc.CreateRecallCampaignAsync(dto));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/recall-campaigns/{id:long}/quarantine", async (long id, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Cách ly tồn kho thu hồi theo lô", "WarehouseManager", "PurchasingManager");
                return Results.Ok(await svc.QuarantineAffectedStockAsync(id));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapGet("/expiry/check", async (long partId, string lotNumber, IP2EnterpriseService svc) =>
        {
            try { return Results.Ok(await svc.CheckExpiryBlockedAsync(partId, lotNumber)); }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 5. FITMENT CRUD & VIN / OEM / AFTERMARKET SEARCH =====
        g.MapGet("/fitments", async (IP2EnterpriseService svc, string? partSku, long? vehicleModelId) =>
            Results.Ok(await svc.ListFitmentsAsync(partSku, vehicleModelId)));

        g.MapPost("/fitments", async (P2UpsertFitmentDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Cập nhật tương thích dòng xe (Fitment)", "WarehouseManager", "PurchasingManager", "SalesManager");
                return Results.Ok(await svc.UpsertFitmentAsync(dto));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapDelete("/fitments/{id:long}", async (long id, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Xóa tương thích dòng xe (Fitment)", "WarehouseManager", "PurchasingManager", "SalesManager");
                return await svc.DeleteFitmentAsync(id)
                    ? Results.Ok(new { deleted = true })
                    : Results.NotFound(new { error = $"Không tìm thấy bản ghi Fitment ID {id}." });
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapGet("/search/vin-oem", async (string q, IP2EnterpriseService svc) =>
        {
            try { return Results.Ok(await svc.SearchByVinOrOemAsync(q)); }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 6. ISSUED TT78 E-INVOICE (DB-PERSISTED) =====
        g.MapGet("/einvoices", async (IP2EnterpriseService svc, string? status) =>
            Results.Ok(await svc.ListIssuedEInvoicesAsync(status)));

        g.MapPost("/einvoices", async (CreateIssuedEInvoiceDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Phát hành hóa đơn điện tử TT78", "ChiefAccountant", "SalesManager");
                return Results.Ok(await svc.IssueEInvoiceAsync(dto));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/einvoices/{id:long}/cancel", async (long id, IP2EnterpriseService svc, IActorContext actor, string? reason) =>
        {
            try
            {
                actor.EnsureRole("Hủy hóa đơn điện tử TT78", "ChiefAccountant");
                return Results.Ok(await svc.CancelIssuedEInvoiceAsync(id, reason));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 7. FRONTEND COMPATIBILITY ALIASES (ZERO 404s FROM P2EnterprisePages.jsx) =====
        g.MapPost("/import-shipments/{id:long}/status", async (long id, UpdateImportShipmentStatusDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Cập nhật trạng thái lô nhập khẩu", "PurchasingManager", "WarehouseManager", "Staff");
                return Results.Ok(await svc.UpdateImportShipmentStatusAsync(id, dto));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapGet("/asns", async (IP2EnterpriseService svc, string? status) =>
            Results.Ok(await svc.ListImportShipmentsAsync(status)));

        g.MapPost("/asns", async (CreateImportShipmentDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Tạo thông báo giao hàng trước (ASN)", "PurchasingManager", "WarehouseManager", "Staff");
                return Results.Ok(await svc.CreateImportShipmentAsync(dto));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/asns/{id:long}/receive", async (long id, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Xác nhận nhận hàng lô nhập khẩu", "WarehouseManager", "Staff");
                return Results.Ok(await svc.UpdateImportShipmentStatusAsync(id, new UpdateImportShipmentStatusDto("Received", DateTime.UtcNow, null)));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapGet("/landed-costs", async (IP2EnterpriseService svc, string? status) =>
            Results.Ok(await svc.ListImportShipmentsAsync(status)));

        g.MapPost("/landed-costs/{id:long}/allocate", async (long id, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Phân bổ chi phí nhập khẩu vào giá vốn", "PurchasingManager", "ChiefAccountant", "WarehouseManager");
                return Results.Ok(await svc.AllocateLandedCostAsync(id));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapGet("/putaway-suggestions", async (IP2EnterpriseService svc, long? warehouseId, long? partId, int? qty) =>
        {
            try
            {
                var whId = warehouseId ?? 1;
                var pId = partId ?? 1;
                return Results.Ok(await svc.SuggestPutawayBinsAsync(whId, pId, qty ?? 10));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/wave-picks/{id:long}/pod", async (long id, ConfirmPodDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Xác nhận đã giao hàng (POD)", "WarehouseManager", "Staff");
                return Results.Ok(await svc.ConfirmPodAsync(id, dto.SignedBy, dto.Notes));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapGet("/kits", async (IP2EnterpriseService svc, long? kitPartId) =>
            Results.Ok(await svc.ListPartKitBomsAsync(kitPartId)));

        g.MapPost("/kits", async (CreatePartKitBomDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Cấu hình bộ phụ tùng định kỳ", "WarehouseManager", "PurchasingManager");
                return Results.Ok(await svc.CreatePartKitBomAsync(dto));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapGet("/vin-lookup", async (string? vin, string? q, IP2EnterpriseService svc) =>
        {
            try { return Results.Ok(await svc.SearchByVinOrOemAsync(vin ?? q ?? "")); }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapGet("/recalls", async (IP2EnterpriseService svc, string? status) =>
            Results.Ok(await svc.ListRecallCampaignsAsync(status)));

        g.MapPost("/recalls", async (CreateRecallCampaignDto dto, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Tạo chiến dịch thu hồi phụ tùng lỗi", "WarehouseManager", "PurchasingManager");
                return Results.Ok(await svc.CreateRecallCampaignAsync(dto));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/recalls/{id:long}/quarantine", async (long id, IP2EnterpriseService svc, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Cách ly tồn kho thu hồi theo lô", "WarehouseManager", "PurchasingManager");
                return Results.Ok(await svc.QuarantineAffectedStockAsync(id));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/quality-claims/{id:long}/resolve", async (long id, TransitionQualityClaimDto dto, IP2EnterpriseService svc) =>
        {
            try { return Results.Ok(await svc.TransitionQualityClaimAsync(id, dto)); }
            catch (Exception ex) { return HandleErr(ex); }
        });
    }
}
