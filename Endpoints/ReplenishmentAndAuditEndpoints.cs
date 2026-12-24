using System.Text.Json;
using MiniParts.Services;

namespace MiniParts.Endpoints;

public static class ReplenishmentAndAuditEndpoints
{
    private static async Task<(bool Ok, T? Value, string? Error)> ReadOptionalJsonAsync<T>(HttpRequest req)
    {
        if (req.ContentLength == 0) return (true, default, null);
        if (req.ContentLength is null && string.IsNullOrWhiteSpace(req.ContentType))
            return (true, default, null);

        req.EnableBuffering();
        using var reader = new StreamReader(req.Body, leaveOpen: true);
        var raw = await reader.ReadToEndAsync();
        if (string.IsNullOrWhiteSpace(raw)) return (true, default, null);

        try
        {
            var val = JsonSerializer.Deserialize<T>(raw, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            return (true, val, null);
        }
        catch (JsonException ex)
        {
            return (false, default, $"Dữ liệu JSON không hợp lệ: {ex.Message}");
        }
    }

    public static void MapReplenishmentAndAuditEndpoints(this IEndpointRouteBuilder app)
    {
        // ===== Auto-Replenishment & Reorder Rules =====
        app.MapGet("/api/v1/replenishment/suggestions", async (
            ISupplyChainService sc,
            string? warehouseCode,
            string? supplierCode,
            string? abcClass,
            string? q,
            bool? belowRopOnly) =>
            Results.Ok(await sc.GetReplenishmentSuggestionsAsync(warehouseCode, supplierCode, abcClass, q, belowRopOnly ?? true)))
            .RequireAuthorization();

        app.MapPost("/api/v1/replenishment/generate-po", async (HttpRequest req, ISupplyChainService sc) =>
        {
            var (ok, dto, err) = await ReadOptionalJsonAsync<GenerateReplenishmentPoDto>(req);
            if (!ok) return Results.BadRequest(new { error = err });
            try
            {
                return Results.Ok(await sc.GenerateReplenishmentPoAsync(dto));
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization();

        app.MapGet("/api/v1/reorder-points", async (
            ISupplyChainService sc,
            string? q,
            string? warehouseCode,
            string? abcClass) =>
            Results.Ok(await sc.ListReorderPointsAsync(q, warehouseCode, abcClass)))
            .RequireAuthorization();

        app.MapPut("/api/v1/reorder-points", async (UpdateReorderPointsBatchDto dto, ISupplyChainService sc) =>
        {
            try
            {
                return Results.Ok(await sc.UpdateReorderPointsAsync(dto));
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization();

        app.MapPost("/api/v1/reorder-points", async (UpdateReorderPointsBatchDto dto, ISupplyChainService sc) =>
        {
            try
            {
                return Results.Ok(await sc.UpdateReorderPointsAsync(dto));
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization();

        app.MapPut("/api/v1/reorder-points/{sku}", async (string sku, UpdateReorderPointItemDto dto, ISupplyChainService sc) =>
        {
            try
            {
                var item = dto with { Sku = sku };
                return Results.Ok(await sc.UpdateReorderPointsAsync(new UpdateReorderPointsBatchDto([item])));
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization();

        // ===== Cycle Count Sessions & Variance Reconciliation =====
        app.MapGet("/api/v1/cycle-counts/sessions", async (ISupplyChainService sc, string? status) =>
            Results.Ok(await sc.ListCycleCountsAsync(status)))
            .RequireAuthorization();

        app.MapGet("/api/v1/cycle-counts/sessions/{id}", async (string id, ISupplyChainService sc) =>
        {
            var resolved = await sc.ResolveCycleCountNoAsync(id);
            if (resolved is null) return Results.NotFound(new { id });
            var r = await sc.GetCycleCountAsync(resolved);
            return r is null ? Results.NotFound(new { id }) : Results.Ok(r);
        }).RequireAuthorization();

        app.MapPost("/api/v1/cycle-counts/sessions", async (CreateCycleCountDto dto, ISupplyChainService sc) =>
        {
            try
            {
                return Results.Ok(await sc.CreateCycleCountAsync(dto));
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization();

        app.MapPost("/api/v1/cycle-counts/{id}/submit-counts", async (string id, SubmitCycleCountDto dto, ISupplyChainService sc) =>
        {
            try
            {
                var resolved = await sc.ResolveCycleCountNoAsync(id);
                if (resolved is null) return Results.NotFound(new { id });
                var r = await sc.SubmitCycleCountAsync(resolved, dto);
                return r is null ? Results.NotFound(new { id }) : Results.Ok(r);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization();

        app.MapPost("/api/v1/cycle-counts/{id}/post-variance", async (string id, HttpRequest req, ISupplyChainService sc) =>
        {
            var (ok, dto, err) = await ReadOptionalJsonAsync<ApproveCycleCountDto>(req);
            if (!ok) return Results.BadRequest(new { error = err });
            try
            {
                var resolved = await sc.ResolveCycleCountNoAsync(id);
                if (resolved is null) return Results.NotFound(new { id });
                var r = await sc.ApproveCycleCountAsync(resolved, dto ?? new ApproveCycleCountDto(Approve: true));
                return r is null ? Results.NotFound(new { id }) : Results.Ok(r);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Results.Json(new { error = ex.Message }, statusCode: 403);
            }
        }).RequireAuthorization();

        // ===== Entity Audit Trail & Field-Level Diff =====
        app.MapGet("/api/v1/audit-trail", async (
            IAuditTrailService audit,
            string? entityType,
            string? entityId,
            string? action,
            string? q,
            int? page,
            int? pageSize,
            CancellationToken ct) =>
            Results.Ok(await audit.QueryAuditTrailAsync(entityType, entityId, action, q, page ?? 1, pageSize ?? 50, ct)))
            .RequireAuthorization();

        app.MapGet("/api/v1/audit-trail/{entryId:long}/diff", async (
            long entryId,
            IAuditTrailService audit,
            CancellationToken ct) =>
        {
            var r = await audit.GetAuditDiffAsync(entryId, ct);
            return r is null ? Results.NotFound(new { entryId, error = "Không tìm thấy bản ghi nhật ký kiểm toán." }) : Results.Ok(r);
        }).RequireAuthorization();

        app.MapPost("/api/v1/audit-trail/{entryId:long}/restore-preview", async (
            long entryId,
            IAuditTrailService audit,
            CancellationToken ct) =>
        {
            var r = await audit.PreviewRestoreAsync(entryId, ct);
            return r is null ? Results.NotFound(new { entryId, error = "Không tìm thấy bản ghi nhật ký kiểm toán." }) : Results.Ok(r);
        }).RequireAuthorization();
    }
}
