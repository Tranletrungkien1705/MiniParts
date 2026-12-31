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
using VinaCore.Core.Auth;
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
builder.Services.AddScoped<IActorContext, ActorContext>();
builder.Services.AddScoped<IAuditTrailService, AuditTrailService>();
builder.Services.AddScoped<IInventoryLedgerService, InventoryLedgerService>();
builder.Services.AddScoped<IPartsService, PartsService>();
builder.Services.AddScoped<ISupplyChainService, SupplyChainService>();
builder.Services.AddScoped<IWave2SupplyService, Wave2SupplyService>();
builder.Services.AddScoped<IPpptService, PpptService>();
builder.Services.AddScoped<IP2EnterpriseService, P2EnterpriseService>();
builder.Services.AddScoped<IExportService, ExportService>();
builder.Services.AddHttpClient();
builder.Services.AddControllers();

var ssoAuthority = Environment.GetEnvironmentVariable("SSO_AUTHORITY");
if (string.IsNullOrWhiteSpace(ssoAuthority))
{
    if (builder.Environment.IsDevelopment()) ssoAuthority = "http://localhost:5099";
    else throw new InvalidOperationException("Missing required environment variable SSO_AUTHORITY (MiniSSO base URL).");
}
var ssoClientSecret = Environment.GetEnvironmentVariable("SSO_CLIENT_SECRET") ?? string.Empty;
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
builder.Services.AddSingleton<IVinaCopilotTool, ListPurchaseOrdersTool>();
builder.Services.AddSingleton<IVinaCopilotTool, ListGrnsTool>();
builder.Services.AddSingleton<IVinaCopilotTool, ListBackordersTool>();
builder.Services.AddSingleton<IVinaCopilotTool, ListArDebtTool>();
builder.Services.AddSingleton<IVinaCopilotTool, ListExpiringPartsTool>();
builder.Services.AddSingleton<IVinaCopilotTool, ListCycleCountsTool>();
builder.Services.AddSingleton<IVinaCopilotTool, ListB2BOrdersTool>();
builder.Services.AddSingleton<IVinaCopilotTool, ListRoPicksTool>();

var app = builder.Build();
app.UseForwardedHeaders();

