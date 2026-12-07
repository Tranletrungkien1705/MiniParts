using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniParts.Data;
using MiniParts.Services;
using Xunit;

namespace MiniParts.Tests;

public class PartsServiceTests
{
    private static (AppDbContext db, IPartsService svc, SqliteConnection conn) NewSvc()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        db.Database.EnsureCreated();
        return (db, new PartsService(db, new TenantContext()), conn);
    }

    private static JsonElement J(object? o) => JsonSerializer.SerializeToElement(o);

    [Fact]
    public async Task StockIn_StockOut_BalanceGuard_And_StockCard()
    {
        var (_, svc, conn) = NewSvc();
        using (conn)
        {
            await svc.AddPartAsync(new AddPartDto("PT-TEST-01", "Lọc gió", "Cái", 200_000, 10, "28113-TEST", "Lọc", "A1", 150_000, 12));
            // Hiện tại StockQty=10 <= MinStock=12 -> phải có trong ReorderAlerts
            var alerts = J(await svc.ReorderAlertsAsync());
            Assert.Equal(1, alerts.GetProperty("count").GetInt32());

            // Xuất quá tồn (15 > 10) phải chặn
            await Assert.ThrowsAsync<InvalidOperationException>(() => svc.StockOutAsync("PT-TEST-01", new StockTxDto(15, "XK1")));

            // Nhập thêm 10 -> 20
            var sin = J(await svc.StockInAsync("PT-TEST-01", new StockTxDto(10, "NK1", "Nhập NCC")));
            Assert.Equal(20, sin.GetProperty("StockQty").GetInt32());

            // Xuất 6 -> còn 14
            var sout = J(await svc.StockOutAsync("PT-TEST-01", new StockTxDto(6, "XK2", "Xuất xưởng")));
            Assert.Equal(14, sout.GetProperty("StockQty").GetInt32());

            // Thẻ kho phải có đủ 3 dòng (khởi tạo + nhập + xuất)
            var card = J(await svc.StockCardAsync("PT-TEST-01", 50));
            Assert.Equal(3, card.GetProperty("count").GetInt32());
        }
    }

    [Fact]
    public async Task B2BOrder_Confirm_DeductsStock_And_Cancel_RestoresStock()
    {
        var (db, svc, conn) = NewSvc();
        using (conn)
        {
            await svc.AddPartAsync(new AddPartDto("PT-PAD-01", "Má phanh", "Bộ", 800_000, 10));
            var ord = J(await svc.CreateOrderAsync(new CreateOrderDto("VN001", new List<OrderLineDto> { new("PT-PAD-01", 4) }, "PO-T1")));
            Assert.Equal("Draft", ord.GetProperty("status").GetString());

            // Xác nhận đơn -> trừ còn 6
            var conf = J(await svc.ConfirmOrderAsync("PO-T1"));
            Assert.Equal("Confirmed", conf.GetProperty("status").GetString());
            Assert.Equal(6, (await db.Parts.FirstAsync(p => p.Sku == "PT-PAD-01")).StockQty);

            // Hủy đơn đã Confirm -> hoàn kho về 10
            var canc = J(await svc.CancelOrderAsync("PO-T1"));
            Assert.Equal("Cancelled", canc.GetProperty("status").GetString());
            Assert.Equal(10, (await db.Parts.FirstAsync(p => p.Sku == "PT-PAD-01")).StockQty);

            // Tạo đơn vượt tồn (15 > 10) -> Confirm phải chặn
            await svc.CreateOrderAsync(new CreateOrderDto("VN002", new List<OrderLineDto> { new("PT-PAD-01", 15) }, "PO-T2"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => svc.ConfirmOrderAsync("PO-T2"));
        }
    }

    [Fact]
    public async Task Seeder_IsIdempotent_AndBackfillsRichData()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        using (conn)
        {
            var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
            var db = new AppDbContext(opt);
            await Seeder.SeedAsync(db);
            await Seeder.SeedAsync(db);
            Assert.Equal(28, await db.Parts.CountAsync());
            Assert.Equal(26, await db.StockMovements.CountAsync());
            Assert.Equal(12, await db.Orders.CountAsync());
        }
    }
}
