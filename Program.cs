using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MiniParts.Data;
using MiniParts.Endpoints;
using MiniParts.Models;
using MiniParts.Services;
using Serilog;
using VinaCore.Core;
using VinaCore.Core.Consent;
using VinaCore.Core.Copilot;

JwtSecurityTokenHandler.DefaultMapInboundClaims = false;
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
FleetObs.ConfigureLogger("miniparts");

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();
builder.WebHost.UseUrls($"http://0.0.0.0:{Environment.GetEnvironmentVariable("PORT") ?? "8080"}");

var conn = Environment.GetEnvironmentVariable("CONNECTION_STRING")
    ?? builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=miniparts.db";
builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (DbUtil.IsPostgres(conn)) o.UseNpgsql(DbUtil.ToNpgsql(conn));
    else o.UseSqlite(conn);
});
builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddScoped<IPartsService, PartsService>();
builder.Services.AddScoped<ISupplyChainService, SupplyChainService>();
builder.Services.AddScoped<IWave2SupplyService, Wave2SupplyService>();
builder.Services.AddScoped<IExportService, ExportService>();
builder.Services.AddHttpClient();

var ssoAuthority = Environment.GetEnvironmentVariable("SSO_AUTHORITY") ?? "https://minisso.onrender.com";
var ssoClientSecret = Environment.GetEnvironmentVariable("SSO_CLIENT_SECRET") ?? "service-secret-demo";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.Authority = ssoAuthority;
    o.RequireHttpsMetadata = ssoAuthority.StartsWith("https");
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = ssoAuthority,
        ValidateAudience = false, ValidateLifetime = true, NameClaimType = "name", RoleClaimType = "role"
    };
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = ctx =>
        {
            if (string.IsNullOrEmpty(ctx.Token) && ctx.Request.Cookies.TryGetValue("vc_access_token", out var cookieToken))
                ctx.Token = cookieToken;
            return Task.CompletedTask;
        }
    };
});
builder.Services.AddAuthorization();
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});
builder.Services.AddFleetObs();
builder.Services.AddVinaCorePlatform(opts =>
{
    opts.ConnectionString = conn;
    opts.SystemCode = "MiniParts";
    opts.Persona = new VinaCopilotPersona(
        BotName: "PartsCopilot",
        SystemCode: "MiniParts",
        RoleTitle: "Thủ kho phụ tùng · Mua hàng OEM · Cố vấn DV · Admin",
        WelcomeMessage: "Xin chào! Tôi là PartsCopilot — hỗ trợ tra cứu tồn kho & kệ Bin, truy vết chuỗi mã thay thế OEM, cảnh báo dưới ROP và lập Đề xuất Mua hàng (PR) qua Thẻ Xác Nhận.",
        SuggestedPrompts:
        [
            "Kiểm tra tồn kho và vị trí kệ Bin mã PT-BRAKE-PAD",
            "Truy vết chuỗi mã thay thế OEM cho 58101-OLD",
            "Danh sách cảnh báo phụ tùng dưới định mức ROP cần đặt hàng",
            "Lập đề xuất mua hàng PR cho các mã dưới ROP nhà cung cấp NCC-BOSCH"
        ],
        SystemInstruction: "Luôn kiểm tra tồn khả dụng (Stock - Reserved), mã thay thế OEM mới nhất và xác nhận trước khi lập đề xuất mua hàng PR.");
});
builder.Services.AddSingleton<IVinaCopilotTool, CheckPartStockAndBinTool>();
builder.Services.AddSingleton<IVinaCopilotTool, TracePartSupersessionTool>();
builder.Services.AddSingleton<IVinaCopilotTool, ListRopReplenishmentAlertsTool>();
builder.Services.AddSingleton<IVinaCopilotTool, CreatePurchaseRequisitionDraftTool>();

var app = builder.Build();
app.UseForwardedHeaders();

