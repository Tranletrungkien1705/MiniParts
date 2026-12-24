using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;
using MiniParts.Services;

namespace MiniParts.Endpoints;

public static class P2Endpoints
{
    // ===== Tolerant JSON helpers: chấp nhận cả payload dạng mã (code/SKU) lẫn dạng ID số =====
    private static string? S(JsonElement b, params string[] names)
    {
        if (b.ValueKind != JsonValueKind.Object) return null;
        foreach (var p in b.EnumerateObject())
            foreach (var n in names)
                if (string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind != JsonValueKind.Null)
                    return p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() : p.Value.ToString();
        return null;
    }

    private static decimal Dec(JsonElement b, params string[] names) =>
        decimal.TryParse(S(b, names), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0m;

    private static long? Lng(JsonElement b, params string[] names) =>
        long.TryParse(S(b, names), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : null;

    private static List<JsonElement> Arr(JsonElement b, params string[] names)
    {
        var list = new List<JsonElement>();
        if (b.ValueKind != JsonValueKind.Object) return list;
        foreach (var p in b.EnumerateObject())
            foreach (var n in names)
                if (string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.Array)
                    list.AddRange(p.Value.EnumerateArray());
        return list;
    }

    private static async Task<long> ResolveWarehouseIdAsync(AppDbContext db, ITenantContext t, JsonElement b)
    {
        var id = Lng(b, "warehouseId");
        if (id.HasValue) return id.Value;
        var code = S(b, "warehouseCode")?.Trim();
        var q = db.Warehouses.AsNoTracking().Where(w => w.OrgId == t.OrgId);
        var wh = !string.IsNullOrWhiteSpace(code)
            ? await q.FirstOrDefaultAsync(w => w.Code == code)
            : await q.OrderByDescending(w => w.IsDefault).ThenBy(w => w.Id).FirstOrDefaultAsync();
        return wh?.Id ?? throw new InvalidOperationException($"Không tìm thấy kho hàng '{code ?? "mặc định"}'.");
    }

    private static async Task<Part> ResolvePartAsync(AppDbContext db, ITenantContext t, string? skuOrId)
    {
        var key = skuOrId?.Trim();
        if (string.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("Thiếu mã phụ tùng (SKU).");
        var part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == t.OrgId && p.Sku == key);
        if (part is null && long.TryParse(key, out var pid))
            part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == t.OrgId && p.Id == pid);
        return part ?? throw new InvalidOperationException($"Không tìm thấy phụ tùng '{key}'.");
    }

    private static async Task<long> ResolveShipmentIdAsync(AppDbContext db, ITenantContext t, string key)
    {
        if (long.TryParse(key, out var id)) return id;
        var s = await db.ImportShipments.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == t.OrgId && x.ShipmentCode == key);
        return s?.Id ?? throw new InvalidOperationException($"Không tìm thấy lô nhập khẩu '{key}'.");
    }

