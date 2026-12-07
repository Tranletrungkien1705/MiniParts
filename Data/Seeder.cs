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
        {
            db.Orgs.Add(new Org { Id = org, Name = "Trung tâm Phụ tùng Chính hãng", ApiKey = "demo-parts" });
            await db.SaveChangesAsync();
        }

        var now = DateTime.Now;
        // 1. Seed 22 mã phụ tùng OEM thực tế (idempotent theo Sku) gồm 7 mã cảnh báo tồn thấp (StockQty <= MinStock)
        var seedParts = new[]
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
            new Part { OrgId = org, Sku = "PT-SHOCK-FR", OemCode = "54650-S1100", Name = "Giảm xóc trước trái Santa Fe", Category = "Hệ thống treo", Unit = "Cái", LocationBin = "E1-03", CostPrice = 2_100_000, Price = 2_950_000, StockQty = 5, MinStock = 6 },
            new Part { OrgId = org, Sku = "PT-BRAKE-RR", OemCode = "58302-N9A00", Name = "Bộ má phanh đĩa sau Tucson/SantaFe", Category = "Hệ thống phanh", Unit = "Bộ", LocationBin = "B2-06", CostPrice = 580_000, Price = 820_000, StockQty = 32, MinStock = 12 },
            new Part { OrgId = org, Sku = "PT-FUEL-FILT", OemCode = "31112-C1100", Name = "Lọc nhiên liệu trong bình xăng", Category = "Lọc & Bảo dưỡng", Unit = "Cái", LocationBin = "A3-01", CostPrice = 320_000, Price = 460_000, StockQty = 40, MinStock = 15 },
            new Part { OrgId = org, Sku = "PT-COOLANT-4L", OemCode = "07100-00400", Name = "Nước làm mát động cơ LLC-2 4L", Category = "Dầu nhớt & Hóa chất", Unit = "Can", LocationBin = "A1-08", CostPrice = 240_000, Price = 350_000, StockQty = 72, MinStock = 20 },
            new Part { OrgId = org, Sku = "PT-ATF-SPIV", OemCode = "04500-00115", Name = "Dầu hộp số tự động ATF SP-IV 1L", Category = "Dầu nhớt & Hóa chất", Unit = "Chai", LocationBin = "A1-10", CostPrice = 210_000, Price = 295_000, StockQty = 110, MinStock = 30 },
            new Part { OrgId = org, Sku = "PT-ROTOR-FR", OemCode = "51712-D7000", Name = "Đĩa phanh trước thông gió 305mm", Category = "Hệ thống phanh", Unit = "Cái", LocationBin = "B2-11", CostPrice = 1_150_000, Price = 1_620_000, StockQty = 7, MinStock = 8 },
            new Part { OrgId = org, Sku = "PT-PUMP-WTR", OemCode = "25100-2G500", Name = "Bơm nước làm mát động cơ 2.0", Category = "Động cơ & Đánh lửa", Unit = "Bộ", LocationBin = "B3-08", CostPrice = 980_000, Price = 1_420_000, StockQty = 14, MinStock = 6 },
            new Part { OrgId = org, Sku = "PT-O2-SENSOR", OemCode = "39210-2G200", Name = "Cảm biến oxy khí thải trước", Category = "Điện & Khởi động", Unit = "Cái", LocationBin = "D2-04", CostPrice = 1_280_000, Price = 1_790_000, StockQty = 4, MinStock = 6 },
            new Part { OrgId = org, Sku = "PT-EV-CABIN", OemCode = "97133-GI000", Name = "Lọc gió HEPA IONIQ 5", Category = "Lọc & Bảo dưỡng", Unit = "Cái", LocationBin = "A2-12", CostPrice = 420_000, Price = 590_000, StockQty = 26, MinStock = 10 },
            new Part { OrgId = org, Sku = "PT-LED-TUC", OemCode = "92101-N9100", Name = "Cụm đèn pha LED trái Tucson", Category = "Thân vỏ & Kính", Unit = "Cụm", LocationBin = "C3-01", CostPrice = 9_200_000, Price = 12_500_000, StockQty = 2, MinStock = 3 },
            new Part { OrgId = org, Sku = "PT-MIR-CRE", OemCode = "87610-BV010", Name = "Gương chiếu hậu gập điện Creta", Category = "Thân vỏ & Kính", Unit = "Cái", LocationBin = "C2-05", CostPrice = 2_450_000, Price = 3_350_000, StockQty = 9, MinStock = 4 },
            new Part { OrgId = org, Sku = "PT-LINK-STAB", OemCode = "54830-C1000", Name = "Rotuyn cân bằng trước", Category = "Hệ thống treo", Unit = "Cái", LocationBin = "E1-09", CostPrice = 380_000, Price = 540_000, StockQty = 38, MinStock = 12 },
            new Part { OrgId = org, Sku = "PT-WIPER-16", OemCode = "98360-F2000", Name = "Chổi gạt mưa bên phụ silicon 16\"", Category = "Thân vỏ & Kính", Unit = "Cái", LocationBin = "C1-05", CostPrice = 160_000, Price = 235_000, StockQty = 52, MinStock = 15 }
        };
        var existSkus = (await db.Parts.Where(p => p.OrgId == org).Select(p => p.Sku).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var newParts = seedParts.Where(p => !existSkus.Contains(p.Sku)).ToList();
        if (newParts.Count > 0) { db.Parts.AddRange(newParts); await db.SaveChangesAsync(); }

        var partsBySku = await db.Parts.Where(p => p.OrgId == org).ToDictionaryAsync(p => p.Sku, StringComparer.OrdinalIgnoreCase);

        // 2. Seed 18 giao dịch thẻ kho Nhập / Xuất (idempotent theo RefNo + Sku)
        var moveSpecs = new (string Sku, string Type, int Qty, int Bal, string RefNo, string Note, string By, int DaysAgo)[]
        {
            ("PT-OIL-5W30", "IN", 220, 220, "NK-2603-001", "Nhập lô dầu tổng hợp Shell Helix 5W-30", "Thủ kho PT", 10),
            ("PT-OIL-5W30", "OUT", -20, 200, "XK-2603-011", "Xuất xưởng bảo dưỡng nhanh Cầu Giấy", "Nguyễn Văn Hùng", 4),
            ("PT-FILTER-OIL", "IN", 500, 500, "NK-2603-001", "Nhập lô lọc dầu OEM từ kho trung tâm", "Thủ kho PT", 10),
            ("PT-FILTER-OIL", "OUT", -20, 480, "XK-2603-012", "Xuất cấp phát kỹ thuật viên ca sáng", "Trần Minh Tuấn", 3),
            ("PT-BRAKE-PAD", "IN", 20, 20, "NK-2603-002", "Nhập má phanh trước Accent/Creta", "Thủ kho PT", 9),
            ("PT-BRAKE-PAD", "OUT", -8, 12, "XK-2603-015", "Xuất thay thế RO26030101..05", "Trần Minh Tuấn", 2),
            ("PT-AIR-FILT", "IN", 24, 24, "NK-2603-003", "Nhập lọc gió động cơ Tucson/SantaFe", "Thủ kho PT", 8),
            ("PT-AIR-FILT", "OUT", -16, 8, "XK-2603-018", "Xuất bảo dưỡng 40.000 km cuối tuần", "Nguyễn Văn Hùng", 1),
            ("PT-CABIN-FILT", "IN", 100, 100, "NK-2603-003", "Nhập lọc gió điều hòa than hoạt tính", "Thủ kho PT", 8),
            ("PT-CABIN-FILT", "OUT", -5, 95, "XK-2603-019", "Xuất gói khử mùi nội thất", "Lê Đức Anh", 1),
            ("PT-WIPER-24", "IN", 18, 18, "NK-2603-004", "Nhập gạt mưa silicon 24 inch", "Thủ kho PT", 7),
            ("PT-WIPER-24", "OUT", -12, 6, "XK-2603-021", "Xuất chiến dịch chăm sóc xe mùa mưa", "CVDV Lê Thị Hương", 2),
            ("PT-SPARK-IR", "IN", 180, 180, "NK-2603-005", "Nhập bugi Iridium tiêu chuẩn", "Thủ kho PT", 6),
            ("PT-SPARK-IR", "OUT", -20, 160, "XK-2603-022", "Xuất 5 bộ thay bugi cấp 40.000 km", "Trần Minh Tuấn", 2),
            ("PT-BATT-60AH", "IN", 22, 22, "NK-2603-006", "Nhập bình ắc quy AGM 12V-60Ah", "Thủ kho PT", 5),
            ("PT-BATT-60AH", "OUT", -4, 18, "XK-2603-025", "Xuất thay ắc quy xe tại xưởng RO26030103", "Lê Đức Anh", 1),
            ("PT-COOLANT-4L", "IN", 80, 80, "NK-2603-007", "Nhập nước làm mát LLC-2 chính hãng", "Thủ kho PT", 5),
            ("PT-COOLANT-4L", "OUT", -8, 72, "XK-2603-028", "Xuất súc rửa két nước Tucson/SantaFe", "Nguyễn Văn Hùng", 1)
        };
        var existMoveKeys = (await db.StockMovements.Where(m => m.OrgId == org && m.RefNo != null).Select(m => new { m.Sku, m.RefNo }).ToListAsync())
            .Select(m => $"{m.Sku}|{m.RefNo}").ToHashSet(StringComparer.OrdinalIgnoreCase);
        var newMoves = new List<StockMovement>();
        foreach (var mv in moveSpecs)
        {
            if (!existMoveKeys.Contains($"{mv.Sku}|{mv.RefNo}") && partsBySku.TryGetValue(mv.Sku, out var p))
            {
                newMoves.Add(new StockMovement
                {
                    OrgId = org, Sku = p.Sku, PartName = p.Name, MovementType = mv.Type,
                    Qty = mv.Qty, BalanceAfter = mv.Bal, RefNo = mv.RefNo,
                    WarehouseCode = "KHO-PT01", Note = mv.Note, CreatedBy = mv.By, At = now.AddDays(-mv.DaysAgo)
                });
                existMoveKeys.Add($"{mv.Sku}|{mv.RefNo}");
            }
        }
        if (newMoves.Count > 0) { db.StockMovements.AddRange(newMoves); await db.SaveChangesAsync(); }

        // 3. Seed 6 đơn đặt phụ tùng B2B đại lý (idempotent theo OrderNo)
        var existOrderNos = (await db.Orders.Where(o => o.OrgId == org).Select(o => o.OrderNo).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var b2bSpecs = new (string OrderNo, string DealerCode, PartsOrderStatus Status, int DaysAgo, (string Sku, int Qty)[] Lines)[]
        {
            ("PO26030101", "VN001", PartsOrderStatus.Shipped, 4, new[] { ("PT-OIL-5W30", 10), ("PT-FILTER-OIL", 10) }),
            ("PO26030102", "VN002", PartsOrderStatus.Confirmed, 2, new[] { ("PT-BRAKE-PAD", 5) }),
            ("PO26030103", "VN003", PartsOrderStatus.Draft, 1, new[] { ("PT-BATT-60AH", 1), ("PT-OIL-5W30", 3) }),
            ("PO26030104", "VN001", PartsOrderStatus.Shipped, 6, new[] { ("PT-CABIN-FILT", 12), ("PT-SPARK-IR", 16) }),
            ("PO26030105", "VN002", PartsOrderStatus.Confirmed, 1, new[] { ("PT-ATF-SPIV", 12), ("PT-COOLANT-4L", 6) }),
            ("PO26030106", "VN003", PartsOrderStatus.Draft, 0, new[] { ("PT-MIR-CRE", 2), ("PT-LINK-STAB", 6) })
        };
        foreach (var os in b2bSpecs)
        {
            if (existOrderNos.Contains(os.OrderNo)) continue;
            decimal total = 0;
            var lines = new List<PartsOrderLine>();
            foreach (var (sku, qty) in os.Lines)
            {
                if (!partsBySku.TryGetValue(sku, out var p)) continue;
                var lt = p.Price * qty;
                total += lt;
                lines.Add(new PartsOrderLine { OrgId = org, Sku = p.Sku, Name = p.Name, Qty = qty, UnitPrice = p.Price, LineTotal = lt });
            }
            var ord = new PartsOrder
            {
                OrgId = org, OrderNo = os.OrderNo, DealerCode = os.DealerCode, Status = os.Status, Total = total,
                CreatedAt = now.AddDays(-os.DaysAgo),
                ConfirmedAt = os.Status is PartsOrderStatus.Confirmed or PartsOrderStatus.Shipped ? now.AddDays(-Math.Max(0, os.DaysAgo - 1)) : null,
                ShippedAt = os.Status == PartsOrderStatus.Shipped ? now.AddDays(-Math.Max(0, os.DaysAgo - 2)) : null
            };
            db.Orders.Add(ord);
            await db.SaveChangesAsync();
            foreach (var l in lines) l.OrderId = ord.Id;
            db.OrderLines.AddRange(lines);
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