// Non-blocking background seeding so /healthz returns 200 OK immediately on cold start
var seedCompleted = false;
var seedTask = Task.Run(async () =>
{
    try
    {
        using var scope = app.Services.CreateScope();
        await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
        seedCompleted = true;
    }
    catch (Exception ex)
    {
        Log.Error(ex, "Background database seeding failed");
    }
});

app.UseFleetObs();
FleetObs.ReportLicense(ssoAuthority, "miniparts");

app.MapGet("/healthz", () => Results.Ok(new { status = "ok", seeded = seedCompleted })).AllowAnonymous();

app.UseAuthentication();
app.UseAuthorization();

// Ensure initial seeding completes before serving authenticated /api/* business queries
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/api")
        && !ctx.Request.Path.StartsWithSegments("/api/auth")
        && !seedCompleted
        && !seedTask.IsCompleted)
    {
        try { await seedTask.WaitAsync(TimeSpan.FromSeconds(25), ctx.RequestAborted); }
        catch (Exception ex) { Log.Warning(ex, "Wait for background seed timed out or faulted"); }
    }
    await next();
});

app.MapGet("/api/whoami", (ClaimsPrincipal u) => Results.Ok(new
{
    app = "miniparts",
    sub = u.FindFirst("sub")?.Value, name = u.Identity?.Name ?? u.FindFirst("name")?.Value,
    email = u.FindFirst("email")?.Value, tenant = u.FindFirst("tenant")?.Value,
    roles = u.FindAll("role").Select(c => c.Value)
})).RequireAuthorization();

app.MapPost("/api/auth/login", async (LoginDto dto, HttpContext ctx, IHttpClientFactory httpFactory) =>
{
    if (string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.Password))
        return Results.BadRequest(new { error = "Vui lòng nhập đầy đủ email và mật khẩu." });

    var email = dto.Email.Trim();
    var tokenUrl = $"{ssoAuthority.TrimEnd('/')}/oauth/token";
    HttpResponseMessage? resp = null;
    string body = "";
    Exception? lastEx = null;

    for (var attempt = 0; attempt < 2; attempt++)
    {
        try
        {
            var client = httpFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(35);
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["username"] = email,
                ["password"] = dto.Password,
                ["client_id"] = "fleet-service",
                ["client_secret"] = ssoClientSecret,
                ["scope"] = "openid profile email roles api"
            });
            resp = await client.PostAsync(tokenUrl, form, ctx.RequestAborted);
            body = await resp.Content.ReadAsStringAsync(ctx.RequestAborted);
            if ((int)resp.StatusCode < 500) break;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            lastEx = ex;
        }
        if (attempt == 0) await Task.Delay(2000, ctx.RequestAborted);
    }

    if (resp is null)
        return Results.Json(new { error = $"Không kết nối được máy chủ xác thực SSO: {lastEx?.Message}" }, statusCode: 502);

    if (!resp.IsSuccessStatusCode)
        return Results.Json(new { error = "Sai email hoặc mật khẩu." }, statusCode: 401);

    string? accessToken = null;
    try
    {
        using var doc = JsonDocument.Parse(body);
        if (doc.RootElement.TryGetProperty("access_token", out var tokEl))
            accessToken = tokEl.GetString();
    }
    catch { }

    if (string.IsNullOrWhiteSpace(accessToken))
        return Results.Json(new { error = "Sai email hoặc mật khẩu." }, statusCode: 401);

    ctx.Response.Cookies.Append("vc_access_token", accessToken, new CookieOptions
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = ctx.Request.IsHttps,
        Expires = DateTimeOffset.UtcNow.AddHours(8),
        Path = "/"
    });

    return Results.Ok(new { access_token = accessToken, token_type = "Bearer", email });
}).AllowAnonymous();

app.MapPost("/api/auth/logout", (HttpContext ctx) =>
{
    ctx.Response.Cookies.Delete("vc_access_token", new CookieOptions
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = ctx.Request.IsHttps,
        Path = "/"
    });
    return Results.Ok(new { ok = true });
}).AllowAnonymous();

