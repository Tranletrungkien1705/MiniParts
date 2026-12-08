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

        await SeedRichEnterpriseDataAsync(db);
    }

    public static async Task SeedRichEnterpriseDataAsync(AppDbContext db)
    {
        var org = TenantContext.DefaultOrgId;
        var now = DateTime.Now;

        // 0A. Nhóm phụ tùng (PartCategories)
        var seedCats = new[]
        {
            new PartCategory { OrgId = org, Code = "OIL-CHEM", Name = "Dầu nhớt & Hóa chất", Description = "Dầu động cơ, dầu hộp số ATF, nước làm mát", DefaultVatRate = 10, DefaultMinStock = 25, AbcPolicy = "A" },
            new PartCategory { OrgId = org, Code = "FILT-MAINT", Name = "Lọc & Bảo dưỡng", Description = "Lọc dầu, lọc gió động cơ/điều hòa, lọc nhiên liệu", DefaultVatRate = 8, DefaultMinStock = 20, AbcPolicy = "A" },
            new PartCategory { OrgId = org, Code = "BRAKE-SYS", Name = "Hệ thống phanh", Description = "Má phanh đĩa trước/sau, đĩa phanh, dầu phanh", DefaultVatRate = 8, DefaultMinStock = 12, AbcPolicy = "A" },
            new PartCategory { OrgId = org, Code = "BODY-GLASS", Name = "Thân vỏ & Kính", Description = "Cụm đèn LED, gương chiếu hậu, gạt mưa", DefaultVatRate = 8, DefaultMinStock = 8, AbcPolicy = "B" },
            new PartCategory { OrgId = org, Code = "ENG-IGN", Name = "Động cơ & Đánh lửa", Description = "Bugi Iridium, dây curoa, bơm nước làm mát", DefaultVatRate = 8, DefaultMinStock = 15, AbcPolicy = "A" },
            new PartCategory { OrgId = org, Code = "ELEC-PWR", Name = "Điện & Khởi động", Description = "Ắc quy AGM, cảm biến oxy, TPMS", DefaultVatRate = 10, DefaultMinStock = 8, AbcPolicy = "B" },
            new PartCategory { OrgId = org, Code = "SUSP-STR", Name = "Hệ thống treo", Description = "Giảm xóc, rotuyn cân bằng, càng A", DefaultVatRate = 8, DefaultMinStock = 10, AbcPolicy = "B" },
            new PartCategory { OrgId = org, Code = "EV-ECAB", Name = "Linh kiện điện tử", Description = "Bo mạch USB-C PD, sạc GaN, mô-đun Qi", DefaultVatRate = 10, DefaultMinStock = 10, AbcPolicy = "C" },
            new PartCategory { OrgId = org, Code = "BATT-LFP", Name = "Pin & Năng lượng", Description = "Pin Lithium LiFePO4 12V/48V", DefaultVatRate = 10, DefaultMinStock = 6, AbcPolicy = "A" }
        };
        foreach (var c in seedCats)
        {
            if (!await db.PartCategories.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org && x.Code == c.Code))
                db.PartCategories.Add(c);
        }
        await db.SaveChangesAsync();

        // 0B. Kho hàng (Warehouses) & Kệ Bin
        var seedWh = new[]
        {
            new Warehouse { OrgId = org, Code = "KHO-PT01", Name = "Kho Trung tâm Hà Nội (Hub)", WarehouseType = "Hub", Address = "KCN Bắc Thăng Long, Đông Anh", Province = "Hà Nội", ManagerName = "Nguyễn Văn Hùng", Phone = "024-3888-1001", IsDefault = true, IsActive = true },
            new Warehouse { OrgId = org, Code = "KHO-PT02", Name = "Kho Chi nhánh Đà Nẵng", WarehouseType = "Branch", Address = "KCN Hòa Khánh, Liên Chiểu", Province = "Đà Nẵng", ManagerName = "Trần Minh Tuấn", Phone = "0236-377-2002", IsDefault = false, IsActive = true },
            new Warehouse { OrgId = org, Code = "KHO-PT03", Name = "Kho Phân phối TP.HCM", WarehouseType = "Branch", Address = "KCN Tân Bình, Tân Phú", Province = "TP.HCM", ManagerName = "Lê Đức Anh", Phone = "028-3812-3003", IsDefault = false, IsActive = true },
            new Warehouse { OrgId = org, Code = "KHO-XUONG", Name = "Kho Cấp phát Xưởng Dịch vụ 3S", WarehouseType = "Workshop", Address = "Cầu Giấy, Hà Nội", Province = "Hà Nội", ManagerName = "Bùi Hoàng Long", Phone = "024-3999-4004", IsDefault = false, IsActive = true }
        };
        foreach (var w in seedWh)
        {
            if (!await db.Warehouses.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org && x.Code == w.Code))
                db.Warehouses.Add(w);
        }
        await db.SaveChangesAsync();

        var seedBins = new[]
        {
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-PT01", ZoneCode = "A-Nhanh", BinCode = "A1-01", BinType = "Pick", MaxWeightKg = 800, OccupancyPct = 78, AllowHazmat = true },
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-PT01", ZoneCode = "A-Nhanh", BinCode = "A1-05", BinType = "Pick", MaxWeightKg = 500, OccupancyPct = 85, AllowHazmat = false },
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-PT01", ZoneCode = "A-Nhanh", BinCode = "A1-08", BinType = "Bulk", MaxWeightKg = 900, OccupancyPct = 62, AllowHazmat = true },
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-PT01", ZoneCode = "A-Nhanh", BinCode = "A1-10", BinType = "Pick", MaxWeightKg = 600, OccupancyPct = 70, AllowHazmat = true },
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-PT01", ZoneCode = "A-Nhanh", BinCode = "A2-02", BinType = "Pick", MaxWeightKg = 300, OccupancyPct = 28, AllowHazmat = false },
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-PT01", ZoneCode = "A-Nhanh", BinCode = "A2-08", BinType = "Pick", MaxWeightKg = 300, OccupancyPct = 64, AllowHazmat = false },
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-PT01", ZoneCode = "B-Nang", BinCode = "B2-03", BinType = "Pick", MaxWeightKg = 700, OccupancyPct = 44, AllowHazmat = false },
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-PT01", ZoneCode = "B-Nang", BinCode = "B2-06", BinType = "Pick", MaxWeightKg = 700, OccupancyPct = 55, AllowHazmat = false },
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-PT01", ZoneCode = "C-ThanVo", BinCode = "C3-01", BinType = "Bulk", MaxWeightKg = 450, OccupancyPct = 35, AllowHazmat = false },
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-PT01", ZoneCode = "D-PinDien", BinCode = "D1-01", BinType = "Pick", MaxWeightKg = 1000, OccupancyPct = 60, AllowHazmat = true },
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-PT01", ZoneCode = "D-PinDien", BinCode = "D1-08", BinType = "Pick", MaxWeightKg = 800, OccupancyPct = 40, AllowHazmat = true },
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-PT01", ZoneCode = "Q-CachLy", BinCode = "Q1-01", BinType = "Quarantine", MaxWeightKg = 500, OccupancyPct = 15, AllowHazmat = true },
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-PT02", ZoneCode = "A-Nhanh", BinCode = "DN-A1-01", BinType = "Pick", MaxWeightKg = 600, OccupancyPct = 52, AllowHazmat = false },
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-PT03", ZoneCode = "A-Nhanh", BinCode = "HCM-A1-01", BinType = "Pick", MaxWeightKg = 800, OccupancyPct = 66, AllowHazmat = true },
            new WarehouseBin { OrgId = org, WarehouseCode = "KHO-XUONG", ZoneCode = "RO-Pick", BinCode = "X1-01", BinType = "Core", MaxWeightKg = 400, OccupancyPct = 45, AllowHazmat = false }
        };
        foreach (var b in seedBins)
        {
            if (!await db.WarehouseBins.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org && x.WarehouseCode == b.WarehouseCode && x.BinCode == b.BinCode))
                db.WarehouseBins.Add(b);
        }
        await db.SaveChangesAsync();

        // 0C. Nhà cung cấp (Suppliers)
        var seedSuppliers = new[]
        {
            new Supplier { OrgId = org, Code = "NCC-MOBIS", Name = "Hyundai Mobis Parts Vietnam", TaxCode = "0108123456", SupplierType = "OEM", ContactName = "Phạm Quốc Bảo", Phone = "0903-112-233", Email = "orders@mobis-parts.vn", Address = "Quận 7, TP.HCM", PaymentTermDays = 30, LeadTimeDays = 4, RatingScore = 4.9m, OnTimeRate = 97.2m, Status = "Active" },
            new Supplier { OrgId = org, Code = "NCC-SHELL", Name = "Shell Lubricants Distribution VN", TaxCode = "0304567890", SupplierType = "Lubricant", ContactName = "Nguyễn Thị Lan", Phone = "0912-334-455", Email = "b2b@shell-lub.vn", Address = "KCN Gò Dầu, Đồng Nai", PaymentTermDays = 45, LeadTimeDays = 3, RatingScore = 4.8m, OnTimeRate = 96.5m, Status = "Active" },
            new Supplier { OrgId = org, Code = "NCC-LFP", Name = "VinaBattery LFP & AGM Power", TaxCode = "0109223344", SupplierType = "OES", ContactName = "Hoàng Anh Dũng", Phone = "0988-556-677", Email = "supply@vinabattery.vn", Address = "KCN Đình Vũ, Hải Phòng", PaymentTermDays = 30, LeadTimeDays = 7, RatingScore = 4.5m, OnTimeRate = 91.0m, Status = "Active" },
            new Supplier { OrgId = org, Code = "NCC-BOSCH", Name = "Bosch Automotive Aftermarket VN", TaxCode = "0302345678", SupplierType = "Aftermarket", ContactName = "Trần Thu Hà", Phone = "0908-778-899", Email = "aftermarket@bosch-auto.vn", Address = "KCN Long Thành, Đồng Nai", PaymentTermDays = 30, LeadTimeDays = 5, RatingScore = 4.7m, OnTimeRate = 95.0m, Status = "Active" },
            new Supplier { OrgId = org, Code = "NCC-DENSO", Name = "Denso Thermal & Ignition VN", TaxCode = "0105678901", SupplierType = "OES", ContactName = "Lê Văn Sơn", Phone = "0919-889-900", Email = "parts@denso-vn.com", Address = "KCN Thăng Long, Hà Nội", PaymentTermDays = 30, LeadTimeDays = 6, RatingScore = 4.6m, OnTimeRate = 93.4m, Status = "Active" }
        };
        foreach (var s in seedSuppliers)
        {
            if (!await db.Suppliers.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org && x.Code == s.Code))
                db.Suppliers.Add(s);
        }
        await db.SaveChangesAsync();

        // 0D. Đại lý B2B (Dealers)
        var seedDealers = new[]
        {
            new Dealer { OrgId = org, DealerCode = "VN001", Name = "Đại lý 3S Hà Nội Auto Center", TaxCode = "0101234501", DealerTier = "Tier1_3S", ContactName = "Nguyễn Hoàng Nam", Phone = "0913-100-001", Email = "parts@vn001auto.vn", Address = "Phạm Văn Đồng, Hà Nội", CreditLimit = 800_000_000m, CurrentDebt = 145_000_000m, MaxOverdueDays = 30, CreditStatus = "Normal" },
            new Dealer { OrgId = org, DealerCode = "VN002", Name = "Đại lý 3S Đà Nẵng Motors", TaxCode = "0401234502", DealerTier = "Tier1_3S", ContactName = "Trần Thị Mai", Phone = "0905-200-002", Email = "kho@vn002motors.vn", Address = "Điện Biên Phủ, Đà Nẵng", CreditLimit = 600_000_000m, CurrentDebt = 210_000_000m, MaxOverdueDays = 30, CreditStatus = "Normal" },
            new Dealer { OrgId = org, DealerCode = "VN003", Name = "Garage B2B Sài Gòn Express", TaxCode = "0301234503", DealerTier = "Tier2_Garage", ContactName = "Lê Minh Khoa", Phone = "0938-300-003", Email = "muahang@saigonexpress.vn", Address = "Quận 12, TP.HCM", CreditLimit = 300_000_000m, CurrentDebt = 265_000_000m, MaxOverdueDays = 15, CreditStatus = "Warning" },
            new Dealer { OrgId = org, DealerCode = "VN004", Name = "Showroom 3S Cần Thơ Tây Đô", TaxCode = "1801234504", DealerTier = "Tier1_3S", ContactName = "Võ Tấn Phát", Phone = "0918-400-004", Email = "parts@taydoauto.vn", Address = "Cái Răng, Cần Thơ", CreditLimit = 500_000_000m, CurrentDebt = 85_000_000m, MaxOverdueDays = 30, CreditStatus = "Normal" },
            new Dealer { OrgId = org, DealerCode = "VN005", Name = "Đội xe Vận tải Miền Bắc Fleet", TaxCode = "0109988776", DealerTier = "Fleet_B2B", ContactName = "Đỗ Quang Huy", Phone = "0977-500-005", Email = "vattu@bacfleet.vn", Address = "Gia Lâm, Hà Nội", CreditLimit = 250_000_000m, CurrentDebt = 255_000_000m, MaxOverdueDays = 15, CreditStatus = "Blocked" }
        };
        foreach (var d in seedDealers)
        {
            if (!await db.Dealers.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org && x.DealerCode == d.DealerCode))
                db.Dealers.Add(d);
        }
        await db.SaveChangesAsync();

        // 1. Backfill 28 mã phụ tùng & linh kiện thay thế (idempotent theo Sku), gồm các mã cảnh báo tồn thấp & mã chậm luân chuyển >90 ngày
        var seedParts = new[]
        {
            new Part { OrgId = org, Sku = "PT-OIL-5W30", OemCode = "05100-00441", Name = "Dầu động cơ tổng hợp 5W30 4L", Category = "Dầu nhớt & Hóa chất", Unit = "Chai", WarehouseCode = "KHO-PT01", LocationBin = "A1-01", CompatibleModels = "Accent, Creta, Tucson, SantaFe", PreferredSupplierCode = "NCC-SHELL", CostPrice = 340_000, Price = 450_000, VatRate = 10, StockQty = 200, MinStock = 40, MaxStock = 320, ReorderPoint = 60, LeadTimeDays = 3, AbcClass = "A", IsHazmat = true, LastMovedAt = now.AddDays(-2) },
            new Part { OrgId = org, Sku = "PT-FILTER-OIL", OemCode = "26300-35505", Name = "Lọc dầu động cơ chính hãng", Category = "Lọc & Bảo dưỡng", Unit = "Cái", WarehouseCode = "KHO-PT01", LocationBin = "A1-05", CompatibleModels = "Accent 1.4, Elantra, Creta", PreferredSupplierCode = "NCC-MOBIS", CostPrice = 85_000, Price = 125_000, VatRate = 8, StockQty = 480, MinStock = 100, MaxStock = 600, ReorderPoint = 140, LeadTimeDays = 4, AbcClass = "A", LastMovedAt = now.AddDays(-1) },
            new Part { OrgId = org, Sku = "PT-BRAKE-PAD", OemCode = "58101-L1A00", Name = "Bộ má phanh đĩa trước (Accent/Creta)", Category = "Hệ thống phanh", Unit = "Bộ", WarehouseCode = "KHO-PT01", LocationBin = "B2-03", CompatibleModels = "Accent 2021+, Creta 2022+", PreferredSupplierCode = "NCC-MOBIS", SupersededBySku = "PT-BRAKE-RR", CostPrice = 640_000, Price = 890_000, VatRate = 8, StockQty = 12, MinStock = 15, MaxStock = 60, ReorderPoint = 20, LeadTimeDays = 4, AbcClass = "A", LastMovedAt = now.AddDays(-2) },
            new Part { OrgId = org, Sku = "PT-AIR-FILT", OemCode = "28113-L1000", Name = "Lọc gió động cơ Tucson/SantaFe", Category = "Lọc & Bảo dưỡng", Unit = "Cái", WarehouseCode = "KHO-PT01", LocationBin = "A2-02", CompatibleModels = "Tucson NX4, SantaFe TM", PreferredSupplierCode = "NCC-MOBIS", CostPrice = 180_000, Price = 260_000, VatRate = 8, StockQty = 8, MinStock = 20, MaxStock = 80, ReorderPoint = 25, LeadTimeDays = 4, AbcClass = "A", LastMovedAt = now.AddDays(-1) },
            new Part { OrgId = org, Sku = "PT-CABIN-FILT", OemCode = "97133-N9000", Name = "Lọc gió điều hòa than hoạt tính", Category = "Lọc & Bảo dưỡng", Unit = "Cái", WarehouseCode = "KHO-PT01", LocationBin = "A2-08", CompatibleModels = "Tucson, SantaFe, Palisade", PreferredSupplierCode = "NCC-BOSCH", CostPrice = 210_000, Price = 320_000, VatRate = 8, StockQty = 95, MinStock = 25, MaxStock = 150, ReorderPoint = 35, LeadTimeDays = 5, AbcClass = "A", LastMovedAt = now.AddDays(-3) },
            new Part { OrgId = org, Sku = "PT-WIPER-24", OemCode = "98350-F2000", Name = "Chổi gạt mưa trước silicon 24\"", Category = "Thân vỏ & Kính", Unit = "Cặp", WarehouseCode = "KHO-PT01", LocationBin = "C1-04", CompatibleModels = "Elantra, Tucson, SantaFe", PreferredSupplierCode = "NCC-BOSCH", CostPrice = 290_000, Price = 420_000, VatRate = 8, StockQty = 6, MinStock = 12, MaxStock = 50, ReorderPoint = 16, LeadTimeDays = 5, AbcClass = "B", LastMovedAt = now.AddDays(-5) },
            new Part { OrgId = org, Sku = "PT-SPARK-IR", OemCode = "18846-11070", Name = "Bugi Iridium tiêu chuẩn OEM", Category = "Động cơ & Đánh lửa", Unit = "Chiếc", WarehouseCode = "KHO-PT01", LocationBin = "B1-07", CompatibleModels = "i10, Accent, Elantra 1.6", PreferredSupplierCode = "NCC-DENSO", CostPrice = 165_000, Price = 240_000, VatRate = 8, StockQty = 160, MinStock = 40, MaxStock = 240, ReorderPoint = 55, LeadTimeDays = 6, AbcClass = "A", LastMovedAt = now.AddDays(-2) },
            new Part { OrgId = org, Sku = "PT-BATT-60AH", OemCode = "37110-1R600", Name = "Ắc quy AGM 12V-60Ah chính hãng", Category = "Điện & Khởi động", Unit = "Bình", WarehouseCode = "KHO-PT01", LocationBin = "D1-01", CompatibleModels = "Accent, Creta, Stargazer", PreferredSupplierCode = "NCC-LFP", CostPrice = 1_650_000, Price = 2_250_000, VatRate = 10, StockQty = 18, MinStock = 10, MaxStock = 40, ReorderPoint = 14, LeadTimeDays = 7, AbcClass = "A", RequiresCoreReturn = true, IsHazmat = true, LastMovedAt = now.AddDays(-4) },
            new Part { OrgId = org, Sku = "PT-BELT-SER", OemCode = "25212-2GGA1", Name = "Dây curoa tổng 6PK2120", Category = "Động cơ & Đánh lửa", Unit = "Sợi", WarehouseCode = "KHO-PT01", LocationBin = "B3-02", CompatibleModels = "Tucson 2.0, Sonata, SantaFe", PreferredSupplierCode = "NCC-BOSCH", CostPrice = 390_000, Price = 580_000, VatRate = 8, StockQty = 45, MinStock = 10, MaxStock = 60, ReorderPoint = 15, LeadTimeDays = 5, AbcClass = "B", LastMovedAt = now.AddDays(-28) },
            new Part { OrgId = org, Sku = "PT-SHOCK-FR", OemCode = "54650-S1100", Name = "Giảm xóc trước trái Santa Fe", Category = "Hệ thống treo", Unit = "Cái", WarehouseCode = "KHO-PT01", LocationBin = "E1-03", CompatibleModels = "SantaFe TM 2019-2023", PreferredSupplierCode = "NCC-MOBIS", CostPrice = 2_100_000, Price = 2_950_000, VatRate = 8, StockQty = 5, MinStock = 6, MaxStock = 24, ReorderPoint = 8, LeadTimeDays = 6, AbcClass = "B", LastMovedAt = now.AddDays(-18) },
            new Part { OrgId = org, Sku = "PT-BRAKE-RR", OemCode = "58302-N9A00", Name = "Bộ má phanh đĩa sau Tucson/SantaFe", Category = "Hệ thống phanh", Unit = "Bộ", WarehouseCode = "KHO-PT01", LocationBin = "B2-06", CompatibleModels = "Tucson NX4, SantaFe", PreferredSupplierCode = "NCC-MOBIS", CostPrice = 580_000, Price = 820_000, VatRate = 8, StockQty = 32, MinStock = 12, MaxStock = 60, ReorderPoint = 16, LeadTimeDays = 4, AbcClass = "B", LastMovedAt = now.AddDays(-9) },
            new Part { OrgId = org, Sku = "PT-FUEL-FILT", OemCode = "31112-C1100", Name = "Lọc nhiên liệu trong bình xăng", Category = "Lọc & Bảo dưỡng", Unit = "Cái", WarehouseCode = "KHO-PT01", LocationBin = "A3-01", CompatibleModels = "Accent, Elantra, Kona", PreferredSupplierCode = "NCC-DENSO", CostPrice = 320_000, Price = 460_000, VatRate = 8, StockQty = 40, MinStock = 15, MaxStock = 70, ReorderPoint = 20, LeadTimeDays = 5, AbcClass = "B", LastMovedAt = now.AddDays(-105) },
            new Part { OrgId = org, Sku = "PT-COOLANT-4L", OemCode = "07100-00400", Name = "Nước làm mát động cơ LLC-2 4L", Category = "Dầu nhớt & Hóa chất", Unit = "Can", WarehouseCode = "KHO-PT01", LocationBin = "A1-08", CompatibleModels = "Tất cả dòng xe ICE & HEV", PreferredSupplierCode = "NCC-SHELL", CostPrice = 240_000, Price = 350_000, VatRate = 10, StockQty = 72, MinStock = 20, MaxStock = 140, ReorderPoint = 30, LeadTimeDays = 3, AbcClass = "A", IsHazmat = true, LastMovedAt = now.AddDays(-4) },
            new Part { OrgId = org, Sku = "PT-ATF-SPIV", OemCode = "04500-00115", Name = "Dầu hộp số tự động ATF SP-IV 1L", Category = "Dầu nhớt & Hóa chất", Unit = "Chai", WarehouseCode = "KHO-PT01", LocationBin = "A1-10", CompatibleModels = "Hộp số tự động 6AT/8AT", PreferredSupplierCode = "NCC-SHELL", CostPrice = 210_000, Price = 295_000, VatRate = 10, StockQty = 110, MinStock = 30, MaxStock = 180, ReorderPoint = 45, LeadTimeDays = 3, AbcClass = "A", IsHazmat = true, LastMovedAt = now.AddDays(-6) },
            new Part { OrgId = org, Sku = "PT-ROTOR-FR", OemCode = "51712-D7000", Name = "Đĩa phanh trước thông gió 305mm", Category = "Hệ thống phanh", Unit = "Cái", WarehouseCode = "KHO-PT01", LocationBin = "B2-11", CompatibleModels = "Tucson TL/NX4", PreferredSupplierCode = "NCC-BOSCH", CostPrice = 1_150_000, Price = 1_620_000, VatRate = 8, StockQty = 7, MinStock = 8, MaxStock = 32, ReorderPoint = 10, LeadTimeDays = 5, AbcClass = "B", LastMovedAt = now.AddDays(-22) },
            new Part { OrgId = org, Sku = "PT-PUMP-WTR", OemCode = "25100-2G500", Name = "Bơm nước làm mát động cơ 2.0", Category = "Động cơ & Đánh lửa", Unit = "Bộ", WarehouseCode = "KHO-PT01", LocationBin = "B3-08", CompatibleModels = "Elantra 2.0, Tucson 2.0", PreferredSupplierCode = "NCC-DENSO", CostPrice = 980_000, Price = 1_420_000, VatRate = 8, StockQty = 14, MinStock = 6, MaxStock = 30, ReorderPoint = 8, LeadTimeDays = 6, AbcClass = "B", LastMovedAt = now.AddDays(-118) },
            new Part { OrgId = org, Sku = "PT-O2-SENSOR", OemCode = "39210-2G200", Name = "Cảm biến oxy khí thải trước", Category = "Điện & Khởi động", Unit = "Cái", WarehouseCode = "KHO-PT01", LocationBin = "D2-04", CompatibleModels = "Tucson, Sonata, SantaFe", PreferredSupplierCode = "NCC-DENSO", CostPrice = 1_280_000, Price = 1_790_000, VatRate = 10, StockQty = 4, MinStock = 6, MaxStock = 24, ReorderPoint = 8, LeadTimeDays = 6, AbcClass = "B", LastMovedAt = now.AddDays(-15) },
            new Part { OrgId = org, Sku = "PT-EV-CABIN", OemCode = "97133-GI000", Name = "Lọc gió HEPA IONIQ 5", Category = "Lọc & Bảo dưỡng", Unit = "Cái", WarehouseCode = "KHO-PT02", LocationBin = "DN-A1-01", CompatibleModels = "IONIQ 5, IONIQ 6", PreferredSupplierCode = "NCC-MOBIS", CostPrice = 420_000, Price = 590_000, VatRate = 8, StockQty = 26, MinStock = 10, MaxStock = 50, ReorderPoint = 14, LeadTimeDays = 5, AbcClass = "C", LastMovedAt = now.AddDays(-98) },
            new Part { OrgId = org, Sku = "PT-LED-TUC", OemCode = "92101-N9100", Name = "Cụm đèn pha LED trái Tucson", Category = "Thân vỏ & Kính", Unit = "Cụm", WarehouseCode = "KHO-PT01", LocationBin = "C3-01", CompatibleModels = "Tucson NX4 2022+", PreferredSupplierCode = "NCC-MOBIS", CostPrice = 9_200_000, Price = 12_500_000, VatRate = 8, StockQty = 2, MinStock = 3, MaxStock = 10, ReorderPoint = 4, LeadTimeDays = 7, AbcClass = "A", RequiresCoreReturn = true, LastMovedAt = now.AddDays(-12) },
            new Part { OrgId = org, Sku = "PT-MIR-CRE", OemCode = "87610-BV010", Name = "Gương chiếu hậu gập điện Creta", Category = "Thân vỏ & Kính", Unit = "Cái", WarehouseCode = "KHO-PT01", LocationBin = "C2-05", CompatibleModels = "Creta 2022+", PreferredSupplierCode = "NCC-MOBIS", CostPrice = 2_450_000, Price = 3_350_000, VatRate = 8, StockQty = 9, MinStock = 4, MaxStock = 20, ReorderPoint = 6, LeadTimeDays = 5, AbcClass = "C", LastMovedAt = now.AddDays(-142) },
            new Part { OrgId = org, Sku = "PT-LINK-STAB", OemCode = "54830-C1000", Name = "Rotuyn cân bằng trước", Category = "Hệ thống treo", Unit = "Cái", WarehouseCode = "KHO-PT01", LocationBin = "E1-09", CompatibleModels = "Elantra, Tucson, Sonata", PreferredSupplierCode = "NCC-BOSCH", CostPrice = 380_000, Price = 540_000, VatRate = 8, StockQty = 38, MinStock = 12, MaxStock = 70, ReorderPoint = 18, LeadTimeDays = 5, AbcClass = "C", LastMovedAt = now.AddDays(-45) },
            new Part { OrgId = org, Sku = "PT-WIPER-16", OemCode = "98360-F2000", Name = "Chổi gạt mưa bên phụ silicon 16\"", Category = "Thân vỏ & Kính", Unit = "Cái", WarehouseCode = "KHO-PT03", LocationBin = "HCM-A1-01", CompatibleModels = "i10, Accent, Creta", PreferredSupplierCode = "NCC-BOSCH", CostPrice = 160_000, Price = 235_000, VatRate = 8, StockQty = 52, MinStock = 15, MaxStock = 90, ReorderPoint = 20, LeadTimeDays = 4, AbcClass = "C", LastMovedAt = now.AddDays(-33) },
            new Part { OrgId = org, Sku = "PT-USBC-BOARD", OemCode = "96120-GI500", Name = "Bo mạch nguồn USB-C PD 65W thay thế", Category = "Linh kiện điện tử", Unit = "Bo mạch", WarehouseCode = "KHO-PT01", LocationBin = "D3-01", CompatibleModels = "IONIQ 5, SantaFe MX5", PreferredSupplierCode = "NCC-MOBIS", CostPrice = 720_000, Price = 1_050_000, VatRate = 10, StockQty = 4, MinStock = 10, MaxStock = 40, ReorderPoint = 12, LeadTimeDays = 5, AbcClass = "B", LastMovedAt = now.AddDays(-6) },
            new Part { OrgId = org, Sku = "PT-LITHIUM-PACK", OemCode = "37510-LFP45", Name = "Pin Lithium thay thế 12V-45Ah LiFePO4", Category = "Pin & Năng lượng", Unit = "Khối", WarehouseCode = "KHO-PT01", LocationBin = "D1-08", CompatibleModels = "HEV / PHEV / EV Auxiliary", PreferredSupplierCode = "NCC-LFP", CostPrice = 3_850_000, Price = 5_200_000, VatRate = 10, StockQty = 3, MinStock = 6, MaxStock = 20, ReorderPoint = 8, LeadTimeDays = 7, AbcClass = "A", RequiresCoreReturn = true, IsHazmat = true, LastMovedAt = now.AddDays(-7) },
            new Part { OrgId = org, Sku = "PT-GAN-CHARGER", OemCode = "95440-GAN100", Name = "Củ sạc nhanh GaN 100W đa cổng trên xe", Category = "Linh kiện điện tử", Unit = "Cái", WarehouseCode = "KHO-PT03", LocationBin = "HCM-A1-01", CompatibleModels = "Đa dòng xe 12V/USB-C", PreferredSupplierCode = "NCC-MOBIS", CostPrice = 490_000, Price = 750_000, VatRate = 10, StockQty = 7, MinStock = 15, MaxStock = 60, ReorderPoint = 18, LeadTimeDays = 5, AbcClass = "C", LastMovedAt = now.AddDays(-5) },
            new Part { OrgId = org, Sku = "PT-HEPA-PRO", OemCode = "97133-HEPA13", Name = "Bộ lọc HEPA H13 khử bụi mịn PM2.5", Category = "Lọc & Bảo dưỡng", Unit = "Bộ", WarehouseCode = "KHO-PT01", LocationBin = "A2-15", CompatibleModels = "Tucson, SantaFe, Palisade", PreferredSupplierCode = "NCC-BOSCH", CostPrice = 380_000, Price = 560_000, VatRate = 8, StockQty = 35, MinStock = 12, MaxStock = 70, ReorderPoint = 16, LeadTimeDays = 4, AbcClass = "B", LastMovedAt = now.AddDays(-4) },
            new Part { OrgId = org, Sku = "PT-TPMS-SENS", OemCode = "52940-L1100", Name = "Cảm biến áp suất lốp TPMS van trong 433MHz", Category = "Điện & Khởi động", Unit = "Cái", WarehouseCode = "KHO-PT01", LocationBin = "D2-09", CompatibleModels = "Accent, Creta, Tucson, SantaFe", PreferredSupplierCode = "NCC-DENSO", CostPrice = 520_000, Price = 790_000, VatRate = 10, StockQty = 5, MinStock = 10, MaxStock = 40, ReorderPoint = 12, LeadTimeDays = 6, AbcClass = "B", LastMovedAt = now.AddDays(-3) },
            new Part { OrgId = org, Sku = "PT-WLS-MOD", OemCode = "95550-N9200", Name = "Mô-đun sạc không dây Qi 15W bảng điều khiển", Category = "Linh kiện điện tử", Unit = "Cụm", WarehouseCode = "KHO-PT01", LocationBin = "D3-07", CompatibleModels = "Tucson, Creta, Stargazer", PreferredSupplierCode = "NCC-MOBIS", CostPrice = 1_120_000, Price = 1_650_000, VatRate = 10, StockQty = 16, MinStock = 8, MaxStock = 30, ReorderPoint = 10, LeadTimeDays = 5, AbcClass = "C", LastMovedAt = now.AddDays(-210) }
        };
        foreach (var p in seedParts)
        {
            if (!await db.Parts.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org && x.Sku == p.Sku))
                db.Parts.Add(p);
        }
        await db.SaveChangesAsync();

        var partsBySku = await db.Parts.IgnoreQueryFilters()
            .Where(p => p.OrgId == org)
            .ToDictionaryAsync(p => p.Sku, StringComparer.OrdinalIgnoreCase);

        // 2. Backfill 26 giao dịch thẻ kho Nhập NCC / Xuất xưởng / Điều chuyển (idempotent theo RefNo + Sku)
        var moveSpecs = new (string Sku, string Type, int Qty, int Bal, string RefNo, string Wh, string Note, string By, int DaysAgo)[]
        {
            ("PT-OIL-5W30", "IN", 220, 220, "NK-2603-001", "KHO-PT01", "Nhập lô dầu tổng hợp Shell Helix 5W-30 từ NCC", "Thủ kho PT", 10),
            ("PT-OIL-5W30", "OUT", -20, 200, "XK-2603-011", "KHO-PT01", "Xuất xưởng bảo dưỡng nhanh Cầu Giấy", "Nguyễn Văn Hùng", 4),
            ("PT-FILTER-OIL", "IN", 500, 500, "NK-2603-001", "KHO-PT01", "Nhập lô lọc dầu OEM từ kho trung tâm", "Thủ kho PT", 10),
            ("PT-FILTER-OIL", "OUT", -20, 480, "XK-2603-012", "KHO-PT01", "Xuất cấp phát kỹ thuật viên ca sáng", "Trần Minh Tuấn", 3),
            ("PT-BRAKE-PAD", "IN", 20, 20, "NK-2603-002", "KHO-PT01", "Nhập má phanh trước Accent/Creta", "Thủ kho PT", 9),
            ("PT-BRAKE-PAD", "OUT", -8, 12, "XK-2603-015", "KHO-PT01", "Xuất thay thế RO26030101..05", "Trần Minh Tuấn", 2),
            ("PT-AIR-FILT", "IN", 24, 24, "NK-2603-003", "KHO-PT01", "Nhập lọc gió động cơ Tucson/SantaFe", "Thủ kho PT", 8),
            ("PT-AIR-FILT", "OUT", -16, 8, "XK-2603-018", "KHO-PT01", "Xuất bảo dưỡng 40.000 km cuối tuần", "Nguyễn Văn Hùng", 1),
            ("PT-CABIN-FILT", "IN", 100, 100, "NK-2603-003", "KHO-PT01", "Nhập lọc gió điều hòa than hoạt tính", "Thủ kho PT", 8),
            ("PT-CABIN-FILT", "OUT", -5, 95, "XK-2603-019", "KHO-PT01", "Xuất gói khử mùi nội thất", "Lê Đức Anh", 1),
            ("PT-WIPER-24", "IN", 18, 18, "NK-2603-004", "KHO-PT01", "Nhập gạt mưa silicon 24 inch", "Thủ kho PT", 7),
            ("PT-WIPER-24", "OUT", -12, 6, "XK-2603-021", "KHO-PT01", "Xuất chiến dịch chăm sóc xe mùa mưa", "CVDV Lê Thị Hương", 2),
            ("PT-SPARK-IR", "IN", 180, 180, "NK-2603-005", "KHO-PT01", "Nhập bugi Iridium tiêu chuẩn", "Thủ kho PT", 6),
            ("PT-SPARK-IR", "OUT", -20, 160, "XK-2603-022", "KHO-PT01", "Xuất 5 bộ thay bugi cấp 40.000 km", "Trần Minh Tuấn", 2),
            ("PT-BATT-60AH", "IN", 22, 22, "NK-2603-006", "KHO-PT01", "Nhập bình ắc quy AGM 12V-60Ah", "Thủ kho PT", 5),
            ("PT-BATT-60AH", "OUT", -4, 18, "XK-2603-025", "KHO-PT01", "Xuất thay ắc quy xe tại xưởng RO26030103", "Lê Đức Anh", 1),
            ("PT-COOLANT-4L", "IN", 80, 80, "NK-2603-007", "KHO-PT01", "Nhập nước làm mát LLC-2 chính hãng", "Thủ kho PT", 5),
            ("PT-COOLANT-4L", "OUT", -8, 72, "XK-2603-028", "KHO-PT01", "Xuất súc rửa két nước Tucson/SantaFe", "Nguyễn Văn Hùng", 1),
            ("PT-USBC-BOARD", "IN", 12, 12, "NK-NCC-260308", "KHO-PT01", "Nhập bo mạch nguồn USB-C PD 65W từ NCC Mobis", "Thủ kho PT", 6),
            ("PT-USBC-BOARD", "OUT", -8, 4, "DC-DL-260301", "KHO-PT02", "Điều chuyển liên đại lý sang VN002", "Điều vận kho", 2),
            ("PT-LITHIUM-PACK", "IN", 8, 8, "NK-NCC-260309", "KHO-PT01", "Nhập lô Pin Lithium 12V-45Ah LiFePO4", "Thủ kho PT", 7),
            ("PT-LITHIUM-PACK", "OUT", -5, 3, "XK-2603-031", "KHO-PT01", "Xuất bảo hành đổi mới pin phụ cho xe EV", "Bùi Hoàng Long", 1),
            ("PT-GAN-CHARGER", "IN", 20, 20, "NK-NCC-260310", "KHO-PT01", "Nhập củ sạc nhanh GaN 100W phụ kiện", "Thủ kho PT", 5),
            ("PT-GAN-CHARGER", "OUT", -13, 7, "DC-DL-260302", "KHO-PT03", "Điều chuyển sang showroom TP.HCM", "Điều vận kho", 1),
            ("PT-HEPA-PRO", "IN", 45, 45, "NK-NCC-260311", "KHO-PT01", "Nhập bộ lọc HEPA H13 PM2.5 chính hãng", "Thủ kho PT", 4),
            ("PT-TPMS-SENS", "OUT", -6, 5, "XK-2603-035", "KHO-PT01", "Xuất thay cảm biến áp suất lốp TPMS", "Ngô Minh Quân", 1)
        };
        foreach (var mv in moveSpecs)
        {
            if (!await db.StockMovements.IgnoreQueryFilters().AnyAsync(m => m.OrgId == org && m.Sku == mv.Sku && m.RefNo == mv.RefNo)
                && partsBySku.TryGetValue(mv.Sku, out var p))
            {
                db.StockMovements.Add(new StockMovement
                {
                    OrgId = org, Sku = p.Sku, PartName = p.Name, MovementType = mv.Type,
                    Qty = mv.Qty, BalanceAfter = mv.Bal, UnitCost = p.CostPrice, RefNo = mv.RefNo,
                    WarehouseCode = mv.Wh, BinCode = p.LocationBin, Note = mv.Note, CreatedBy = mv.By, At = now.AddDays(-mv.DaysAgo)
                });
            }
        }
        await db.SaveChangesAsync();

        // 3. Backfill 12 Đơn B2B Đại lý (idempotent theo OrderNo)
        var b2bSpecs = new (string OrderNo, string DealerCode, PartsOrderStatus Status, int DaysAgo, (string Sku, int Qty)[] Lines)[]
        {
            ("PO26030101", "VN001", PartsOrderStatus.Shipped, 4, [("PT-OIL-5W30", 10), ("PT-FILTER-OIL", 10)]),
            ("PO26030102", "VN002", PartsOrderStatus.Confirmed, 2, [("PT-BRAKE-PAD", 5)]),
            ("PO26030103", "VN003", PartsOrderStatus.Draft, 1, [("PT-BATT-60AH", 1), ("PT-OIL-5W30", 3)]),
            ("PO26030104", "VN001", PartsOrderStatus.Shipped, 6, [("PT-CABIN-FILT", 12), ("PT-SPARK-IR", 16)]),
            ("PO26030105", "VN002", PartsOrderStatus.Confirmed, 1, [("PT-ATF-SPIV", 12), ("PT-COOLANT-4L", 6)]),
            ("PO26030106", "VN003", PartsOrderStatus.Draft, 0, [("PT-MIR-CRE", 2), ("PT-LINK-STAB", 6)]),
            ("PO26030107", "VN004", PartsOrderStatus.Confirmed, 2, [("PT-USBC-BOARD", 4), ("PT-GAN-CHARGER", 5)]),
            ("PO26030108", "VN001", PartsOrderStatus.Shipped, 5, [("PT-OIL-5W30", 20), ("PT-COOLANT-4L", 10)]),
            ("PO26030109", "VN004", PartsOrderStatus.Draft, 1, [("PT-LITHIUM-PACK", 2), ("PT-TPMS-SENS", 4)]),
            ("PO26030110", "VN002", PartsOrderStatus.Shipped, 3, [("PT-HEPA-PRO", 10), ("PT-WIPER-16", 8)]),
            ("PO26030111", "VN004", PartsOrderStatus.Confirmed, 1, [("PT-WLS-MOD", 4), ("PT-BRAKE-RR", 6)]),
            ("PO26030112", "VN005", PartsOrderStatus.Cancelled, 4, [("PT-LED-TUC", 2)])
        };
        foreach (var os in b2bSpecs)
        {
            if (await db.Orders.IgnoreQueryFilters().AnyAsync(o => o.OrgId == org && o.OrderNo == os.OrderNo)) continue;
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

        // 4. Đơn mua hàng NCC (PurchaseOrders)
        var poSpecs = new (string PoNo, string SupCode, string SupName, string Wh, PurchaseOrderStatus Status, bool Auto, int DaysAgo, (string Sku, int OrdQty, int RecQty, decimal Cost)[] Lines)[]
        {
            ("PO-NCC-260301", "NCC-MOBIS", "Hyundai Mobis Parts Vietnam", "KHO-PT01", PurchaseOrderStatus.Ordered, true, 3, [("PT-BRAKE-PAD", 30, 0, 640_000), ("PT-AIR-FILT", 40, 0, 180_000)]),
            ("PO-NCC-260302", "NCC-LFP", "VinaBattery LFP & AGM Power", "KHO-PT01", PurchaseOrderStatus.PartiallyReceived, true, 5, [("PT-LITHIUM-PACK", 10, 4, 3_850_000), ("PT-BATT-60AH", 15, 10, 1_650_000)]),
            ("PO-NCC-260303", "NCC-SHELL", "Shell Lubricants Distribution VN", "KHO-PT01", PurchaseOrderStatus.Received, false, 8, [("PT-OIL-5W30", 80, 80, 340_000), ("PT-COOLANT-4L", 40, 40, 240_000)]),
            ("PO-NCC-260304", "NCC-DENSO", "Denso Thermal & Ignition VN", "KHO-PT01", PurchaseOrderStatus.Draft, true, 1, [("PT-O2-SENSOR", 12, 0, 1_280_000), ("PT-TPMS-SENS", 24, 0, 520_000)])
        };
        foreach (var ps in poSpecs)
        {
            if (await db.PurchaseOrders.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org && x.PoNo == ps.PoNo)) continue;
            decimal sub = 0, vat = 0;
            var lines = new List<PurchaseOrderLine>();
            foreach (var (sku, oq, rq, cost) in ps.Lines)
            {
                if (!partsBySku.TryGetValue(sku, out var p)) continue;
                var lt = cost * oq;
                sub += lt;
                vat += Math.Round(lt * p.VatRate / 100m, 0);
                lines.Add(new PurchaseOrderLine { OrgId = org, Sku = p.Sku, PartName = p.Name, Unit = p.Unit, OrderedQty = oq, ReceivedQty = rq, UnitCost = cost, VatRate = p.VatRate, LineTotal = lt });
            }
            var po = new PurchaseOrder
            {
                OrgId = org, PoNo = ps.PoNo, SupplierCode = ps.SupCode, SupplierName = ps.SupName,
                WarehouseCode = ps.Wh, Status = ps.Status, IsAutoReorder = ps.Auto,
                Subtotal = sub, VatTotal = vat, GrandTotal = sub + vat,
                Note = ps.Auto ? "Tạo tự động từ cảnh báo Min/Max ROP" : "Đơn nhập định kỳ theo kế hoạch tháng",
                ExpectedDate = now.AddDays(4 - ps.DaysAgo), CreatedBy = "Quản lý Mua hàng",
                CreatedAt = now.AddDays(-ps.DaysAgo),
                ApprovedAt = ps.Status >= PurchaseOrderStatus.Approved && ps.Status != PurchaseOrderStatus.Cancelled ? now.AddDays(-Math.Max(0, ps.DaysAgo - 1)) : null,
                OrderedAt = ps.Status >= PurchaseOrderStatus.Ordered && ps.Status != PurchaseOrderStatus.Cancelled ? now.AddDays(-Math.Max(0, ps.DaysAgo - 1)) : null,
                ReceivedAt = ps.Status == PurchaseOrderStatus.Received ? now.AddDays(-1) : null
            };
            db.PurchaseOrders.Add(po);
            await db.SaveChangesAsync();
            foreach (var l in lines) l.PurchaseOrderId = po.Id;
            db.PurchaseOrderLines.AddRange(lines);
            await db.SaveChangesAsync();
        }

        // 5. Phiếu lĩnh phụ tùng Xưởng RO (WorkshopRequisitions)
        var wrSpecs = new (string ReqNo, string RoNo, string Vin, string Plate, string Model, string Adv, string Tech, string Prio, WorkshopReqStatus Status, int DaysAgo, (string Sku, int ReqQty, int ResQty, int IssQty, int RetQty)[] Lines)[]
        {
            ("REQ-RO-001", "RO26030101", "RLHFE1650NY100234", "30H-882.19", "Tucson NX4 2.0", "Lê Thị Hương", "Nguyễn Văn Hùng", "PM", WorkshopReqStatus.Issued, 2, [("PT-OIL-5W30", 2, 0, 2, 0), ("PT-FILTER-OIL", 1, 0, 1, 0)]),
            ("REQ-RO-002", "RO26030102", "KMHJB81DBNU045612", "30K-451.08", "SantaFe TM 2.2D", "Lê Thị Hương", "Trần Minh Tuấn", "VOR", WorkshopReqStatus.Reserved, 1, [("PT-SHOCK-FR", 2, 2, 0, 0), ("PT-BRAKE-RR", 1, 1, 0, 0)]),
            ("REQ-RO-003", "RO26030103", "RLHGN2850PY201988", "29A-915.66", "IONIQ 5 Prestige", "Phạm Minh Đức", "Bùi Hoàng Long", "VOR", WorkshopReqStatus.Requested, 0, [("PT-LITHIUM-PACK", 1, 0, 0, 0), ("PT-USBC-BOARD", 1, 0, 0, 0)]),
            ("REQ-RO-004", "RO26030104", "KMHCT41DBLU309112", "30F-772.40", "Accent 1.4 AT", "Phạm Minh Đức", "Lê Đức Anh", "PM", WorkshopReqStatus.ReturnedUnused, 3, [("PT-SPARK-IR", 4, 0, 4, 1), ("PT-CABIN-FILT", 1, 0, 1, 0)])
        };
        foreach (var ws in wrSpecs)
        {
            if (await db.WorkshopRequisitions.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org && x.ReqNo == ws.ReqNo)) continue;
            decimal tc = 0, ts = 0;
            var lines = new List<WorkshopReqLine>();
            foreach (var (sku, rq, rsv, iss, ret) in ws.Lines)
            {
                if (!partsBySku.TryGetValue(sku, out var p)) continue;
                tc += p.CostPrice * rq;
                ts += p.Price * rq;
                lines.Add(new WorkshopReqLine
                {
                    OrgId = org, Sku = p.Sku, PartName = p.Name, Unit = p.Unit, LocationBin = p.LocationBin,
                    RequestedQty = rq, ReservedQty = rsv, IssuedQty = iss, ReturnedQty = ret,
                    UnitCost = p.CostPrice, UnitPrice = p.Price, RequiresCoreReturn = p.RequiresCoreReturn
                });
            }
            var wr = new WorkshopRequisition
            {
                OrgId = org, ReqNo = ws.ReqNo, RoNo = ws.RoNo, Vin = ws.Vin, LicensePlate = ws.Plate,
                VehicleModel = ws.Model, AdvisorName = ws.Adv, TechnicianName = ws.Tech, Priority = ws.Prio,
                WarehouseCode = "KHO-PT01", Status = ws.Status, TotalCost = tc, TotalSell = ts,
                CreatedAt = now.AddDays(-ws.DaysAgo),
                ReservedAt = ws.Status >= WorkshopReqStatus.Reserved && ws.Status != WorkshopReqStatus.Cancelled ? now.AddDays(-ws.DaysAgo).AddMinutes(15) : null,
                IssuedAt = ws.Status is WorkshopReqStatus.Issued or WorkshopReqStatus.ReturnedUnused ? now.AddDays(-ws.DaysAgo).AddMinutes(40) : null,
                ReturnedAt = ws.Status == WorkshopReqStatus.ReturnedUnused ? now.AddDays(-ws.DaysAgo).AddHours(3) : null
            };
            db.WorkshopRequisitions.Add(wr);
            await db.SaveChangesAsync();
            foreach (var l in lines) l.RequisitionId = wr.Id;
            db.WorkshopReqLines.AddRange(lines);
            await db.SaveChangesAsync();
        }

        // Sync ReservedQty on Parts from active Reserved WorkshopRequisitions
        var reservedBySku = await db.WorkshopReqLines.IgnoreQueryFilters()
            .Where(l => l.OrgId == org && l.ReservedQty > 0)
            .GroupBy(l => l.Sku)
            .Select(g => new { Sku = g.Key, Qty = g.Sum(x => x.ReservedQty) })
            .ToListAsync();
        foreach (var r in reservedBySku)
        {
            if (partsBySku.TryGetValue(r.Sku, out var p) && p.ReservedQty == 0)
                p.ReservedQty = r.Qty;
        }
        await db.SaveChangesAsync();

        // 6. Điều chuyển liên kho (StockTransfers)
        var trSpecs = new (string TrNo, string FromWh, string ToWh, string Carrier, string Track, StockTransferStatus Status, int DaysAgo, string? DiscNote, (string Sku, int Sent, int Rec, int Dmg)[] Lines)[]
        {
            ("TRF-WH-260301", "KHO-PT01", "KHO-PT02", "Vận tải Bắc Trung Nam", "VT-881022", StockTransferStatus.InTransit, 1, null, [("PT-CABIN-FILT", 15, 0, 0), ("PT-SPARK-IR", 20, 0, 0)]),
            ("TRF-WH-260302", "KHO-PT01", "KHO-PT03", "Chành xe Express", "CX-441902", StockTransferStatus.Received, 4, null, [("PT-HEPA-PRO", 10, 10, 0), ("PT-OIL-5W30", 12, 12, 0)]),
            ("TRF-WH-260303", "KHO-PT01", "KHO-PT02", "Vận tải Bắc Trung Nam", "VT-881009", StockTransferStatus.Discrepancy, 6, "Thiếu 1 bộ lọc dầu do rách thùng ngoài", [("PT-FILTER-OIL", 25, 24, 1)])
        };
        foreach (var ts in trSpecs)
        {
            if (await db.StockTransfers.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org && x.TransferNo == ts.TrNo)) continue;
            decimal val = 0;
            var lines = new List<StockTransferLine>();
            foreach (var (sku, sent, rec, dmg) in ts.Lines)
            {
                if (!partsBySku.TryGetValue(sku, out var p)) continue;
                var lv = p.CostPrice * sent;
                val += lv;
                lines.Add(new StockTransferLine { OrgId = org, Sku = p.Sku, PartName = p.Name, Unit = p.Unit, SentQty = sent, ReceivedQty = rec, DamagedQty = dmg, UnitCost = p.CostPrice, LineValue = lv });
            }
            var tr = new StockTransfer
            {
                OrgId = org, TransferNo = ts.TrNo, FromWarehouseCode = ts.FromWh, ToWarehouseCode = ts.ToWh,
                CarrierName = ts.Carrier, TrackingNo = ts.Track, Status = ts.Status, TotalValue = val,
                DiscrepancyNote = ts.DiscNote, CreatedBy = "Điều vận kho",
                CreatedAt = now.AddDays(-ts.DaysAgo),
                DispatchedAt = ts.Status != StockTransferStatus.Draft && ts.Status != StockTransferStatus.Cancelled ? now.AddDays(-ts.DaysAgo).AddHours(2) : null,
                ReceivedAt = ts.Status is StockTransferStatus.Received or StockTransferStatus.Discrepancy ? now.AddDays(-Math.Max(0, ts.DaysAgo - 2)) : null
            };
            db.StockTransfers.Add(tr);
            await db.SaveChangesAsync();
            foreach (var l in lines) l.TransferId = tr.Id;
            db.StockTransferLines.AddRange(lines);
            await db.SaveChangesAsync();
        }

        // 7. Kiểm kê chu kỳ (CycleCountSheets)
        if (!await db.CycleCountSheets.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org))
        {
            var cc1Lines = new[] { ("PT-OIL-5W30", 200, 200, ""), ("PT-FILTER-OIL", 480, 478, "Hao hụt mẫu trưng bày"), ("PT-BRAKE-PAD", 12, 12, "") };
            var cc1 = new CycleCountSheet
            {
                OrgId = org, CountNo = "CC-2603-01", WarehouseCode = "KHO-PT01", AbcScope = "A", BlindCount = true,
                Status = CycleCountStatus.Approved, Note = "Kiểm kê định kỳ nhóm A tháng 03", CreatedBy = "Thủ kho PT",
                ApprovedBy = "Trưởng kho", CreatedAt = now.AddDays(-7), SubmittedAt = now.AddDays(-6), ApprovedAt = now.AddDays(-6)
            };
            var l1 = new List<CycleCountLine>();
            foreach (var (sku, sys, cnt, rsn) in cc1Lines)
            {
                if (!partsBySku.TryGetValue(sku, out var p)) continue;
                var vq = cnt - sys;
                var vv = vq * p.CostPrice;
                cc1.TotalSystemQty += sys; cc1.TotalCountedQty += cnt; cc1.TotalVarianceQty += vq; cc1.TotalVarianceValue += vv;
                l1.Add(new CycleCountLine { OrgId = org, Sku = p.Sku, PartName = p.Name, LocationBin = p.LocationBin, SystemQty = sys, CountedQty = cnt, VarianceQty = vq, UnitCost = p.CostPrice, VarianceValue = vv, Reason = rsn });
            }
            db.CycleCountSheets.Add(cc1);
            await db.SaveChangesAsync();
            foreach (var l in l1) l.CycleCountId = cc1.Id;
            db.CycleCountLines.AddRange(l1);

            var cc2 = new CycleCountSheet
            {
                OrgId = org, CountNo = "CC-2603-02", WarehouseCode = "KHO-PT01", AbcScope = "B", BlindCount = true,
                Status = CycleCountStatus.Counting, Note = "Kiểm kê mù khu vực B-Nang & Pin", CreatedBy = "Thủ kho PT",
                CreatedAt = now.AddDays(-1)
            };
            var l2 = new List<CycleCountLine>();
            foreach (var sku in new[] { "PT-BATT-60AH", "PT-SHOCK-FR", "PT-O2-SENSOR" })
            {
                if (!partsBySku.TryGetValue(sku, out var p)) continue;
                cc2.TotalSystemQty += p.StockQty;
                l2.Add(new CycleCountLine { OrgId = org, Sku = p.Sku, PartName = p.Name, LocationBin = p.LocationBin, SystemQty = p.StockQty, CountedQty = p.StockQty, VarianceQty = 0, UnitCost = p.CostPrice, VarianceValue = 0 });
            }
            db.CycleCountSheets.Add(cc2);
            await db.SaveChangesAsync();
            foreach (var l in l2) l.CycleCountId = cc2.Id;
            db.CycleCountLines.AddRange(l2);
            await db.SaveChangesAsync();
        }
    }

    private static async Task MigrateSqliteAutoAsync(AppDbContext db)
    {
        if (!db.Database.IsSqlite()) return;
        var sqls = new[]
        {
            "CREATE TABLE IF NOT EXISTS StockMovements (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Sku TEXT NOT NULL, PartName TEXT NOT NULL, MovementType TEXT NOT NULL, Qty INTEGER NOT NULL, BalanceAfter INTEGER NOT NULL, UnitCost REAL NOT NULL DEFAULT 0, RefNo TEXT, WarehouseCode TEXT NOT NULL DEFAULT 'KHO-PT01', BinCode TEXT, Note TEXT, CreatedBy TEXT, At TEXT NOT NULL)",
            "CREATE INDEX IF NOT EXISTS IX_StockMovements_OrgId_Sku ON StockMovements(OrgId, Sku)",
            "ALTER TABLE Parts ADD COLUMN OemCode TEXT NULL",
            "ALTER TABLE Parts ADD COLUMN Category TEXT NOT NULL DEFAULT 'Bảo dưỡng'",
            "ALTER TABLE Parts ADD COLUMN LocationBin TEXT NULL",
            "ALTER TABLE Parts ADD COLUMN WarehouseCode TEXT NOT NULL DEFAULT 'KHO-PT01'",
            "ALTER TABLE Parts ADD COLUMN CompatibleModels TEXT NULL",
            "ALTER TABLE Parts ADD COLUMN PreferredSupplierCode TEXT NULL",
            "ALTER TABLE Parts ADD COLUMN SupersededBySku TEXT NULL",
            "ALTER TABLE Parts ADD COLUMN CostPrice REAL NOT NULL DEFAULT 0",
            "ALTER TABLE Parts ADD COLUMN VatRate INTEGER NOT NULL DEFAULT 8",
            "ALTER TABLE Parts ADD COLUMN ReservedQty INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE Parts ADD COLUMN MinStock INTEGER NOT NULL DEFAULT 10",
            "ALTER TABLE Parts ADD COLUMN MaxStock INTEGER NOT NULL DEFAULT 100",
            "ALTER TABLE Parts ADD COLUMN ReorderPoint INTEGER NOT NULL DEFAULT 15",
            "ALTER TABLE Parts ADD COLUMN LeadTimeDays INTEGER NOT NULL DEFAULT 5",
            "ALTER TABLE Parts ADD COLUMN AbcClass TEXT NOT NULL DEFAULT 'B'",
            "ALTER TABLE Parts ADD COLUMN RequiresCoreReturn INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE Parts ADD COLUMN IsHazmat INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE Parts ADD COLUMN LastMovedAt TEXT NULL",
            "ALTER TABLE Parts ADD COLUMN UpdatedAt TEXT NOT NULL DEFAULT ''",
            "ALTER TABLE StockMovements ADD COLUMN UnitCost REAL NOT NULL DEFAULT 0",
            "ALTER TABLE StockMovements ADD COLUMN BinCode TEXT NULL",
            "ALTER TABLE Orders ADD COLUMN Note TEXT NULL"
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
            "CREATE TABLE IF NOT EXISTS public.\"StockMovements\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Sku\" text NOT NULL DEFAULT '', \"PartName\" text NOT NULL DEFAULT '', \"MovementType\" text NOT NULL DEFAULT 'IN', \"Qty\" integer NOT NULL DEFAULT 0, \"BalanceAfter\" integer NOT NULL DEFAULT 0, \"UnitCost\" numeric NOT NULL DEFAULT 0, \"RefNo\" text NULL, \"WarehouseCode\" text NOT NULL DEFAULT 'KHO-PT01', \"BinCode\" text NULL, \"Note\" text NULL, \"CreatedBy\" text NULL, \"At\" timestamp NOT NULL DEFAULT now())",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"OemCode\" text NULL",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"Category\" text NOT NULL DEFAULT 'Bảo dưỡng'",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"LocationBin\" text NULL",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"WarehouseCode\" text NOT NULL DEFAULT 'KHO-PT01'",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"CompatibleModels\" text NULL",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"PreferredSupplierCode\" text NULL",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"SupersededBySku\" text NULL",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"CostPrice\" numeric NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"VatRate\" integer NOT NULL DEFAULT 8",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"ReservedQty\" integer NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"MinStock\" integer NOT NULL DEFAULT 10",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"MaxStock\" integer NOT NULL DEFAULT 100",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"ReorderPoint\" integer NOT NULL DEFAULT 15",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"LeadTimeDays\" integer NOT NULL DEFAULT 5",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"AbcClass\" text NOT NULL DEFAULT 'B'",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"RequiresCoreReturn\" boolean NOT NULL DEFAULT false",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"IsHazmat\" boolean NOT NULL DEFAULT false",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"LastMovedAt\" timestamp NULL",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"UpdatedAt\" timestamp NOT NULL DEFAULT now()",
            "ALTER TABLE public.\"StockMovements\" ADD COLUMN IF NOT EXISTS \"UnitCost\" numeric NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"StockMovements\" ADD COLUMN IF NOT EXISTS \"BinCode\" text NULL",
            "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"Note\" text NULL",

            "CREATE TABLE IF NOT EXISTS public.\"PartCategories\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"Name\" text NOT NULL, \"Description\" text NULL, \"DefaultVatRate\" integer NOT NULL DEFAULT 8, \"DefaultMinStock\" integer NOT NULL DEFAULT 10, \"AbcPolicy\" text NOT NULL DEFAULT 'B', \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_PartCategories_OrgId_Code\" ON public.\"PartCategories\"(\"OrgId\", \"Code\")",

            "CREATE TABLE IF NOT EXISTS public.\"Warehouses\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"Name\" text NOT NULL, \"WarehouseType\" text NOT NULL DEFAULT 'Hub', \"Address\" text NULL, \"Province\" text NULL, \"ManagerName\" text NULL, \"Phone\" text NULL, \"IsDefault\" boolean NOT NULL DEFAULT false, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Warehouses_OrgId_Code\" ON public.\"Warehouses\"(\"OrgId\", \"Code\")",

            "CREATE TABLE IF NOT EXISTS public.\"WarehouseBins\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"WarehouseCode\" text NOT NULL, \"ZoneCode\" text NOT NULL, \"BinCode\" text NOT NULL, \"BinType\" text NOT NULL DEFAULT 'Pick', \"MaxWeightKg\" numeric NOT NULL DEFAULT 500, \"OccupancyPct\" integer NOT NULL DEFAULT 40, \"AllowHazmat\" boolean NOT NULL DEFAULT false, \"IsLocked\" boolean NOT NULL DEFAULT false, \"Notes\" text NULL)",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_WarehouseBins_OrgId_WarehouseCode_BinCode\" ON public.\"WarehouseBins\"(\"OrgId\", \"WarehouseCode\", \"BinCode\")",

            "CREATE TABLE IF NOT EXISTS public.\"Suppliers\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"Name\" text NOT NULL, \"TaxCode\" text NULL, \"SupplierType\" text NOT NULL DEFAULT 'OEM', \"ContactName\" text NULL, \"Phone\" text NULL, \"Email\" text NULL, \"Address\" text NULL, \"PaymentTermDays\" integer NOT NULL DEFAULT 30, \"LeadTimeDays\" integer NOT NULL DEFAULT 5, \"RatingScore\" numeric NOT NULL DEFAULT 4.6, \"OnTimeRate\" numeric NOT NULL DEFAULT 94.5, \"Status\" text NOT NULL DEFAULT 'Active', \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Suppliers_OrgId_Code\" ON public.\"Suppliers\"(\"OrgId\", \"Code\")",

            "CREATE TABLE IF NOT EXISTS public.\"Dealers\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"DealerCode\" text NOT NULL, \"Name\" text NOT NULL, \"TaxCode\" text NULL, \"DealerTier\" text NOT NULL DEFAULT 'Tier1_3S', \"ContactName\" text NULL, \"Phone\" text NULL, \"Email\" text NULL, \"Address\" text NULL, \"CreditLimit\" numeric NOT NULL DEFAULT 500000000, \"CurrentDebt\" numeric NOT NULL DEFAULT 0, \"MaxOverdueDays\" integer NOT NULL DEFAULT 30, \"CreditStatus\" text NOT NULL DEFAULT 'Normal', \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_Dealers_OrgId_DealerCode\" ON public.\"Dealers\"(\"OrgId\", \"DealerCode\")",

            "CREATE TABLE IF NOT EXISTS public.\"PurchaseOrders\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"PoNo\" text NOT NULL, \"SupplierCode\" text NOT NULL, \"SupplierName\" text NOT NULL, \"WarehouseCode\" text NOT NULL DEFAULT 'KHO-PT01', \"Status\" integer NOT NULL DEFAULT 0, \"IsAutoReorder\" boolean NOT NULL DEFAULT false, \"Subtotal\" numeric NOT NULL DEFAULT 0, \"VatTotal\" numeric NOT NULL DEFAULT 0, \"GrandTotal\" numeric NOT NULL DEFAULT 0, \"Note\" text NULL, \"ExpectedDate\" timestamp NULL, \"CreatedBy\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"ApprovedAt\" timestamp NULL, \"OrderedAt\" timestamp NULL, \"ReceivedAt\" timestamp NULL)",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_PurchaseOrders_OrgId_PoNo\" ON public.\"PurchaseOrders\"(\"OrgId\", \"PoNo\")",

            "CREATE TABLE IF NOT EXISTS public.\"PurchaseOrderLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"PurchaseOrderId\" bigint NOT NULL, \"Sku\" text NOT NULL, \"PartName\" text NOT NULL, \"Unit\" text NOT NULL DEFAULT 'Cái', \"OrderedQty\" integer NOT NULL DEFAULT 0, \"ReceivedQty\" integer NOT NULL DEFAULT 0, \"UnitCost\" numeric NOT NULL DEFAULT 0, \"VatRate\" integer NOT NULL DEFAULT 8, \"LineTotal\" numeric NOT NULL DEFAULT 0)",

            "CREATE TABLE IF NOT EXISTS public.\"WorkshopRequisitions\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"ReqNo\" text NOT NULL, \"RoNo\" text NOT NULL, \"Vin\" text NULL, \"LicensePlate\" text NULL, \"VehicleModel\" text NULL, \"AdvisorName\" text NOT NULL DEFAULT '', \"TechnicianName\" text NOT NULL DEFAULT '', \"Priority\" text NOT NULL DEFAULT 'Normal', \"WarehouseCode\" text NOT NULL DEFAULT 'KHO-PT01', \"Status\" integer NOT NULL DEFAULT 0, \"TotalCost\" numeric NOT NULL DEFAULT 0, \"TotalSell\" numeric NOT NULL DEFAULT 0, \"Note\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"ReservedAt\" timestamp NULL, \"IssuedAt\" timestamp NULL, \"ReturnedAt\" timestamp NULL)",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_WorkshopRequisitions_OrgId_ReqNo\" ON public.\"WorkshopRequisitions\"(\"OrgId\", \"ReqNo\")",

            "CREATE TABLE IF NOT EXISTS public.\"WorkshopReqLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"RequisitionId\" bigint NOT NULL, \"Sku\" text NOT NULL, \"PartName\" text NOT NULL, \"Unit\" text NOT NULL DEFAULT 'Cái', \"LocationBin\" text NULL, \"RequestedQty\" integer NOT NULL DEFAULT 0, \"ReservedQty\" integer NOT NULL DEFAULT 0, \"IssuedQty\" integer NOT NULL DEFAULT 0, \"ReturnedQty\" integer NOT NULL DEFAULT 0, \"UnitCost\" numeric NOT NULL DEFAULT 0, \"UnitPrice\" numeric NOT NULL DEFAULT 0, \"RequiresCoreReturn\" boolean NOT NULL DEFAULT false, \"CoreReturned\" boolean NOT NULL DEFAULT false)",

            "CREATE TABLE IF NOT EXISTS public.\"StockTransfers\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"TransferNo\" text NOT NULL, \"FromWarehouseCode\" text NOT NULL, \"ToWarehouseCode\" text NOT NULL, \"CarrierName\" text NULL, \"TrackingNo\" text NULL, \"Status\" integer NOT NULL DEFAULT 0, \"TotalValue\" numeric NOT NULL DEFAULT 0, \"Note\" text NULL, \"DiscrepancyNote\" text NULL, \"CreatedBy\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"DispatchedAt\" timestamp NULL, \"ReceivedAt\" timestamp NULL)",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_StockTransfers_OrgId_TransferNo\" ON public.\"StockTransfers\"(\"OrgId\", \"TransferNo\")",

            "CREATE TABLE IF NOT EXISTS public.\"StockTransferLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"TransferId\" bigint NOT NULL, \"Sku\" text NOT NULL, \"PartName\" text NOT NULL, \"Unit\" text NOT NULL DEFAULT 'Cái', \"SentQty\" integer NOT NULL DEFAULT 0, \"ReceivedQty\" integer NOT NULL DEFAULT 0, \"DamagedQty\" integer NOT NULL DEFAULT 0, \"UnitCost\" numeric NOT NULL DEFAULT 0, \"LineValue\" numeric NOT NULL DEFAULT 0)",

            "CREATE TABLE IF NOT EXISTS public.\"CycleCountSheets\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"CountNo\" text NOT NULL, \"WarehouseCode\" text NOT NULL, \"AbcScope\" text NOT NULL DEFAULT 'All', \"BlindCount\" boolean NOT NULL DEFAULT true, \"Status\" integer NOT NULL DEFAULT 0, \"TotalSystemQty\" integer NOT NULL DEFAULT 0, \"TotalCountedQty\" integer NOT NULL DEFAULT 0, \"TotalVarianceQty\" integer NOT NULL DEFAULT 0, \"TotalVarianceValue\" numeric NOT NULL DEFAULT 0, \"Note\" text NULL, \"CreatedBy\" text NULL, \"ApprovedBy\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"SubmittedAt\" timestamp NULL, \"ApprovedAt\" timestamp NULL)",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_CycleCountSheets_OrgId_CountNo\" ON public.\"CycleCountSheets\"(\"OrgId\", \"CountNo\")",

            "CREATE TABLE IF NOT EXISTS public.\"CycleCountLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"CycleCountId\" bigint NOT NULL, \"Sku\" text NOT NULL, \"PartName\" text NOT NULL, \"LocationBin\" text NULL, \"SystemQty\" integer NOT NULL DEFAULT 0, \"CountedQty\" integer NOT NULL DEFAULT 0, \"VarianceQty\" integer NOT NULL DEFAULT 0, \"UnitCost\" numeric NOT NULL DEFAULT 0, \"VarianceValue\" numeric NOT NULL DEFAULT 0, \"Reason\" text NULL)"
        };
        foreach (var s in sqls)
        {
            try { await db.Database.ExecuteSqlRawAsync(s); }
            catch (Exception ex) { Log.Warning("Postgres schema migration ({Sql}): {Msg}", s, ex.Message); }
        }
    }
}
