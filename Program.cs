using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MiniParts.Data;
using MiniParts.Models;
using MiniParts.Services;
using Serilog;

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

var ssoAuthority = Environment.GetEnvironmentVariable("SSO_AUTHORITY") ?? "https://minisso.onrender.com";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.Authority = ssoAuthority;
    o.RequireHttpsMetadata = ssoAuthority.StartsWith("https");
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = ssoAuthority,
        ValidateAudience = false, ValidateLifetime = true, NameClaimType = "name", RoleClaimType = "role"
    };
});
builder.Services.AddAuthorization();
builder.Services.AddFleetObs();

var app = builder.Build();
using (var scope = app.Services.CreateScope())
    await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());

app.UseFleetObs();
FleetObs.ReportLicense(ssoAuthority, "miniparts");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/whoami", (ClaimsPrincipal u) => Results.Ok(new
{
    app = "miniparts",
    sub = u.FindFirst("sub")?.Value, name = u.Identity?.Name ?? u.FindFirst("name")?.Value,
    email = u.FindFirst("email")?.Value, tenant = u.FindFirst("tenant")?.Value,
    roles = u.FindAll("role").Select(c => c.Value)
})).RequireAuthorization();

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
app.MapGet("/healthz", () => "ok");

// ===== Catalog phụ tùng =====
app.MapPost("/api/parts", async (AddPartDto dto, IPartsService svc) =>
{
    if (string.IsNullOrWhiteSpace(dto.Sku) || string.IsNullOrWhiteSpace(dto.Name))
        return Results.BadRequest(new { error = "Cần Sku và Name." });
    return Results.Ok(await svc.AddPartAsync(dto));
}).RequireAuthorization();

app.MapGet("/api/parts", async (IPartsService svc, string? q) => Results.Ok(await svc.ListPartsAsync(q))).RequireAuthorization();

app.MapPost("/api/parts/{sku}/stock", async (string sku, AdjustStockDto dto, IPartsService svc) =>
{
    var r = await svc.AdjustStockAsync(sku, dto.Delta);
    return r is null ? Results.NotFound(new { sku }) : Results.Ok(r);
}).RequireAuthorization();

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

app.MapGet("/api/orders", async (IPartsService svc, string? status, string? dealer) =>
    Results.Ok(await svc.ListOrdersAsync(status, dealer))).RequireAuthorization();

app.MapGet("/api/orders/{orderNo}", async (string orderNo, IPartsService svc) =>
{
    var r = await svc.OrderDetailAsync(orderNo);
    return r is null ? Results.NotFound(new { orderNo }) : Results.Ok(r);
}).RequireAuthorization();

app.MapPost("/api/orgs/register", async (RegisterOrgDto dto, AppDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(dto.Name)) return Results.BadRequest(new { error = "Cần Name." });
    var org = new Org { Name = dto.Name.Trim(), ApiKey = "prt_" + Guid.NewGuid().ToString("N") };
    db.Orgs.Add(org); await db.SaveChangesAsync();
    return Results.Ok(new { orgId = org.Id, apiKey = org.ApiKey });
});

// Import phụ tùng thật từ DB nguồn (dedupe theo Sku)
app.MapPost("/api/import/parts", async (List<ImportPartDto> rows, AppDbContext db) =>
{
    if (rows == null || rows.Count == 0) return Results.BadRequest(new { error = "Không có dữ liệu import." });
    int added = 0, skipped = 0;
    var orgId = TenantContext.DefaultOrgId;
    var existSkus = db.Parts.Where(p => p.OrgId == orgId).Select(p => p.Sku).ToHashSet();
    foreach (var row in rows)
    {
        if (string.IsNullOrWhiteSpace(row.Sku)) { skipped++; continue; }
        if (existSkus.Contains(row.Sku.Trim())) { skipped++; continue; }
        db.Parts.Add(new Part
        {
            OrgId = orgId, Sku = row.Sku.Trim(),
            Name = row.Name?.Trim() ?? row.Sku.Trim(),
            Unit = row.Unit?.Trim() ?? "Cái",
            Price = row.Price, StockQty = row.StockQty
        });
        added++;
    }
    await db.SaveChangesAsync();
    return Results.Ok(new { added, skipped, total = added + skipped });
});

app.Run();

record RegisterOrgDto(string Name);
record ImportPartDto(string? Sku, string? Name, string? Unit, decimal Price, int StockQty);