    private static async Task<long> ResolveWaveIdAsync(AppDbContext db, ITenantContext t, string key)
    {
        if (long.TryParse(key, out var id)) return id;
        var w = await db.WavePickBatches.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == t.OrgId && x.WaveCode == key);
        return w?.Id ?? throw new InvalidOperationException($"Không tìm thấy phiếu lấy hàng gộp '{key}'.");
    }

    /// <summary>Map payload (dạng ID hoặc dạng mã: supplierCode/poNo/partSku/sku/qty/customsDuty) sang CreateImportShipmentDto.</summary>
    private static async Task<CreateImportShipmentDto> BuildShipmentDtoAsync(AppDbContext db, ITenantContext t, JsonElement b)
    {
        var poNo = S(b, "poNo")?.Trim();
        var poId = Lng(b, "purchaseOrderId");
        PurchaseOrder? po = null;
        if (poId.HasValue)
            po = await db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == t.OrgId && p.Id == poId.Value);
        else if (!string.IsNullOrWhiteSpace(poNo))
            po = await db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == t.OrgId && p.PoNo == poNo);
        if (po is null && !poId.HasValue && !string.IsNullOrWhiteSpace(poNo))
            throw new InvalidOperationException($"Không tìm thấy đơn mua hàng (PO) '{poNo}'.");

        var supplierId = Lng(b, "supplierId");
        if (!supplierId.HasValue)
        {
            var sCode = (S(b, "supplierCode") ?? po?.SupplierCode)?.Trim();
            var sq = db.Suppliers.AsNoTracking().Where(s => s.OrgId == t.OrgId);
            var sup = !string.IsNullOrWhiteSpace(sCode)
                ? await sq.FirstOrDefaultAsync(s => s.Code == sCode)
                : await sq.OrderBy(s => s.Id).FirstOrDefaultAsync();
            supplierId = sup?.Id ?? throw new InvalidOperationException($"Không tìm thấy nhà cung cấp '{sCode ?? "mặc định"}'.");
        }

        var lines = new List<CreateImportShipmentLineDto>();
        foreach (var l in Arr(b, "lines"))
        {
            var part = await ResolvePartAsync(db, t, S(l, "partId") ?? S(l, "partSku", "sku", "partCode"));
            var qty = (int)Dec(l, "expectedQty", "qty", "quantity");
            var fob = S(l, "unitFobPrice", "unitPrice") is null ? part.CostPrice : Dec(l, "unitFobPrice", "unitPrice");
            lines.Add(new CreateImportShipmentLineDto(part.Id, qty, fob, S(l, "boxOrPalletNo")));
        }
        if (lines.Count == 0 && !string.IsNullOrWhiteSpace(S(b, "sku", "partSku")))
        {
            var part = await ResolvePartAsync(db, t, S(b, "sku", "partSku"));
            lines.Add(new CreateImportShipmentLineDto(part.Id, (int)Dec(b, "qty", "expectedQty"), part.CostPrice));
        }
        if (lines.Count == 0 && po is not null)
        {
            var poLines = await db.PurchaseOrderLines.AsNoTracking()
                .Where(l => l.OrgId == t.OrgId && l.PurchaseOrderId == po.Id).ToListAsync();
            foreach (var pl in poLines)
            {
                var part = await ResolvePartAsync(db, t, pl.Sku);
                lines.Add(new CreateImportShipmentLineDto(part.Id, pl.OrderedQty, pl.UnitCost));
            }
        }

        DateTime? eta = DateTime.TryParse(S(b, "etaDate", "expectedDate"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d) ? d : null;
        var notes = S(b, "notes", "note") ?? string.Join(" | ", new[] { S(b, "shipmentNo"), S(b, "portOfLoading"), S(b, "portOfDischarge") }.Where(x => !string.IsNullOrWhiteSpace(x)));

        return new CreateImportShipmentDto(
            supplierId.Value, po?.Id ?? poId,
            S(b, "containerNo") ?? "", S(b, "billOfLadingNo") ?? "", S(b, "vesselOrFlight", "portOfLoading") ?? "",
            eta,
            Dec(b, "freightCost"), Dec(b, "insuranceCost"), Dec(b, "importDutyCost", "customsDuty"), Dec(b, "portHandlingCost"),
            S(b, "packingListJson"), string.IsNullOrWhiteSpace(notes) ? null : notes, lines);
    }

    private static IResult HandleErr(Exception ex) => ex switch
    {
        UnauthorizedAccessException => Results.Json(new { error = ex.Message }, statusCode: 403),
        InvalidOperationException => Results.BadRequest(new { error = ex.Message }),
        NullReferenceException or ArgumentNullException or Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException => throw ex, // RequiredFields và middleware 409 xử lý
        _ => Results.Problem(ex.Message)
    };

    public static void MapP2Endpoints(this IEndpointRouteBuilder app)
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

        g.MapGet("/import-shipments/detail/{key}", async (string key, IP2EnterpriseService svc) =>
        {
            var r = await svc.GetImportShipmentDetailByKeyAsync(key);
            return r is null ? Results.NotFound(new { error = $"Không tìm thấy lô nhập khẩu '{key}'." }) : Results.Ok(r);
        });

        g.MapPost("/import-shipments", async (JsonElement body, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Tạo lô nhập khẩu / ASN", "PurchasingManager", "WarehouseManager", "Staff");
                return Results.Ok(await svc.CreateImportShipmentAsync(await BuildShipmentDtoAsync(db, tenant, body)));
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

        g.MapPost("/wave-picks", async (JsonElement body, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Tạo đợt lấy hàng gộp (Wave Pick)", "WarehouseManager", "Staff");
                var whId = await ResolveWarehouseIdAsync(db, tenant, body);
                var picker = S(body, "assignedPicker", "pickerName") ?? "";
                var lines = new List<CreateWavePickLineDto>();
                foreach (var l in Arr(body, "lines"))
                {
                    var part = await ResolvePartAsync(db, tenant, S(l, "partId") ?? S(l, "partSku", "sku", "partCode"));
                    lines.Add(new CreateWavePickLineDto(S(l, "sourceDocType") ?? "B2B", S(l, "sourceDocCode") ?? "", part.Id,
                        (int)Dec(l, "requiredQty", "qty"), S(l, "preferredLotNumber")));
                }
                foreach (var o in Arr(body, "orderNos"))
                {
                    var orderNo = o.GetString()?.Trim();
                    if (string.IsNullOrWhiteSpace(orderNo)) continue;
                    var order = await db.Orders.AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == tenant.OrgId && x.OrderNo == orderNo)
                        ?? throw new InvalidOperationException($"Không tìm thấy đơn hàng '{orderNo}'.");
                    var oLines = await db.OrderLines.AsNoTracking().Where(x => x.OrgId == tenant.OrgId && x.OrderId == order.Id).ToListAsync();
                    foreach (var ol in oLines)
                    {
                        var part = await ResolvePartAsync(db, tenant, ol.Sku);
                        lines.Add(new CreateWavePickLineDto("B2B", order.OrderNo, part.Id, ol.Qty));
                    }
                }
                return Results.Ok(await svc.CreateWavePickAsync(whId, picker, lines));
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

        g.MapPost("/kit-boms/bundle", async (JsonElement body, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Đóng gói bộ phụ tùng (Bundle Kit)", "WarehouseManager", "Staff");
                var kit = await ResolvePartAsync(db, tenant, S(body, "kitPartId") ?? S(body, "kitCode"));
                return Results.Ok(await svc.BundleKitAsync(kit.Id, await ResolveWarehouseIdAsync(db, tenant, body), (int)Dec(body, "qty")));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/kit-boms/unbundle", async (JsonElement body, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Tách bộ phụ tùng (Unbundle Kit)", "WarehouseManager", "Staff");
                var kit = await ResolvePartAsync(db, tenant, S(body, "kitPartId") ?? S(body, "kitCode"));
                return Results.Ok(await svc.UnbundleKitAsync(kit.Id, await ResolveWarehouseIdAsync(db, tenant, body), (int)Dec(body, "qty")));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // ===== 4. QUALITY CLAIM, RECALL CAMPAIGN & EXPIRY GUARD =====
        g.MapGet("/quality-claims", async (IP2EnterpriseService svc, string? status) =>
            Results.Ok(await svc.ListQualityClaimsAsync(status)));

        g.MapPost("/quality-claims", async (JsonElement body, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Lập khiếu nại chất lượng phụ tùng", "WarehouseManager", "PurchasingManager", "SalesManager", "Staff");
                var part = await ResolvePartAsync(db, tenant, S(body, "partId") ?? S(body, "partSku", "partCode", "sku"));
                var dto = new CreateQualityClaimDto(
                    PartId: part.Id,
                    LotNumber: S(body, "lotNumber", "lotNo") ?? "",
                    DealerId: Lng(body, "dealerId"),
                    RepairOrderCode: S(body, "repairOrderCode", "refDocNo"),
                    DefectCategory: S(body, "defectCategory") ?? "Lỗi sản xuất",
                    QtyAffected: (int)Dec(body, "qtyAffected", "defectQty", "qty"),
                    ClaimAmount: Dec(body, "claimAmount"),
                    EvidenceNotes: S(body, "evidenceNotes", "defectReason", "notes"));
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

        g.MapGet("/recall-campaigns/{key}", async (string key, IP2EnterpriseService svc) =>
        {
            var r = await svc.GetRecallCampaignDetailAsync(key);
            return r is null ? Results.NotFound(new { error = $"Không tìm thấy chiến dịch thu hồi '{key}'." }) : Results.Ok(r);
        });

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

        g.MapGet("/einvoices/{key}", async (string key, IP2EnterpriseService svc) =>
        {
            var r = await svc.GetIssuedEInvoiceDetailAsync(key);
            return r is null ? Results.NotFound(new { error = $"Không tìm thấy hóa đơn điện tử '{key}'." }) : Results.Ok(r);
        });

        g.MapPost("/einvoices", async (JsonElement body, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Phát hành hóa đơn điện tử TT78", "ChiefAccountant", "SalesManager");
                var buyerName = S(body, "buyerName") ?? "";
                var buyerTaxCode = S(body, "buyerTaxCode") ?? "";
                var buyerAddress = S(body, "buyerAddress") ?? "";
                var formNo = S(body, "formNo");
                var series = S(body, "invoiceSeries", "invoiceSerial");
                var autoSignRaw = S(body, "autoSign");
                var autoSign = autoSignRaw is null || !string.Equals(autoSignRaw, "false", StringComparison.OrdinalIgnoreCase);

                var parsedLines = new List<CreateIssuedEInvoiceLineDto>();
                foreach (var l in Arr(body, "lines"))
                {
                    var sku = S(l, "partSku", "sku", "partCode") ?? "";
                    Part? part = null;
                    if (!string.IsNullOrWhiteSpace(sku))
                        part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Sku == sku.Trim());
                    var name = S(l, "partName", "name") ?? part?.Name ?? sku;
                    var unit = S(l, "unit") ?? part?.Unit ?? "Cái";
                    var qty = Math.Max(1, (int)Dec(l, "qty", "quantity"));
                    var price = S(l, "unitPrice", "price") is null ? (part?.Price ?? 0m) : Dec(l, "unitPrice", "price");
                    var vatRate = S(l, "vatRate") is null ? (part?.VatRate ?? 8) : (int)Dec(l, "vatRate");
                    parsedLines.Add(new CreateIssuedEInvoiceLineDto(string.IsNullOrWhiteSpace(sku) ? "PT-KHAC" : sku.Trim(), name, unit, qty, price, vatRate));
                }

                var sub = Dec(body, "subtotal");
                var vat = Dec(body, "vatAmount");
                if (parsedLines.Count > 0)
                {
                    sub = parsedLines.Sum(x => Math.Round(x.Qty * x.UnitPrice, 0));
                    vat = parsedLines.Sum(x => Math.Round(x.Qty * x.UnitPrice * x.VatRate / 100m, 0));
                }

                var dto = new CreateIssuedEInvoiceDto(
                    Lng(body, "salesInvoiceId"),
                    Lng(body, "b2BOrderId", "b2bOrderId"),
                    buyerName,
                    buyerTaxCode,
                    buyerAddress,
                    sub,
                    vat,
                    formNo,
                    series,
                    autoSign,
                    parsedLines.Count > 0 ? parsedLines : null);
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
        g.MapPost("/import-shipments/{key}/status", async (string key, UpdateImportShipmentStatusDto dto, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Cập nhật trạng thái lô nhập khẩu", "PurchasingManager", "WarehouseManager", "Staff");
                return Results.Ok(await svc.UpdateImportShipmentStatusAsync(await ResolveShipmentIdAsync(db, tenant, key), dto));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapGet("/asns", async (IP2EnterpriseService svc, string? status) =>
            Results.Ok(await svc.ListImportShipmentsAsync(status)));

        g.MapPost("/asns", async (JsonElement body, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Tạo thông báo giao hàng trước (ASN)", "PurchasingManager", "WarehouseManager", "Staff");
                return Results.Ok(await svc.CreateImportShipmentAsync(await BuildShipmentDtoAsync(db, tenant, body)));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/asns/{key}/receive", async (string key, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Xác nhận nhận hàng lô nhập khẩu", "WarehouseManager", "Staff");
                return Results.Ok(await svc.UpdateImportShipmentStatusAsync(await ResolveShipmentIdAsync(db, tenant, key), new UpdateImportShipmentStatusDto("Received", DateTime.UtcNow, null)));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapGet("/landed-costs", async (IP2EnterpriseService svc, string? status) =>
            Results.Ok(await svc.ListImportShipmentsAsync(status)));

        g.MapPost("/landed-costs/{key}/allocate", async (string key, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Phân bổ chi phí nhập khẩu vào giá vốn", "PurchasingManager", "ChiefAccountant", "WarehouseManager");
                return Results.Ok(await svc.AllocateLandedCostAsync(await ResolveShipmentIdAsync(db, tenant, key)));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // Ghi nhận chi phí nhập khẩu vào lô (chờ phân bổ) — tránh 404/405 từ form "Chi phí nhập khẩu"
        g.MapPost("/landed-costs", async (JsonElement body, AppDbContext db, ITenantContext tenant, IActorContext actor) =>
        {
            try
            {
                actor.EnsureRole("Ghi nhận chi phí nhập khẩu (Landed Cost)", "PurchasingManager", "ChiefAccountant", "WarehouseManager");
                var key = S(body, "shipmentId", "shipmentNo", "shipmentCode")?.Trim();
                if (string.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("Vui lòng nhập mã lô nhập khẩu.");
                var id = await ResolveShipmentIdAsync(db, tenant, key);
                var s = await db.ImportShipments.FirstOrDefaultAsync(x => x.TenantId == tenant.OrgId && x.Id == id)
                    ?? throw new InvalidOperationException($"Không tìm thấy lô nhập khẩu '{key}'.");
                if (s.LandedCostAllocated)
                    throw new InvalidOperationException($"Lô {s.ShipmentCode} đã phân bổ chi phí vào giá vốn, không thể ghi nhận thêm.");
                var amount = Dec(body, "amount");
                if (amount <= 0) throw new InvalidOperationException("Số tiền chi phí phải lớn hơn 0.");
                var type = (S(body, "costType") ?? "").ToLowerInvariant();
                if (type.Contains("bảo hiểm") || type.Contains("insurance")) s.InsuranceCost += amount;
                else if (type.Contains("thuế") || type.Contains("hải quan") || type.Contains("duty")) s.ImportDutyCost += amount;
                else if (type.Contains("cảng") || type.Contains("làm hàng") || type.Contains("port")) s.PortHandlingCost += amount;
                else s.FreightCost += amount;
                var note = S(body, "note", "notes");
                if (!string.IsNullOrWhiteSpace(note)) s.Notes = string.IsNullOrWhiteSpace(s.Notes) ? note : $"{s.Notes} | {note}";
                await db.SaveChangesAsync();
                return Results.Ok(new { shipment = s, status = "PendingAllocation" });
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // Xác nhận cất hàng lên kệ: chuyển tồn từ kệ hiện tại sang kệ đề xuất qua sổ chuyển kệ (Bin Transfer)
        g.MapPost("/putaway-suggestions/confirm", async (JsonElement body, AppDbContext db, ITenantContext tenant, IActorContext actor, IWave2SupplyService w2) =>
        {
            try
            {
                actor.EnsureRole("Xác nhận cất hàng lên kệ (Putaway)", "WarehouseManager", "Staff");
                var part = await ResolvePartAsync(db, tenant, S(body, "partId") ?? S(body, "partSku", "sku"));
                var qty = (int)Dec(body, "qty");
                if (qty <= 0) throw new InvalidOperationException("Số lượng cất hàng phải lớn hơn 0.");
                WarehouseBin? bin = null;
                var binCode = S(body, "suggestedBinCode", "binCode")?.Trim();
                var binId = Lng(body, "binId");
                if (binId.HasValue)
                    bin = await db.WarehouseBins.AsNoTracking().FirstOrDefaultAsync(b => b.OrgId == tenant.OrgId && b.Id == binId.Value);
                else if (!string.IsNullOrWhiteSpace(binCode))
                {
                    var wc = S(body, "warehouseCode")?.Trim();
                    bin = await db.WarehouseBins.AsNoTracking().FirstOrDefaultAsync(b => b.OrgId == tenant.OrgId && b.BinCode == binCode && (wc == null || b.WarehouseCode == wc));
                }
                if (bin is null) throw new InvalidOperationException($"Không tìm thấy vị trí kệ '{binCode ?? binId?.ToString()}'.");
                if (bin.IsLocked) throw new InvalidOperationException($"Kệ {bin.BinCode} đang bị khóa, không thể cất hàng.");

                var src = await db.PartBinBalances.AsNoTracking()
                    .Where(x => x.OrgId == tenant.OrgId && x.PartSku == part.Sku && x.WarehouseCode == bin.WarehouseCode
                                && x.BinCode != bin.BinCode && x.StockCondition == "Good" && x.QtyOnHand - x.QtyReserved >= qty)
                    .OrderByDescending(x => x.QtyOnHand).FirstOrDefaultAsync();
                if (src is null)
                    throw new InvalidOperationException($"Không có kệ nguồn nào đủ {qty} {part.Unit} {part.Sku} tại kho {bin.WarehouseCode} để cất lên kệ {bin.BinCode}.");

                var result = await w2.ExecuteBinTransferAsync(new BinTransferDto(part.Sku, bin.WarehouseCode, src.BinCode, bin.BinCode, qty, src.LotNo, "Good", "Xác nhận cất hàng lên kệ (Putaway)", actor.ActorName));
                return Results.Ok(result);
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapGet("/putaway-suggestions", async (IP2EnterpriseService svc, AppDbContext db, ITenantContext tenant, long? warehouseId, long? partId, int? qty) =>
        {
            try
            {
                var wh = warehouseId.HasValue
                    ? await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.OrgId == tenant.OrgId && w.Id == warehouseId.Value)
                    : await db.Warehouses.AsNoTracking().Where(w => w.OrgId == tenant.OrgId)
                        .OrderByDescending(w => w.IsDefault).ThenBy(w => w.Id).FirstOrDefaultAsync();
                if (wh is null) return Results.Ok(Array.Empty<object>());

                Part? part = null;
                int defaultQty = 10;
                if (partId.HasValue)
                {
                    part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Id == partId.Value);
                }
                else
                {
                    var stockBal = await db.PartBinBalances.AsNoTracking()
                        .Where(b => b.OrgId == tenant.OrgId && b.WarehouseCode == wh.Code && b.StockCondition == "Good" && b.QtyOnHand - b.QtyReserved > 0)
                        .OrderByDescending(b => b.QtyOnHand - b.QtyReserved)
                        .FirstOrDefaultAsync();
                    if (stockBal is not null)
                    {
                        part = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == tenant.OrgId && p.Sku == stockBal.PartSku);
                        defaultQty = Math.Min(10, Math.Max(1, stockBal.QtyOnHand - stockBal.QtyReserved));
                    }
                    part ??= await db.Parts.AsNoTracking().Where(p => p.OrgId == tenant.OrgId).OrderBy(p => p.Id).FirstOrDefaultAsync();
                }
                if (part is null) return Results.Ok(Array.Empty<object>());

                var effectiveQty = qty is > 0 ? qty.Value : defaultQty;
                var suggestions = await svc.SuggestPutawayBinsAsync(wh.Id, part.Id, effectiveQty);
                return Results.Ok(suggestions.Select(s => new
                {
                    s.BinId,
                    s.WarehouseCode,
                    s.BinCode,
                    SuggestedBinCode = s.BinCode,
                    s.ZoneCode,
                    s.BinType,
                    s.OccupancyPct,
                    s.ExistingQtyOfPart,
                    s.EarliestExpiryDate,
                    s.Reason,
                    s.Score,
                    PartId = part.Id,
                    PartSku = part.Sku,
                    PartName = part.Name,
                    Qty = effectiveQty,
                    Status = "Pending"
                }));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/wave-picks/{key}/pod", async (string key, ConfirmPodDto dto, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Xác nhận đã giao hàng (POD)", "WarehouseManager", "Staff");
                return Results.Ok(await svc.ConfirmPodAsync(await ResolveWaveIdAsync(db, tenant, key), dto.SignedBy, dto.Notes));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // Quét mã vạch theo phiếu (waveId hoặc mã phiếu): tự chọn dòng chưa lấy khớp mã vạch (hoặc lineId nếu có)
        g.MapPost("/wave-picks/{key}/scan", async (string key, JsonElement body, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Quét mã vạch lấy hàng", "WarehouseManager", "Staff");
                var barcode = S(body, "barcode")?.Trim() ?? "";
                var qty = S(body, "qty") is null ? 1 : (int)Dec(body, "qty");
                var lineId = Lng(body, "lineId");
                if (!lineId.HasValue)
                {
                    var waveId = await ResolveWaveIdAsync(db, tenant, key);
                    var open = await db.WavePickLines.AsNoTracking()
                        .Where(l => l.TenantId == tenant.OrgId && l.WaveId == waveId && !l.IsPicked).OrderBy(l => l.Id).ToListAsync();
                    if (open.Count == 0) throw new InvalidOperationException("Phiếu lấy hàng này đã quét đủ tất cả các dòng.");
                    var scan = barcode.Split('|')[0];
                    var match = open.FirstOrDefault(l => string.Equals(l.PartCode, scan, StringComparison.OrdinalIgnoreCase)
                                                        || string.Equals(l.LotNumber, scan, StringComparison.OrdinalIgnoreCase))
                                ?? open[0];
                    lineId = match.Id;
                }
                return Results.Ok(await svc.ScanPickLineAsync(lineId.Value, barcode, qty));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapGet("/kits", async (IP2EnterpriseService svc, long? kitPartId) =>
            Results.Ok(await svc.ListPartKitBomsAsync(kitPartId)));

        // Chấp nhận cả dạng DTO (kitPartId/componentPartId/componentQty) lẫn dạng form (kitCode + components[{partSku, qtyPerKit}])
        g.MapPost("/kits", async (JsonElement body, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Cấu hình bộ phụ tùng định kỳ", "WarehouseManager", "PurchasingManager");
                var kit = await ResolvePartAsync(db, tenant, S(body, "kitPartId") ?? S(body, "kitCode"));
                var comps = Arr(body, "components");
                if (comps.Count == 0)
                {
                    var cp = await ResolvePartAsync(db, tenant, S(body, "componentPartId") ?? S(body, "componentSku"));
                    return Results.Ok(await svc.CreatePartKitBomAsync(new CreatePartKitBomDto(kit.Id, cp.Id, Math.Max(1, (int)Dec(body, "componentQty")), S(body, "notes"))));
                }
                var created = new List<PartKitBom>();
                foreach (var c in comps)
                {
                    var cp = await ResolvePartAsync(db, tenant, S(c, "componentPartId", "partId") ?? S(c, "partSku", "sku"));
                    var q = S(c, "qtyPerKit", "componentQty", "qty") is null ? 1 : Math.Max(1, (int)Dec(c, "qtyPerKit", "componentQty", "qty"));
                    created.Add(await svc.CreatePartKitBomAsync(new CreatePartKitBomDto(kit.Id, cp.Id, q, S(body, "kitName", "notes"))));
                }
                return Results.Ok(created);
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        // Alias đóng gói / tách bộ: /kits/{id|kitCode}/{assemble|disassemble|bundle|unbundle}
        g.MapPost("/kits/{key}/{mode}", async (string key, string mode, JsonElement body, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Đóng gói / tách bộ phụ tùng", "WarehouseManager", "Staff");
                var kit = await ResolvePartAsync(db, tenant, key);
                var whId = await ResolveWarehouseIdAsync(db, tenant, body);
                var qty = (int)Dec(body, "qty");
                return mode.ToLowerInvariant() switch
                {
                    "assemble" or "bundle" => Results.Ok(await svc.BundleKitAsync(kit.Id, whId, qty)),
                    "disassemble" or "unbundle" => Results.Ok(await svc.UnbundleKitAsync(kit.Id, whId, qty)),
                    _ => Results.BadRequest(new { error = $"Thao tác bộ phụ tùng '{mode}' không hợp lệ." })
                };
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

        g.MapGet("/recalls/{key}", async (string key, IP2EnterpriseService svc) =>
        {
            var r = await svc.GetRecallCampaignDetailAsync(key);
            return r is null ? Results.NotFound(new { error = $"Không tìm thấy lệnh thu hồi '{key}'." }) : Results.Ok(r);
        });

        g.MapPost("/recalls", async (JsonElement body, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Tạo chiến dịch thu hồi phụ tùng lỗi", "WarehouseManager", "PurchasingManager");
                var part = await ResolvePartAsync(db, tenant, S(body, "partId") ?? S(body, "partSku", "partCode", "sku"));
                var lotPattern = S(body, "affectedLotPattern", "lotNo", "lotPattern") ?? "LOT-*";
                var title = S(body, "title", "reason") ?? $"Thu hồi phụ tùng {part.Sku} lô {lotPattern}";
                var severity = S(body, "severity") ?? "Cao";
                var notes = S(body, "notes", "reason");
                var qWhId = Lng(body, "quarantineWarehouseId");
                var dto = new CreateRecallCampaignDto(title, part.Id, lotPattern, severity, qWhId, notes);
                return Results.Ok(await svc.CreateRecallCampaignAsync(dto));
            }
            catch (Exception ex) { return HandleErr(ex); }
        });

        g.MapPost("/recalls/{key}/quarantine", async (string key, IP2EnterpriseService svc, IActorContext actor, AppDbContext db, ITenantContext tenant) =>
        {
            try
            {
                actor.EnsureRole("Cách ly tồn kho thu hồi theo lô", "WarehouseManager", "PurchasingManager");
                long id;
                if (!long.TryParse(key, out id))
                {
                    var found = await db.PartRecallCampaigns.AsNoTracking()
                        .FirstOrDefaultAsync(r => r.TenantId == tenant.OrgId && r.RecallCode == key)
                        ?? throw new InvalidOperationException($"Không tìm thấy chiến dịch thu hồi '{key}'.");
                    id = found.Id;
                }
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
