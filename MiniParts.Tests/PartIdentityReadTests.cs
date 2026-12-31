using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Models;
using MiniParts.Services;
using Xunit;

namespace MiniParts.Tests;

public class PartIdentityReadTests
{
    private static readonly Guid A = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid B = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private static readonly Guid Missing = Guid.Parse("20000000-0000-0000-0000-000000000003");

    private static async Task<long> Changes(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT total_changes()";
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    [Theory]
    [InlineData("ok", 200)]
    [InlineData("foreign-id", 404)]
    [InlineData("foreign-scope", 404)]
    [InlineData("wrong-sku", 404)]
    [InlineData("lowercase-request", 400)]
    [InlineData("casefold-collision", 409)]
    [InlineData("whitespace-collision", 409)]
    [InlineData("no-match", 404)]
    [InlineData("empty-org", 403)]
    [InlineData("unknown-org", 403)]
    [InlineData("duplicate-marker", 400)]
    [InlineData("duplicate-id", 400)]
    [InlineData("bad-id", 400)]
    [InlineData("extra-query", 400)]
    [InlineData("path-percent", 400)]
    public async Task ExistingOptInReturnsOnlyExactIdentityOrHolds(string scenario, int status)
    {
        await using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options);
        await db.Database.EnsureCreatedAsync();
        db.Orgs.AddRange(new Org { Id = A, Name = "FX-A", ApiKey = "FX-A-KEY" },
            new Org { Id = B, Name = "FX-B", ApiKey = "FX-B-KEY" });
        db.Parts.AddRange(
            new Part { Id = 101, OrgId = A, Sku = "FX-P", Name = "FX Product A", OemCode = "OEM-A",
                Category = "FX Category", Unit = "FX Unit", WarehouseCode = "FX-W", LocationBin = "FX-BIN",
                CompatibleModels = "FX model reference", SupersededBySku = "FX-NEW",
                PreferredSupplierCode = "FX SUPPLIER", CostPrice = 987654, Price = 123456, StockQty = 777,
                ImageUrl = "https://fx.invalid/not-exposed" },
            new Part { Id = 102, OrgId = B, Sku = "FX-P", Name = "FOREIGN PART", CostPrice = 998877 });
        if (scenario == "casefold-collision")
            db.Parts.Add(new Part { Id = 103, OrgId = A, Sku = "fx-p", Name = "AMBIGUOUS" });
        if (scenario == "whitespace-collision")
            db.Parts.Add(new Part { Id = 103, OrgId = A, Sku = " FX-P ", Name = "AMBIGUOUS" });
        db.StockMovements.Add(new StockMovement { OrgId = A, Sku = "FX-P", Note = "FX SECRET NOTE", CreatedBy = "FX ACTOR",
            RefNo = "FX PRIVATE REF", UnitCost = 123456 });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA query_only=ON";
            await cmd.ExecuteNonQueryAsync();
        }
        var before = await Changes(conn);
        var org = scenario switch { "foreign-scope" => B, "empty-org" => Guid.Empty, "unknown-org" => Missing, _ => A };
        var sku = scenario switch { "lowercase-request" => "fx-p", "no-match" or "wrong-sku" => "FX-NONE", "path-percent" => "FX-%", _ => "FX-P" };
        var id = scenario == "foreign-id" ? "102" : scenario == "bad-id" ? "0" : "101";
        var query = "?projection=" + PartIdentityRead.Projection + "&expectedId=" + id;
        if (scenario == "duplicate-marker") query += "&projection=legacy";
        if (scenario == "duplicate-id") query += "&expectedId=102";
        if (scenario == "extra-query") query += "&other=ignored";
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString(query);
        var tenant = new TenantContext { OrgId = org };
        Assert.True(PartIdentityRead.Requested(context));
        var result = await PartIdentityRead.HandleAsync(context, db, tenant, sku);
        Assert.Equal(status, Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode);
        Assert.Equal("no-store", context.Response.Headers.CacheControl.ToString());
        if (status == 200)
        {
            var row = Assert.IsType<PartIdentityRead.Identity>(Assert.IsAssignableFrom<IValueHttpResult>(result).Value);
            Assert.Equal(101, row.Id); Assert.Equal("FX-P", row.Sku); Assert.Equal("FX Product A", row.Name);
            Assert.Equal("FX-BIN", row.LocationBin); Assert.Equal("FX model reference", row.CompatibleModels);
            var json = JsonSerializer.SerializeToElement(row, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.Equal(new[] { "category", "compatibleModels", "id", "locationBin", "name", "oemCode", "projection", "sku", "supersededBySku", "unit", "warehouseCode" },
                json.EnumerateObject().Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal).ToArray());
            var serialized = json.GetRawText();
            foreach (var forbidden in new[] { "FOREIGN", "987654", "123456", "777", "FX SUPPLIER", "not-exposed", "FX SECRET NOTE", "FX ACTOR", "FX PRIVATE REF", "orgId", "apiKey", "stockQty" })
                Assert.DoesNotContain(forbidden, serialized);
        }
        else if (result is IValueHttpResult value)
        {
            var raw = JsonSerializer.Serialize(value.Value);
            Assert.DoesNotContain("FOREIGN PART", raw);
            Assert.DoesNotContain("AMBIGUOUS", raw);
            Assert.DoesNotContain("FX SUPPLIER", raw);
        }
        Assert.Equal(before, await Changes(conn));
    }

    [Fact]
    public void LegacyGetAndUnknownMarkerAreNotClaimed()
    {
        var context = new DefaultHttpContext();
        Assert.False(PartIdentityRead.Requested(context));
        context.Request.QueryString = new QueryString("?projection=other");
        Assert.False(PartIdentityRead.Requested(context));
    }
}
