using Microsoft.EntityFrameworkCore;
using MiniParts.Models;
using Serilog;

namespace MiniParts.Data;

public static class Seeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        await MigrateSqliteAutoAsync(db);
        await MigratePostgresAsync(db);

        var org = TenantContext.DefaultOrgId;
        if (!await db.Orgs.AnyAsync(o => o.Id == org))
            db.Orgs.Add(new Org { Id = org, Name = "Trung tâm Phụ tùng Chính hãng", ApiKey = "demo-parts" });

        if (!await db.Parts.AnyAsync())
        {
            var now = DateTime.Now;
            var parts = new[]
            {
                new Part { OrgId = org, Sku = "PT-OIL-5W30", OemCode = "05100-00441", Name = "Dầu động cơ tổng hợp 5W30 4L", Category = "Dầu nhớt & Hóa chất", Unit = "Chai", LocationBin = "A1-01", CostPrice = 340_000, Price = 450_000, StockQty = 200, MinStock = 40 },
                new Part { OrgId = org, Sku = "PT-FILTER-OIL", OemCode = "26300-35505", Name = "Lọc dầu động cơ chính hãng", Category = "Lọc & Bảo dưỡng", Unit = "Cái", LocationBin = "A1-05", CostPrice = 85_000, Price = 125_000, StockQty = 480, MinStock = 100 },
                new Part { OrgId = org, Sku = "PT-BRAKE-PAD", OemCode = "58101-L1A00", Name = "Bộ má phanh đĩa trước (Accent/Creta)", Category = "Hệ thống phanh", Unit = "Bộ", LocationBin = "B2-03", CostPrice = 640_000, Price = 890_000, StockQty = 12, MinStock = 15 },
                new Part { OrgId = org, Sku = "PT-AIR-FILT", OemCode = "28113-L1000", Name = "Lọc gió động cơ Tucson/SantaFe", Category = "Lọc & Bảo dưỡng", Unit = "Cái", LocationBin = "A2-02", CostPrice = 180_000, Price = 260_000, StockQty = 8, MinStock = 20 },
                new Part { OrgId = org, Sku = "PT-CABIN-FILT", OemCode = "97133-N9000", Name = "Lọc gió điều hòa than hoạt tính", Category = "Lọc & Bảo dưỡng", Unit = "Cái", LocationBin = "A2-08", CostPrice = 210_000, Price = 320_000, StockQty = 95, MinStock = 25 },
                new Part { OrgId = org, Sku = "PT-WIPER-24", OemCode = "98350-F2000", Name = "Chổi gạt mưa trước silicon 24\"", Category = "Thân vỏ & Kính", Unit = "Cặp", LocationBin = "C1-04", CostPrice = 290_000, Price = 420_000, StockQty = 6, MinStock = 12 },
                new Part { OrgId = org, Sku = "PT-SPARK-IR", OemCode = "18846-11070", Name = "Bugi Iridium tiêu chuẩn OEM", Category = "Động cơ & Đánh lửa", Unit = "Chiếc", LocationBin = "B1-07", CostPrice = 165_000, Price = 240_000, StockQty = 160, MinStock = 40 },
                new Part { OrgId = org, Sku = "PT-BATT-60AH", OemCode = "37110-1R600", Name = "Ắc quy AGM 12V-60Ah chính hãng", Category = "Điện & Khởi động", Unit = "Bình", LocationBin = "D1-01", CostPrice = 1_650_000, Price = 2_250_000, StockQty = 18, MinStock = 10 },
                new Part { OrgId = org, Sku = "PT-BELT-SER", OemCode = "25212-2GGA1", Name = "Dây curoa tổng 6PK2120", Category = "Động cơ & Đánh lửa", Unit = "Sợi", LocationBin = "B3-02", CostPrice = 390_000, Price = 580_000, StockQty = 45, MinStock = 10 },
                new Part { OrgId = org, Sku = "PT-SHOCK-FR", OemCode = "54650-S1100", Name = "Giảm xóc trước trái Santa Fe", Category = "Hệ thống treo", Unit = "Cái", LocationBin = "E1-03", CostPrice = 2_100_000, Price = 2_950_000, StockQty = 5, MinStock = 6 }
            };
            db.Parts.AddRange(parts);
            await db.SaveChangesAsync();

            foreach (var p in parts.Take(6))
            {
                db.StockMovements.Add(new StockMovement
                {
                    OrgId = org, Sku = p.Sku, PartName = p.Name, MovementType = "IN",
                    Qty = p.StockQty, BalanceAfter = p.StockQty, RefNo = "NK-INIT-2603",
                    WarehouseCode = "KHO-PT01", Note = "Nhập tồn đầu kỳ kho trung tâm", CreatedBy = "Thủ kho PT", At = now.AddDays(-7)
                });
            }

            // Seed đơn hàng đại lý B2B
            var o1 = new PartsOrder { OrgId = org, OrderNo = "PO26030101", DealerCode = "VN001", Status = PartsOrderStatus.Shipped, Total = 5_750_000m, CreatedAt = now.AddDays(-4), ConfirmedAt = now.AddDays(-3), ShippedAt = now.AddDays(-2) };
            var o2 = new PartsOrder { OrgId = org, OrderNo = "PO26030102", DealerCode = "VN002", Status = PartsOrderStatus.Confirmed, Total = 4_450_000m, CreatedAt = now.AddDays(-2), ConfirmedAt = now.AddDays(-1) };
            var o3 = new PartsOrder { OrgId = org, OrderNo = "PO26030103", DealerCode = "VN003", Status = PartsOrderStatus.Draft, Total = 3_620_000m, CreatedAt = now.AddHours(-5) };
            db.Orders.AddRange(o1, o2, o3);
            await db.SaveChangesAsync();

            db.OrderLines.AddRange(
                new PartsOrderLine { OrgId = org, OrderId = o1.Id, Sku = "PT-OIL-5W30", Name = "Dầu động cơ tổng hợp 5W30 4L", Qty = 10, UnitPrice = 450_000, LineTotal = 4_500_000 },
                new PartsOrderLine { OrgId = org, OrderId = o1.Id, Sku = "PT-FILTER-OIL", Name = "Lọc dầu động cơ chính hãng", Qty = 10, UnitPrice = 125_000, LineTotal = 1_250_000 },
                new PartsOrderLine { OrgId = org, OrderId = o2.Id, Sku = "PT-BRAKE-PAD", Name = "Bộ má phanh đĩa trước (Accent/Creta)", Qty = 5, UnitPrice = 890_000, LineTotal = 4_450_000 },
                new PartsOrderLine { OrgId = org, OrderId = o3.Id, Sku = "PT-BATT-60AH", Name = "Ắc quy AGM 12V-60Ah chính hãng", Qty = 1, UnitPrice = 2_250_000, LineTotal = 2_250_000 },
                new PartsOrderLine { OrgId = org, OrderId = o3.Id, Sku = "PT-OIL-5W30", Name = "Dầu động cơ tổng hợp 5W30 4L", Qty = 3, UnitPrice = 450_000, LineTotal = 1_350_000 }
            );
            await db.SaveChangesAsync();
        }
    }

    private static async Task MigrateSqliteAutoAsync(AppDbContext db)
    {
        if (!db.Database.IsSqlite()) return;
        var sqls = new[]
        {
            "CREATE TABLE IF NOT EXISTS StockMovements (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Sku TEXT NOT NULL, PartName TEXT NOT NULL, MovementType TEXT NOT NULL, Qty INTEGER NOT NULL, BalanceAfter INTEGER NOT NULL, RefNo TEXT, WarehouseCode TEXT NOT NULL DEFAULT 'KHO-PT01', Note TEXT, CreatedBy TEXT, At TEXT NOT NULL)",
            "CREATE INDEX IF NOT EXISTS IX_StockMovements_OrgId_Sku ON StockMovements(OrgId, Sku)",
            "ALTER TABLE Parts ADD COLUMN OemCode TEXT NULL",
            "ALTER TABLE Parts ADD COLUMN Category TEXT NOT NULL DEFAULT 'Bảo dưỡng'",
            "ALTER TABLE Parts ADD COLUMN LocationBin TEXT NULL",
            "ALTER TABLE Parts ADD COLUMN CostPrice REAL NOT NULL DEFAULT 0",
            "ALTER TABLE Parts ADD COLUMN MinStock INTEGER NOT NULL DEFAULT 10",
            "ALTER TABLE Parts ADD COLUMN UpdatedAt TEXT NOT NULL DEFAULT ''"
        };
        foreach (var s in sqls)
        {
            try { await db.Database.ExecuteSqlRawAsync(s); }
            catch (Exception ex) { Log.Debug("SQLite schema check ({Sql}): {Msg}", s, ex.Message); }
        }
    }

    private static async Task MigratePostgresAsync(AppDbContext db)
    {
        if (!db.Database.IsNpgsql()) return;
        var sqls = new[]
        {
            "CREATE TABLE IF NOT EXISTS public.\"StockMovements\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Sku\" text NOT NULL DEFAULT '', \"PartName\" text NOT NULL DEFAULT '', \"MovementType\" text NOT NULL DEFAULT 'IN', \"Qty\" integer NOT NULL DEFAULT 0, \"BalanceAfter\" integer NOT NULL DEFAULT 0, \"RefNo\" text NULL, \"WarehouseCode\" text NOT NULL DEFAULT 'KHO-PT01', \"Note\" text NULL, \"CreatedBy\" text NULL, \"At\" timestamp NOT NULL DEFAULT now())",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"OemCode\" text NULL",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"Category\" text NOT NULL DEFAULT 'Bảo dưỡng'",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"LocationBin\" text NULL",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"CostPrice\" numeric NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"MinStock\" integer NOT NULL DEFAULT 10",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"UpdatedAt\" timestamp NOT NULL DEFAULT now()"
        };
        foreach (var s in sqls)
        {
            try { await db.Database.ExecuteSqlRawAsync(s); }
            catch (Exception ex) { Log.Warning("Postgres schema migration ({Sql}): {Msg}", s, ex.Message); }
        }
    }
}