// Non-blocking background seeding so /healthz returns 200 OK immediately on cold start
var seedCompleted = false;
var seedTask = Task.Run(async () =>
{
    try
    {
        await using var startupLock = await VinaCore.Core.Data.VinaSafeMigrator.LockStartupAsync(conn, "miniparts");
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
app.Use(MiniParts.Services.AccessRules.Run);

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

app.MapVinaSsoAuthEndpoints(o =>
{
    o.Authority = ssoAuthority;
    o.LegacyPasswordClientSecret = ssoClientSecret;
});

app.Use(async (ctx, next) =>
{
    if (ctx.RequestServices.GetService<IActorContext>() is ActorContext ac)
        ac.PopulateFromPrincipal(ctx.User);

    // Tài khoản đã đăng nhập nhưng chưa được cấp vai: chỉ xem.
    if (ctx.User.Identity?.IsAuthenticated == true && ctx.Request.Path.StartsWithSegments("/api")
        && !ctx.User.Claims.Any(c => (c.Type is "role" or "roles" or ClaimTypes.Role) && !string.IsNullOrWhiteSpace(c.Value))
        && !HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method) && !HttpMethods.IsOptions(ctx.Request.Method)
        && !new[] { "/api/auth", "/api/v1/auth", "/api/v1/consent", "/api/v1/saved-views", "/api/v1/copilot", "/api/v1/export" }.Any(p => ctx.Request.Path.StartsWithSegments(p)))
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        await ctx.Response.WriteAsJsonAsync(new { error = "Tài khoản chưa được cấp vai trò nên chỉ được xem. Hãy nhờ quản trị viên cấp vai trò." });
        return;
    }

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
app.Use(MiniParts.Services.SessionTenant.InvokeAsync);

// Hai người cùng ghi sổ một chứng từ: chỉ một lượt thắng (xem concurrency token trong AppDbContext), lượt kia nhận 409.
app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (DbUpdateConcurrencyException) when (!ctx.Response.HasStarted)
    {
        ctx.Response.StatusCode = StatusCodes.Status409Conflict;
        await ctx.Response.WriteAsJsonAsync(new { error = "Chứng từ hoặc tồn kho vừa được người khác thay đổi. Hãy tải lại rồi thử lại." });
    }
});

app.UseDefaultFiles();
app.UseStaticFiles();

var api = app.MapGroup("").AddEndpointFilter(RequiredFields.Filter);

// ===== Catalog phụ tùng & Thẻ kho =====
api.MapPost("/api/parts", async (AddPartDto dto, IPartsService svc) =>
{
    if (string.IsNullOrWhiteSpace(dto.Sku) || string.IsNullOrWhiteSpace(dto.Name))
        return Results.BadRequest(new { error = "Cần Sku và Name." });
    try { return Results.Ok(await svc.AddPartAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

api.MapDelete("/api/parts/{sku}", async (string sku, IPartsService svc) =>
{
    try
    {
        var ok = await svc.DeletePartAsync(sku);
        return ok ? Results.Ok(new { deleted = true, sku }) : Results.NotFound(new { sku });
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

api.MapGet("/api/parts", async (IPartsService svc, string? q, string? category, bool? lowStockOnly, string? warehouse, string? abc, int? page, int? pageSize) =>
    Results.Ok(await svc.ListPartsAsync(q, category, lowStockOnly, warehouse, abc, page ?? 1, pageSize ?? 500))).RequireAuthorization();

api.MapGet("/api/parts/reorder-alerts", async (IPartsService svc) =>
    Results.Ok(await svc.ReorderAlertsAsync())).RequireAuthorization();

api.MapGet("/api/parts/{sku}", async (string sku, IPartsService svc, HttpContext ctx, AppDbContext db, ITenantContext tenant) =>
{
    if (PartIdentityRead.Requested(ctx)) return await PartIdentityRead.HandleAsync(ctx, db, tenant, sku);
    var r = await svc.PartDetailAsync(sku);
    return r is null ? Results.NotFound(new { sku }) : Results.Ok(r);
}).RequireAuthorization();

api.MapPost("/api/parts/{sku}/stock", async (string sku, AdjustStockDto dto, IPartsService svc) =>
{
    try
    {
        var r = await svc.AdjustStockAsync(sku, dto.Delta, dto.RefNo, dto.Note);
        return r is null ? Results.NotFound(new { sku }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

api.MapPost("/api/parts/{sku}/stock-in", async (string sku, StockTxDto dto, IPartsService svc) =>
{
    try
    {
        var r = await svc.StockInAsync(sku, dto);
        return r is null ? Results.NotFound(new { sku }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

api.MapPost("/api/parts/{sku}/stock-out", async (string sku, StockTxDto dto, IPartsService svc) =>
{
    try
    {
        var r = await svc.StockOutAsync(sku, dto);
        return r is null ? Results.NotFound(new { sku }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

api.MapGet("/api/parts/{sku}/stock-card", async (string sku, IPartsService svc, int? take) =>
    Results.Ok(await svc.StockCardAsync(sku, take ?? 100))).RequireAuthorization();

api.MapGet("/api/stock-card", async (IPartsService svc, string? sku, int? take, string? movementType, string? warehouse, int? page, int? pageSize) =>
    Results.Ok(await svc.StockCardAsync(sku, take ?? 200, movementType, warehouse, page ?? 1, pageSize ?? 500))).RequireAuthorization();

api.MapGet("/api/stats", async (IPartsService svc) => Results.Ok(await svc.StatsAsync())).RequireAuthorization();

// ===== Đơn đặt phụ tùng (B2B đại lý) =====
api.MapPost("/api/orders", async (CreateOrderDto dto, IPartsService svc) =>
{
    if (string.IsNullOrWhiteSpace(dto.DealerCode)) return Results.BadRequest(new { error = "Cần DealerCode." });
    try { return Results.Ok(await svc.CreateOrderAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

api.MapPost("/api/orders/{orderNo}/confirm", async (string orderNo, IPartsService svc) =>
{
    try
    {
        var r = await svc.ConfirmOrderAsync(orderNo);
        return r is null ? Results.NotFound(new { orderNo, error = "Không thấy đơn nháp." }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

api.MapPost("/api/orders/{orderNo}/ship", async (string orderNo, IPartsService svc) =>
{
    var r = await svc.ShipOrderAsync(orderNo);
    return r is null ? Results.NotFound(new { orderNo, error = "Đơn chưa xác nhận hoặc không tồn tại." }) : Results.Ok(r);
}).RequireAuthorization();

api.MapPost("/api/orders/{orderNo}/cancel", async (string orderNo, IPartsService svc) =>
{
    try
    {
        var r = await svc.CancelOrderAsync(orderNo);
        return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

api.MapGet("/api/orders", async (IPartsService svc, string? status, string? dealer) =>
    Results.Ok(await svc.ListOrdersAsync(status, dealer))).RequireAuthorization();

api.MapGet("/api/orders/{orderNo}", async (string orderNo, IPartsService svc) =>
{
    var r = await svc.OrderDetailAsync(orderNo);
    return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r);
}).RequireAuthorization();

// ===== Master Data APIs (/api/v1/master/...) =====
api.MapGet("/api/v1/master/categories", async (ISupplyChainService sc, string? q) => Results.Ok(await sc.ListCategoriesAsync(q))).RequireAuthorization();
api.MapPost("/api/v1/master/categories", async (UpsertCategoryDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.UpsertCategoryAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapDelete("/api/v1/master/categories/{id:long}", async (long id, ISupplyChainService sc) =>
    await sc.DeleteCategoryAsync(id) ? Results.Ok(new { deleted = true }) : Results.NotFound()).RequireAuthorization();

api.MapGet("/api/v1/master/warehouses", async (ISupplyChainService sc, string? q) => Results.Ok(await sc.ListWarehousesAsync(q))).RequireAuthorization();
api.MapPost("/api/v1/master/warehouses", async (UpsertWarehouseDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.UpsertWarehouseAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapDelete("/api/v1/master/warehouses/{id:long}", async (long id, ISupplyChainService sc) =>
    await sc.DeleteWarehouseAsync(id) ? Results.Ok(new { deleted = true }) : Results.NotFound()).RequireAuthorization();

api.MapGet("/api/v1/master/bins", async (ISupplyChainService sc, string? warehouseCode, string? q) => Results.Ok(await sc.ListBinsAsync(warehouseCode, q))).RequireAuthorization();
api.MapPost("/api/v1/master/bins", async (UpsertBinDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.UpsertBinAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapDelete("/api/v1/master/bins/{id:long}", async (long id, ISupplyChainService sc) =>
    await sc.DeleteBinAsync(id) ? Results.Ok(new { deleted = true }) : Results.NotFound()).RequireAuthorization();

api.MapGet("/api/v1/master/suppliers", async (ISupplyChainService sc, string? q) => Results.Ok(await sc.ListSuppliersAsync(q))).RequireAuthorization();
api.MapPost("/api/v1/master/suppliers", async (UpsertSupplierDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.UpsertSupplierAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapDelete("/api/v1/master/suppliers/{id:long}", async (long id, ISupplyChainService sc) =>
    await sc.DeleteSupplierAsync(id) ? Results.Ok(new { deleted = true }) : Results.NotFound()).RequireAuthorization();

api.MapGet("/api/v1/master/dealers", async (ISupplyChainService sc, string? q) => Results.Ok(await sc.ListDealersAsync(q))).RequireAuthorization();
api.MapPost("/api/v1/master/dealers", async (UpsertDealerDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.UpsertDealerAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapDelete("/api/v1/master/dealers/{id:long}", async (long id, ISupplyChainService sc) =>
    await sc.DeleteDealerAsync(id) ? Results.Ok(new { deleted = true }) : Results.NotFound()).RequireAuthorization();

// ===== 1. Purchase Orders (Draft -> Approved -> Ordered -> PartiallyReceived -> Received) =====
api.MapGet("/api/v1/purchase-orders", async (ISupplyChainService sc, string? status, string? supplier) =>
    Results.Ok(await sc.ListPurchaseOrdersAsync(status, supplier))).RequireAuthorization();
api.MapGet("/api/v1/purchase-orders/{poNo}", async (string poNo, ISupplyChainService sc) =>
{
    var r = await sc.GetPurchaseOrderAsync(poNo);
    return r is null ? Results.NotFound(new { poNo }) : Results.Ok(r);
}).RequireAuthorization();
api.MapPost("/api/v1/purchase-orders", async (CreatePoDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.CreatePurchaseOrderAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapPost("/api/v1/purchase-orders/auto-reorder", async (ISupplyChainService sc, string? supplierCode) =>
{
    try { return Results.Ok(await sc.AutoGeneratePurchaseOrderFromReorderAsync(supplierCode)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapPost("/api/v1/purchase-orders/{poNo}/{action}", async (string poNo, string action, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.TransitionPurchaseOrderAsync(poNo, action);
        return r is null ? Results.NotFound(new { poNo }) : Results.Ok(r);
    }
    catch (UnauthorizedAccessException ex) { return Results.Json(new { error = ex.Message }, statusCode: 403); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapPost("/api/v1/purchase-orders/{poNo}/receive", async (string poNo, ReceivePoDto dto, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.ReceivePurchaseOrderAsync(poNo, dto);
        return r is null ? Results.NotFound(new { poNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

// ===== 2. Workshop Requisition / Pick-to-RO (Requested -> Reserved -> Issued -> ReturnedUnused) =====
api.MapGet("/api/v1/workshop-reqs", async (ISupplyChainService sc, string? status, string? q) =>
    Results.Ok(await sc.ListWorkshopReqsAsync(status, q))).RequireAuthorization();
api.MapGet("/api/v1/workshop-reqs/{reqNo}", async (string reqNo, ISupplyChainService sc) =>
{
    var r = await sc.GetWorkshopReqAsync(reqNo);
    return r is null ? Results.NotFound(new { reqNo }) : Results.Ok(r);
}).RequireAuthorization();
api.MapPost("/api/v1/workshop-reqs", async (CreateWorkshopReqDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.CreateWorkshopReqAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapPost("/api/v1/workshop-reqs/{reqNo}/reserve", async (string reqNo, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.ReserveWorkshopReqAsync(reqNo);
        return r is null ? Results.NotFound(new { reqNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapPost("/api/v1/workshop-reqs/{reqNo}/issue", async (string reqNo, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.IssueWorkshopReqAsync(reqNo);
        return r is null ? Results.NotFound(new { reqNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapPost("/api/v1/workshop-reqs/{reqNo}/return-unused", async (string reqNo, ReturnWorkshopReqDto dto, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.ReturnWorkshopReqAsync(reqNo, dto);
        return r is null ? Results.NotFound(new { reqNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapPost("/api/v1/workshop-reqs/{reqNo}/cancel", async (string reqNo, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.CancelWorkshopReqAsync(reqNo);
        return r is null ? Results.NotFound(new { reqNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

// ===== 3. Inter-Warehouse Stock Transfer (Draft -> InTransit -> Received / Discrepancy) =====
api.MapGet("/api/v1/transfers", async (ISupplyChainService sc, string? status) =>
    Results.Ok(await sc.ListTransfersAsync(status))).RequireAuthorization();
api.MapGet("/api/v1/transfers/{transferNo}", async (string transferNo, ISupplyChainService sc) =>
{
    var r = await sc.GetTransferAsync(transferNo);
    return r is null ? Results.NotFound(new { transferNo }) : Results.Ok(r);
}).RequireAuthorization();
api.MapPost("/api/v1/transfers", async (CreateTransferDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.CreateTransferAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapPost("/api/v1/transfers/{transferNo}/dispatch", async (string transferNo, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.DispatchTransferAsync(transferNo);
        return r is null ? Results.NotFound(new { transferNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapPost("/api/v1/transfers/{transferNo}/receive", async (string transferNo, ReceiveTransferDto dto, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.ReceiveTransferAsync(transferNo, dto);
        return r is null ? Results.NotFound(new { transferNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapPost("/api/v1/transfers/{transferNo}/cancel", async (string transferNo, ISupplyChainService sc) =>
{
    try
    {
        var r = await sc.CancelTransferAsync(transferNo);
        return r is null ? Results.NotFound(new { transferNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

// ===== 4. Cycle Count / Stock-Take & Shrinkage Approval =====
api.MapGet("/api/v1/cycle-counts", async (ISupplyChainService sc, string? status) =>
    Results.Ok(await sc.ListCycleCountsAsync(status))).RequireAuthorization();
api.MapGet("/api/v1/cycle-counts/{countNo}", async (string countNo, ISupplyChainService sc) =>
{
    var resolved = await sc.ResolveCycleCountNoAsync(countNo) ?? countNo;
    var r = await sc.GetCycleCountAsync(resolved);
    return r is null ? Results.NotFound(new { countNo }) : Results.Ok(r);
}).RequireAuthorization();
api.MapPost("/api/v1/cycle-counts", async (CreateCycleCountDto dto, ISupplyChainService sc) =>
{
    try { return Results.Ok(await sc.CreateCycleCountAsync(dto)); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapPost("/api/v1/cycle-counts/{countNo}/start", async (string countNo, ISupplyChainService sc) =>
{
    try
    {
        var resolved = await sc.ResolveCycleCountNoAsync(countNo) ?? countNo;
        var r = await sc.StartCycleCountAsync(resolved);
        return r is null ? Results.NotFound(new { countNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapPost("/api/v1/cycle-counts/{countNo}/submit", async (string countNo, SubmitCycleCountDto dto, ISupplyChainService sc) =>
{
    try
    {
        var resolved = await sc.ResolveCycleCountNoAsync(countNo) ?? countNo;
        var r = await sc.SubmitCycleCountAsync(resolved, dto);
        return r is null ? Results.NotFound(new { countNo }) : Results.Ok(r);
    }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();
api.MapPost("/api/v1/cycle-counts/{countNo}/approve", async (string countNo, ApproveCycleCountDto dto, ISupplyChainService sc) =>
{
    try
    {
        var resolved = await sc.ResolveCycleCountNoAsync(countNo) ?? countNo;
        var r = await sc.ApproveCycleCountAsync(resolved, dto);
        return r is null ? Results.NotFound(new { countNo }) : Results.Ok(r);
    }
    catch (UnauthorizedAccessException ex) { return Results.Json(new { error = ex.Message }, statusCode: 403); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}).RequireAuthorization();

// ===== 5. BI Reports =====
api.MapGet("/api/v1/reports/valuation-abc", async (ISupplyChainService sc, string? warehouse, string? category) =>
    Results.Ok(await sc.ReportValuationAbcAsync(warehouse, category))).RequireAuthorization();
api.MapGet("/api/v1/reports/aging", async (ISupplyChainService sc, int? minDays, string? warehouse) =>
    Results.Ok(await sc.ReportAgingDeadStockAsync(minDays ?? 0, warehouse))).RequireAuthorization();
api.MapGet("/api/v1/reports/stockout", async (ISupplyChainService sc) =>
    Results.Ok(await sc.ReportStockoutBackorderAsync())).RequireAuthorization();

// ===== Admin / Import (Locked with Role + TenantContext + Validation) =====
api.MapPost("/api/orgs/register", async (RegisterOrgDto dto, AppDbContext db, IActorContext actor) =>
{
    try { actor.EnsureRole("Tạo tổ chức (Tenant)", "Admin"); }
    catch (UnauthorizedAccessException ex) { return Results.Json(new { error = ex.Message }, statusCode: 403); }
    if (string.IsNullOrWhiteSpace(dto.Name)) return Results.BadRequest(new { error = "Cần Name." });
    var org = new Org { Name = dto.Name.Trim(), ApiKey = "prt_" + Guid.NewGuid().ToString("N") };
    db.Orgs.Add(org); await db.SaveChangesAsync();
    return Results.Ok(new { orgId = org.Id, apiKey = org.ApiKey });
}).RequireAuthorization();

api.MapPost("/api/import/parts", async (List<ImportPartDto> rows, AppDbContext db, ITenantContext tenant, IActorContext actor, IInventoryLedgerService ledger) =>
{
    try { actor.EnsureRole("Import danh mục phụ tùng", "Admin", "WarehouseManager"); }
    catch (UnauthorizedAccessException ex) { return Results.Json(new { error = ex.Message }, statusCode: 403); }
    if (rows == null || rows.Count == 0) return Results.BadRequest(new { error = "Không có dữ liệu import." });
    int added = 0, skipped = 0;
    var orgId = tenant.OrgId;
    var existSkus = db.Parts.Where(p => p.OrgId == orgId).Select(p => p.Sku).ToHashSet();
    foreach (var row in rows)
    {
        if (string.IsNullOrWhiteSpace(row.Sku) || row.Price < 0 || row.StockQty < 0) { skipped++; continue; }
        var sku = row.Sku.Trim().ToUpperInvariant();
        if (existSkus.Contains(sku)) { skipped++; continue; }
        var part = new Part
        {
            OrgId = orgId, Sku = sku,
            Name = row.Name?.Trim() ?? sku,
            Unit = row.Unit?.Trim() ?? "Cái",
            Price = row.Price, CostPrice = Math.Round(row.Price * 0.72m, 0),
            StockQty = 0, LastMovedAt = row.StockQty > 0 ? DateTime.Now : null
        };
        db.Parts.Add(part);
        await db.SaveChangesAsync();
        if (row.StockQty > 0)
        {
            await ledger.ApplyStockAsync(part, part.WarehouseCode, part.LocationBin ?? "A1-01", "IMPORT", "Good", row.StockQty, 0, "IN", part.CostPrice, "IMP-INIT", "Nhập đầu kỳ từ Import");
        }
        existSkus.Add(sku);
        added++;
    }
    return Results.Ok(new { added, skipped, total = added + skipped });
}).RequireAuthorization();

// ===== Export Excel (.xlsx) & PDF (.pdf) =====
api.MapGet("/api/v1/export/parts.xlsx", async (IExportService exp, string? q, string? category, bool? lowStockOnly, CancellationToken ct) =>
{
    var bytes = await exp.ExportPartsExcelAsync(q, category, lowStockOnly, ct);
    return Results.File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"phu-tung-ton-kho-{DateTime.Now:yyyyMMdd}.xlsx");
}).RequireAuthorization();

api.MapGet("/api/v1/export/parts.pdf", async (IExportService exp, string? q, string? category, bool? lowStockOnly, CancellationToken ct) =>
{
    var bytes = await exp.ExportPartsPdfAsync(q, category, lowStockOnly, ct);
    return Results.File(bytes, "application/pdf", $"bang-gia-ton-kho-phu-tung-{DateTime.Now:yyyyMMdd}.pdf");
}).RequireAuthorization();

api.MapGet("/api/v1/export/transfers/{id}/slip.pdf", async (string id, IExportService exp, CancellationToken ct) =>
{
    var bytes = await exp.ExportTransferSlipPdfAsync(id, ct);
    return bytes is null ? Results.NotFound(new { id, error = "Không tìm thấy phiếu điều chuyển kho." })
        : Results.File(bytes, "application/pdf", $"phieu-chuyen-kho-{id}.pdf");
}).RequireAuthorization();

api.MapGet("/api/v1/export/orders/{id}/slip.pdf", async (string id, IExportService exp, CancellationToken ct) =>
{
    var bytes = await exp.ExportOrderSlipPdfAsync(id, ct);
    return bytes is null ? Results.NotFound(new { id, error = "Không tìm thấy đơn đặt phụ tùng." })
        : Results.File(bytes, "application/pdf", $"phieu-dat-phu-tung-{id}.pdf");
}).RequireAuthorization();

api.MapPost("/api/v1/export/table.xlsx", (ExportTableRequest req, IExportService exp) =>
{
    if (req.Columns is null || req.Columns.Count == 0) return Results.BadRequest(new { error = "Cần danh sách Columns." });
    return Results.File(exp.ExportTableExcel(req), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "du-lieu-phu-tung.xlsx");
}).RequireAuthorization();

api.MapPost("/api/v1/export/table.pdf", (ExportTableRequest req, IExportService exp) =>
{
    if (req.Columns is null || req.Columns.Count == 0) return Results.BadRequest(new { error = "Cần danh sách Columns." });
    return Results.File(exp.ExportTablePdf(req), "application/pdf", "du-lieu-phu-tung.pdf");
}).RequireAuthorization();

app.MapControllers();
api.MapWave2Endpoints();
api.MapPpptEndpoints();
api.MapP2Endpoints();
api.MapReplenishmentAndAuditEndpoints();
app.MapApprovalMatrixEndpoints(conn);
app.MapVinaConsentEndpoints();
app.MapVinaCopilotEndpoints();

app.MapFallbackToFile("index.html");

app.Run();

record LoginDto(string? Email, string? Password);
record RegisterOrgDto(string Name);
record ImportPartDto(string? Sku, string? Name, string? Unit, decimal Price, int StockQty);

public partial class Program { }
