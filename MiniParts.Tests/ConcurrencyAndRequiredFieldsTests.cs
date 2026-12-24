using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Endpoints;
using MiniParts.Models;
using Xunit;

namespace MiniParts.Tests;

public class ConcurrencyAndRequiredFieldsTests
{
    [Fact]
    public async Task TwoWriters_SameBin_OnlyOneWins()
    {
        using var conn = new SqliteConnection("DataSource=:memory:"); conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        using var a = new AppDbContext(opt); a.Database.EnsureCreated();
        a.PartBinBalances.Add(new PartBinBalance { OrgId = Guid.NewGuid(), PartSku = "S", WarehouseCode = "K", BinCode = "B", QtyOnHand = 5 });
        await a.SaveChangesAsync();
        using var b = new AppDbContext(opt);
        var first = await a.PartBinBalances.SingleAsync(); var second = await b.PartBinBalances.SingleAsync();

        first.QtyOnHand -= 5; await a.SaveChangesAsync();
        second.QtyOnHand -= 5;

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync());
    }

    [Fact]
    public void Missing_ListsOnlyNonNullableNulls()
        => Assert.Equal(["Code"], RequiredFields.Missing(new Sample(null!, null, 0)));

    public record Sample(string Code, string? Note, int Qty);
}