app.MapGet("/api/auth/session", (ClaimsPrincipal u) =>
{
    var auth = u.Identity?.IsAuthenticated == true;
    return Results.Ok(new
    {
        authenticated = auth,
        name = auth ? (u.Identity?.Name ?? u.FindFirst("name")?.Value ?? u.FindFirst("email")?.Value) : null,
        email = auth ? u.FindFirst("email")?.Value : null,
        roles = auth ? u.FindAll("role").Select(c => c.Value).ToArray() : Array.Empty<string>()
    });
}).AllowAnonymous();

app.Use(async (ctx, next) =>
{
    var key = ctx.Request.Headers["X-Api-Key"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(key)) ctx.Request.Cookies.TryGetValue(TenantContext.CookieName, out key);
    if (!string.IsNullOrWhiteSpace(key))
    {
        using var lookup = app.Services.CreateScope();
        var ldb = lookup.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = await ldb.Orgs.FirstOrDefaultAsync(o => o.ApiKey == key);
        if (org != null) ctx.RequestServices.GetRequiredService<ITenantContext>().OrgId = org.Id;
    }
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();

// ===== Catalog phụ tùng & Thẻ kho =====
app.MapPost("/api/parts", async (AddPartDto dto, IPartsService svc) =>
{
    if (string.IsNullOrWhiteSpace(dto.Sku) || string.IsNullOrWhiteSpace(dto.Name))
        return Results.BadRequest(new { error = "Cần Sku và Name." });
    try { return Results.Ok(await svc.AddPartAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapDelete("/api/parts/{sku}", async (string sku, IPartsService svc) =>
{
    try
    {
        var ok = await svc.DeletePartAsync(sku);
        return ok ? Results.Ok(new { deleted = true, sku }) : Results.NotFound(new { sku });
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/parts", async (IPartsService svc, string? q, string? category, bool? lowStockOnly, string? warehouse, string? abc, int? page, int? pageSize) =>
    Results.Ok(await svc.ListPartsAsync(q, category, lowStockOnly, warehouse, abc, page ?? 1, pageSize ?? 500))).RequireAuthorization();

app.MapGet("/api/parts/reorder-alerts", async (IPartsService svc) =>
    Results.Ok(await svc.ReorderAlertsAsync())).RequireAuthorization();

app.MapGet("/api/parts/{sku}", async (string sku, IPartsService svc) =>
{
    var r = await svc.PartDetailAsync(sku);
    return r is null ? Results.NotFound(new { sku }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/parts/{sku}/stock", async (string sku, AdjustStockDto dto, IPartsService svc) =>
{
    try
    {
        var r = await svc.AdjustStockAsync(sku, dto.Delta, dto.RefNo, dto.Note);
        return r is null ? Results.NotFound(new { sku }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/parts/{sku}/stock-in", async (string sku, StockTxDto dto, IPartsService svc) =>
{
    try
    {
        var r = await svc.StockInAsync(sku, dto);
        return r is null ? Results.NotFound(new { sku }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/parts/{sku}/stock-out", async (string sku, StockTxDto dto, IPartsService svc) =>
{
    try
    {
        var r = await svc.StockOutAsync(sku, dto);
        return r is null ? Results.NotFound(new { sku }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/parts/{sku}/stock-card", async (string sku, IPartsService svc, int? take) =>
    Results.Ok(await svc.StockCardAsync(sku, take ?? 100))).RequireAuthorization();

app.MapGet("/api/stock-card", async (IPartsService svc, string? sku, int? take, string? movementType, string? warehouse, int? page, int? pageSize) =>
    Results.Ok(await svc.StockCardAsync(sku, take ?? 200, movementType, warehouse, page ?? 1, pageSize ?? 500))).RequireAuthorization();

app.MapGet("/api/stats", async (IPartsService svc) => Results.Ok(await svc.StatsAsync())).RequireAuthorization();

// ===== Đơn đặt phụ tùng (B2B đại lý) =====
app.MapPost("/api/orders", async (CreateOrderDto dto, IPartsService svc) =>
{
    if (string.IsNullOrWhiteSpace(dto.DealerCode)) return Results.BadRequest(new { error = "Cần DealerCode." });
    try { return Results.Ok(await svc.CreateOrderAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/orders/{orderNo}/confirm", async (string orderNo, IPartsService svc) =>
{
    try
    {
        var r = await svc.ConfirmOrderAsync(orderNo);
        return r is null ? Results.NotFound(new { orderNo, error = "Không thấy đơn nháp." }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapPost("/api/orders/{orderNo}/ship", async (string orderNo, IPartsService svc) =>
{
    var r = await svc.ShipOrderAsync(orderNo);
    return r is null ? Results.NotFound(new { orderNo, error = "Đơn chưa xác nhận hoặc không tồn tại." }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/orders/{orderNo}/cancel", async (string orderNo, IPartsService svc) =>
{
    try
    {
        var r = await svc.CancelOrderAsync(orderNo);
        return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

app.MapGet("/api/orders", async (IPartsService svc, string? status, string? dealer) =>
    Results.Ok(await svc.ListOrdersAsync(status, dealer))).RequireAuthorization();

app.MapGet("/api/orders/{orderNo}", async (string orderNo, IPartsService svc) =>
{
    var r = await svc.OrderDetailAsync(orderNo);
    return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r);
}).RequireAuthorization();

// ===== Master Data APIs (/api/v1/master/...) =====
app.MapGet("/api/v1/master/categories", async (ISupplyChainService sc, string? q) => Results.Ok(await sc.ListCategoriesAsync(q))).RequireAuthorization();
app.MapPost("/api/v1/master/categories", async (UpsertCategoryDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.UpsertCategoryAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapDelete("/api/v1/master/categories/{id:long}", async (long id, ISupplyChainService sc) =>
    await sc.DeleteCategoryAsync(id) ? Results.Ok(new { deleted = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/master/warehouses", async (ISupplyChainService sc, string? q) => Results.Ok(await sc.ListWarehousesAsync(q))).RequireAuthorization();
app.MapPost("/api/v1/master/warehouses", async (UpsertWarehouseDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.UpsertWarehouseAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapDelete("/api/v1/master/warehouses/{id:long}", async (long id, ISupplyChainService sc) =>
    await sc.DeleteWarehouseAsync(id) ? Results.Ok(new { deleted = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/master/bins", async (ISupplyChainService sc, string? warehouseCode, string? q) => Results.Ok(await sc.ListBinsAsync(warehouseCode, q))).RequireAuthorization();
app.MapPost("/api/v1/master/bins", async (UpsertBinDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.UpsertBinAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapDelete("/api/v1/master/bins/{id:long}", async (long id, ISupplyChainService sc) =>
    await sc.DeleteBinAsync(id) ? Results.Ok(new { deleted = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/master/suppliers", async (ISupplyChainService sc, string? q) => Results.Ok(await sc.ListSuppliersAsync(q))).RequireAuthorization();
app.MapPost("/api/v1/master/suppliers", async (UpsertSupplierDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.UpsertSupplierAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapDelete("/api/v1/master/suppliers/{id:long}", async (long id, ISupplyChainService sc) =>
    await sc.DeleteSupplierAsync(id) ? Results.Ok(new { deleted = true }) : Results.NotFound()).RequireAuthorization();

app.MapGet("/api/v1/master/dealers", async (ISupplyChainService sc, string? q) => Results.Ok(await sc.ListDealersAsync(q))).RequireAuthorization();
app.MapPost("/api/v1/master/dealers", async (UpsertDealerDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.UpsertDealerAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapDelete("/api/v1/master/dealers/{id:long}", async (long id, ISupplyChainService sc) =>
    await sc.DeleteDealerAsync(id) ? Results.Ok(new { deleted = true }) : Results.NotFound()).RequireAuthorization();

// ===== 1. Purchase Orders (Draft -> Approved -> Ordered -> PartiallyReceived -> Received) =====
app.MapGet("/api/v1/purchase-orders", async (ISupplyChainService sc, string? status, string? supplier) =>
    Results.Ok(await sc.ListPurchaseOrdersAsync(status, supplier))).RequireAuthorization();
app.MapGet("/api/v1/purchase-orders/{poNo}", async (string poNo, ISupplyChainService sc) =>
{
    var r = await sc.GetPurchaseOrderAsync(poNo);
    return r is null ? Results.NotFound(new { poNo }) : Results.Ok(r);
}).RequireAuthorization();
app.MapPost("/api/v1/purchase-orders", async (CreatePoDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.CreatePurchaseOrderAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/purchase-orders/auto-reorder", async (ISupplyChainService sc, string? supplierCode) =>
{
    try { return Results.Ok(await sc.AutoGeneratePurchaseOrderFromReorderAsync(supplierCode)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/purchase-orders/{poNo}/{action}", async (string poNo, string action, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.TransitionPurchaseOrderAsync(poNo, action);
        return r is null ? Results.NotFound(new { poNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/purchase-orders/{poNo}/receive", async (string poNo, ReceivePoDto dto, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.ReceivePurchaseOrderAsync(poNo, dto);
        return r is null ? Results.NotFound(new { poNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

// ===== 2. Workshop Requisition / Pick-to-RO (Requested -> Reserved -> Issued -> ReturnedUnused) =====
app.MapGet("/api/v1/workshop-reqs", async (ISupplyChainService sc, string? status, string? q) =>
    Results.Ok(await sc.ListWorkshopReqsAsync(status, q))).RequireAuthorization();
app.MapGet("/api/v1/workshop-reqs/{reqNo}", async (string reqNo, ISupplyChainService sc) =>
{
    var r = await sc.GetWorkshopReqAsync(reqNo);
    return r is null ? Results.NotFound(new { reqNo }) : Results.Ok(r);
}).RequireAuthorization();
app.MapPost("/api/v1/workshop-reqs", async (CreateWorkshopReqDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.CreateWorkshopReqAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/workshop-reqs/{reqNo}/reserve", async (string reqNo, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.ReserveWorkshopReqAsync(reqNo);
        return r is null ? Results.NotFound(new { reqNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/workshop-reqs/{reqNo}/issue", async (string reqNo, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.IssueWorkshopReqAsync(reqNo);
        return r is null ? Results.NotFound(new { reqNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/workshop-reqs/{reqNo}/return-unused", async (string reqNo, ReturnWorkshopReqDto dto, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.ReturnWorkshopReqAsync(reqNo, dto);
        return r is null ? Results.NotFound(new { reqNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/workshop-reqs/{reqNo}/cancel", async (string reqNo, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.CancelWorkshopReqAsync(reqNo);
        return r is null ? Results.NotFound(new { reqNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

// ===== 3. Inter-Warehouse Stock Transfer (Draft -> InTransit -> Received / Discrepancy) =====
app.MapGet("/api/v1/transfers", async (ISupplyChainService sc, string? status) =>
    Results.Ok(await sc.ListTransfersAsync(status))).RequireAuthorization();
app.MapGet("/api/v1/transfers/{transferNo}", async (string transferNo, ISupplyChainService sc) =>
{
    var r = await sc.GetTransferAsync(transferNo);
    return r is null ? Results.NotFound(new { transferNo }) : Results.Ok(r);
}).RequireAuthorization();
app.MapPost("/api/v1/transfers", async (CreateTransferDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.CreateTransferAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/transfers/{transferNo}/dispatch", async (string transferNo, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.DispatchTransferAsync(transferNo);
        return r is null ? Results.NotFound(new { transferNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/transfers/{transferNo}/receive", async (string transferNo, ReceiveTransferDto dto, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.ReceiveTransferAsync(transferNo, dto);
        return r is null ? Results.NotFound(new { transferNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/transfers/{transferNo}/cancel", async (string transferNo, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.CancelTransferAsync(transferNo);
        return r is null ? Results.NotFound(new { transferNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

// ===== 4. Cycle Count / Stock-Take & Shrinkage Approval =====
app.MapGet("/api/v1/cycle-counts", async (ISupplyChainService sc, string? status) =>
    Results.Ok(await sc.ListCycleCountsAsync(status))).RequireAuthorization();
app.MapGet("/api/v1/cycle-counts/{countNo}", async (string countNo, ISupplyChainService sc) =>
{
    var r = await sc.GetCycleCountAsync(countNo);
    return r is null ? Results.NotFound(new { countNo }) : Results.Ok(r);
}).RequireAuthorization();
app.MapPost("/api/v1/cycle-counts", async (CreateCycleCountDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.CreateCycleCountAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/cycle-counts/{countNo}/start", async (string countNo, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.StartCycleCountAsync(countNo);
        return r is null ? Results.NotFound(new { countNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/cycle-counts/{countNo}/submit", async (string countNo, SubmitCycleCountDto dto, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.SubmitCycleCountAsync(countNo, dto);
        return r is null ? Results.NotFound(new { countNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
app.MapPost("/api/v1/cycle-counts/{countNo}/approve", async (string countNo, ApproveCycleCountDto dto, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.ApproveCycleCountAsync(countNo, dto);
        return r is null ? Results.NotFound(new { countNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

// ===== 5. BI Reports =====
app.MapGet("/api/v1/reports/valuation-abc", async (ISupplyChainService sc, string? warehouse, string? category) =>
    Results.Ok(await sc.ReportValuationAbcAsync(warehouse, category))).RequireAuthorization();
app.MapGet("/api/v1/reports/aging", async (ISupplyChainService sc, int? minDays, string? warehouse) =>
    Results.Ok(await sc.ReportAgingDeadStockAsync(minDays ?? 0, warehouse))).RequireAuthorization();
app.MapGet("/api/v1/reports/stockout", async (ISupplyChainService sc) =>
    Results.Ok(await sc.ReportStockoutBackorderAsync())).RequireAuthorization();

// ===== Admin / Import (Locked with RequireAuthorization) =====
app.MapPost("/api/orgs/register", async (RegisterOrgDto dto, AppDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(dto.Name)) return Results.BadRequest(new { error = "Cần Name." });
    var org = new Org { Name = dto.Name.Trim(), ApiKey = "prt_" + Guid.NewGuid().ToString("N") };
    db.Orgs.Add(org); await db.SaveChangesAsync();
    return Results.Ok(new { orgId = org.Id, apiKey = org.ApiKey });
}).RequireAuthorization();

app.MapPost("/api/import/parts", async (List<ImportPartDto> rows, AppDbContext db) =>
{
    if (rows == null || rows.Count == 0) return Results.BadRequest(new { error = "Không có dữ liệu import." });
    int added = 0, skipped = 0;
    var orgId = TenantContext.DefaultOrgId;
    var existSkus = db.Parts.Where(p => p.OrgId == orgId).Select(p => p.Sku).ToHashSet();
    foreach (var row in rows)
    {
        if (string.IsNullOrWhiteSpace(row.Sku)) { skipped++; continue; }
        var sku = row.Sku.Trim().ToUpperInvariant();
        if (existSkus.Contains(sku)) { skipped++; continue; }
        var part = new Part
        {
            OrgId = orgId, Sku = sku,
            Name = row.Name?.Trim() ?? sku,
            Unit = row.Unit?.Trim() ?? "Cái",
            Price = row.Price, CostPrice = Math.Round(row.Price * 0.72m, 0),
            StockQty = row.StockQty, LastMovedAt = row.StockQty > 0 ? DateTime.Now : null
        };
        db.Parts.Add(part);
        if (part.StockQty > 0)
        {
            db.StockMovements.Add(new StockMovement
            {
                OrgId = orgId, Sku = part.Sku, PartName = part.Name, MovementType = "IN",
                Qty = part.StockQty, BalanceAfter = part.StockQty, UnitCost = part.CostPrice,
                RefNo = "IMP-INIT", WarehouseCode = part.WarehouseCode, Note = "Nhập đầu kỳ từ Import", CreatedBy = "Import"
            });
        }
        existSkus.Add(sku);
        added++;
    }
    await db.SaveChangesAsync();
    return Results.Ok(new { added, skipped, total = added + skipped });
}).RequireAuthorization();

// ===== Export Excel (.xlsx) & PDF (.pdf) =====
app.MapGet("/api/v1/export/parts.xlsx", async (IExportService exp, string? q, string? category, bool? lowStockOnly, CancellationToken ct) =>
{
    var bytes = await exp.ExportPartsExcelAsync(q, category, lowStockOnly, ct);
    return Results.File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"phu-tung-ton-kho-{DateTime.Now:yyyyMMdd}.xlsx");
}).RequireAuthorization();

app.MapGet("/api/v1/export/parts.pdf", async (IExportService exp, string? q, string? category, bool? lowStockOnly, CancellationToken ct) =>
{
    var bytes = await exp.ExportPartsPdfAsync(q, category, lowStockOnly, ct);
    return Results.File(bytes, "application/pdf", $"bang-gia-ton-kho-phu-tung-{DateTime.Now:yyyyMMdd}.pdf");
}).RequireAuthorization();

app.MapGet("/api/v1/export/transfers/{id}/slip.pdf", async (string id, IExportService exp, CancellationToken ct) =>
{
    var bytes = await exp.ExportOrderSlipPdfAsync(id, ct);
    return bytes is null ? Results.NotFound(new { id, error = "Không tìm thấy phiếu luân chuyển / đơn phụ tùng." })
        : Results.File(bytes, "application/pdf", $"phieu-phu-tung-{id}.pdf");
}).RequireAuthorization();

app.MapGet("/api/v1/export/orders/{id}/slip.pdf", async (string id, IExportService exp, CancellationToken ct) =>
{
    var bytes = await exp.ExportOrderSlipPdfAsync(id, ct);
    return bytes is null ? Results.NotFound(new { id, error = "Không tìm thấy đơn đặt phụ tùng." })
        : Results.File(bytes, "application/pdf", $"phieu-dat-phu-tung-{id}.pdf");
}).RequireAuthorization();

app.MapPost("/api/v1/export/table.xlsx", (ExportTableRequest req, IExportService exp) =>
{
    if (req.Columns is null || req.Columns.Count == 0) return Results.BadRequest(new { error = "Cần danh sách Columns." });
    return Results.File(exp.ExportTableExcel(req), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "du-lieu-phu-tung.xlsx");
}).RequireAuthorization();

app.MapPost("/api/v1/export/table.pdf", (ExportTableRequest req, IExportService exp) =>
{
    if (req.Columns is null || req.Columns.Count == 0) return Results.BadRequest(new { error = "Cần danh sách Columns." });
    return Results.File(exp.ExportTablePdf(req), "application/pdf", "du-lieu-phu-tung.pdf");
}).RequireAuthorization();

app.MapWave2Endpoints();
app.MapVinaConsentEndpoints();
app.MapVinaCopilotEndpoints();

app.MapFallbackToFile("index.html");

app.Run();

record LoginDto(string? Email, string? Password);
record RegisterOrgDto(string Name);
record ImportPartDto(string? Sku, string? Name, string? Unit, decimal Price, int StockQty);

public partial class Program { }
