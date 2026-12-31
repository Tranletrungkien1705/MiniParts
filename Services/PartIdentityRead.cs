using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;

namespace MiniParts.Services;

/// <summary>Opt-in metadata from the existing authorized part GET. No stock, cost, vendor, media or history read.</summary>
public static class PartIdentityRead
{
    public const string Projection = "part-identity-workspace-v1";
    public const int MaxCatalogKeys = 20_000;
    public sealed record Identity(string Projection, long Id, string Sku, string? OemCode, string Name,
        string Category, string Unit, string WarehouseCode, string? LocationBin, string? CompatibleModels,
        string? SupersededBySku);

    public static bool Requested(HttpContext ctx) =>
        ctx.Request.Query["projection"].Any(x => x == Projection);

    public static async Task<IResult> HandleAsync(HttpContext ctx, AppDbContext db, ITenantContext tenant, string sku)
    {
        ctx.Response.Headers.CacheControl = "no-store";
        var query = ctx.Request.Query;
        var ids = query["expectedId"];
        if (query.Count != 2 || query["projection"].Count != 1 || ids.Count != 1 ||
            !long.TryParse(ids[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0 ||
            !Canonical(sku))
            return Results.BadRequest(new { error = "Mã định danh không hợp lệ." });

        var org = tenant.OrgId;
        if (org == Guid.Empty || !await db.Orgs.AsNoTracking().AnyAsync(o => o.Id == org, ctx.RequestAborted))
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        // Compare actual keys in invariant .NET semantics, not a provider's differing Unicode collation.
        // The bounded key-only query holds on large catalogs instead of guessing uniqueness.
        var keys = await db.Parts.AsNoTracking().Where(x => x.OrgId == org).OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.Sku }).Take(MaxCatalogKeys + 1).ToListAsync(ctx.RequestAborted);
        if (keys.Count > MaxCatalogKeys)
            return Results.Conflict(new { error = "Chưa kiểm tra được tính duy nhất của mã." });

        var matches = keys.Where(x => string.Equals(x.Sku, sku, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(x.Sku.Trim().ToUpperInvariant(), sku, StringComparison.Ordinal)).Take(2).ToArray();
        if (matches.Length > 1)
            return Results.Conflict(new { error = "Mã phụ tùng không duy nhất." });
        if (matches.Length != 1 || matches[0].Id != id || matches[0].Sku != sku)
            return Results.NotFound();

        // Recheck both native keys and effective Org when projecting the exact record. No fallback or joins.
        var data = await db.Parts.AsNoTracking().Where(x => x.OrgId == org && x.Id == id && x.Sku == sku)
            .Select(x => new Identity(Projection, x.Id, x.Sku, x.OemCode, x.Name, x.Category, x.Unit,
                x.WarehouseCode, x.LocationBin, x.CompatibleModels, x.SupersededBySku))
            .SingleOrDefaultAsync(ctx.RequestAborted);
        return data is null || tenant.OrgId != org ? Results.NotFound() : Results.Ok(data);
    }

    private static bool Canonical(string sku) => !string.IsNullOrWhiteSpace(sku) && sku.Length <= 200 &&
        sku == sku.Trim() && sku == sku.ToUpperInvariant() && sku != "." && sku != ".." &&
        !sku.Any(c => char.IsControl(c) || c is '/' or '\\' or '?' or '#' or '%');
}
