using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniParts.Models;
using MiniParts.Services;
using Serilog;

namespace MiniParts.Data;

public static class Seeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        await VinaCore.Data.VinaEfSchemaHealer.EnsureSchemaAsync(db);
        await MigrateSqliteAutoAsync(db);
        await MigratePostgresAsync(db);

        var org = TenantContext.DefaultOrgId;
        if (!await db.Orgs.AnyAsync(o => o.Id == org))
        {
            db.Orgs.Add(new Org { Id = org, Name = "Trung tâm Phụ tùng Chính hãng", ApiKey = "demo-parts" });
            await db.SaveChangesAsync();
        }

        await SeedRichEnterpriseDataAsync(db);
        await SeedPpptEnterpriseDataAsync(db);
        await PartImageSeeder.SeedAsync(db);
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

        // 8. Wave 2-3 Enterprise Master Data & Operations Seed (Units, AdjustmentReasons, Carriers, VehicleModels, Fitments, Supersessions, PriceLists, PartLots, PartBinBalances, PR, GRN, CoreReturns, SalesReturns)
        var unitSpecs = new[]
        {
            new UnitMaster { OrgId = org, Code = "CAI", Name = "Cái", BaseUnitCode = "CAI", ConversionFactor = 1, Description = "Đơn vị đếm tiêu chuẩn từng chiếc" },
            new UnitMaster { OrgId = org, Code = "BO", Name = "Bộ", BaseUnitCode = "CAI", ConversionFactor = 1, Description = "Bộ sản phẩm hoàn chỉnh (má phanh, lọc)" },
            new UnitMaster { OrgId = org, Code = "CHAI", Name = "Chai", BaseUnitCode = "CHAI", ConversionFactor = 1, Description = "Chai / Lon dung dịch 1L - 4L" },
            new UnitMaster { OrgId = org, Code = "CAN", Name = "Can", BaseUnitCode = "CHAI", ConversionFactor = 4, Description = "Can 4 Lít dung dịch làm mát / nhớt" },
            new UnitMaster { OrgId = org, Code = "THUNG-24", Name = "Thùng 24", BaseUnitCode = "CHAI", ConversionFactor = 24, Description = "Quy đổi 1 Thùng = 24 Chai / Cái" }
        };
        foreach (var u in unitSpecs)
            if (!await db.UnitMasters.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org && x.Code == u.Code)) db.UnitMasters.Add(u);

        var reasonSpecs = new[]
        {
            new AdjustmentReason { OrgId = org, Code = "CYC-LOSS", Name = "Hao hụt kiểm kê định kỳ", AccountCode = "632", RequiresApproval = true, MaxAutoValue = 2_000_000m },
            new AdjustmentReason { OrgId = org, Code = "CYC-SURPLUS", Name = "Kiểm kê thừa nhập lại sổ", AccountCode = "3381", RequiresApproval = true, MaxAutoValue = 2_000_000m },
            new AdjustmentReason { OrgId = org, Code = "DMG-WH", Name = "Hư hỏng/vỡ tại kho do bốc xếp", AccountCode = "1381", RequiresApproval = true, MaxAutoValue = 500_000m },
            new AdjustmentReason { OrgId = org, Code = "DEMO-MKT", Name = "Xuất mẫu trưng bày Showroom", AccountCode = "642", RequiresApproval = false, MaxAutoValue = 3_000_000m }
        };
        foreach (var r in reasonSpecs)
            if (!await db.AdjustmentReasons.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org && x.Code == r.Code)) db.AdjustmentReasons.Add(r);

        var carrierSpecs = new[]
        {
            new CarrierMaster { OrgId = org, Code = "VT-BTN", Name = "Vận tải Bắc Trung Nam", TrackingUrlTemplate = "https://track.vantaibtn.vn/{no}", ContactPhone = "1900-6066", CodSupported = false, AvgTransitDays = 2 },
            new CarrierMaster { OrgId = org, Code = "CX-EXP", Name = "Chành xe Express", TrackingUrlTemplate = "https://chanhxe.vn/bill/{no}", ContactPhone = "028-3844-8899", CodSupported = true, AvgTransitDays = 1 },
            new CarrierMaster { OrgId = org, Code = "GH-AUTO", Name = "Giao Hàng Phụ Tùng 24h", TrackingUrlTemplate = "https://ghpt.vn/track/{no}", ContactPhone = "1900-8118", CodSupported = true, AvgTransitDays = 1 }
        };
        foreach (var c in carrierSpecs)
            if (!await db.CarrierMasters.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org && x.Code == c.Code)) db.CarrierMasters.Add(c);
        await db.SaveChangesAsync();

        // Dòng xe & Fitment & Supersession
        if (!await db.VehicleModels.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org))
        {
            var models = new[]
            {
                new VehicleModel { OrgId = org, Brand = "Hyundai", ModelName = "Accent 1.4/1.5", YearFrom = 2020, YearTo = 2026, EngineCode = "G4FL / Kappa", FuelType = "ICE", VinPrefix = "KMHCT" },
                new VehicleModel { OrgId = org, Brand = "Hyundai", ModelName = "Creta Smartstream", YearFrom = 2022, YearTo = 2026, EngineCode = "G4FL 1.5", FuelType = "ICE", VinPrefix = "MALFC" },
                new VehicleModel { OrgId = org, Brand = "Hyundai", ModelName = "Tucson NX4", YearFrom = 2022, YearTo = 2026, EngineCode = "Smartstream 2.0 / 1.6T", FuelType = "ICE", VinPrefix = "RLHFE" },
                new VehicleModel { OrgId = org, Brand = "Hyundai", ModelName = "SantaFe TM/MX5", YearFrom = 2019, YearTo = 2026, EngineCode = "2.2D / 2.5 GDi / HEV", FuelType = "HEV", VinPrefix = "KMHJB" },
                new VehicleModel { OrgId = org, Brand = "Hyundai", ModelName = "IONIQ 5 EV", YearFrom = 2023, YearTo = 2026, EngineCode = "E-GMP 72.6kWh", FuelType = "BEV", VinPrefix = "RLHGN" }
            };
            db.VehicleModels.AddRange(models);
            await db.SaveChangesAsync();

            var fitments = new[]
            {
                new PartFitment { OrgId = org, PartSku = "PT-BRAKE-PAD", VehicleModelId = models[0].Id, ModelLabel = "Hyundai Accent (2020-2026)", PositionNote = "Phanh đĩa trục trước", QtyPerVehicle = 1 },
                new PartFitment { OrgId = org, PartSku = "PT-BRAKE-PAD", VehicleModelId = models[1].Id, ModelLabel = "Hyundai Creta (2022-2026)", PositionNote = "Phanh đĩa trục trước", QtyPerVehicle = 1 },
                new PartFitment { OrgId = org, PartSku = "PT-AIR-FILT", VehicleModelId = models[2].Id, ModelLabel = "Hyundai Tucson NX4", PositionNote = "Hộp lọc gió động cơ", QtyPerVehicle = 1 },
                new PartFitment { OrgId = org, PartSku = "PT-LED-TUC", VehicleModelId = models[2].Id, ModelLabel = "Hyundai Tucson NX4", PositionNote = "Cụm đèn pha bên lái (LH)", QtyPerVehicle = 1 },
                new PartFitment { OrgId = org, PartSku = "PT-SHOCK-FR", VehicleModelId = models[3].Id, ModelLabel = "Hyundai SantaFe TM/MX5", PositionNote = "Giảm xóc trước trái", QtyPerVehicle = 1 },
                new PartFitment { OrgId = org, PartSku = "PT-EV-CABIN", VehicleModelId = models[4].Id, ModelLabel = "Hyundai IONIQ 5 EV", PositionNote = "Khay lọc điều hòa HEPA khoang trước", QtyPerVehicle = 1 },
                new PartFitment { OrgId = org, PartSku = "PT-LITHIUM-PACK", VehicleModelId = models[4].Id, ModelLabel = "Hyundai IONIQ 5 EV", PositionNote = "Pin phụ 12V-45Ah LiFePO4", QtyPerVehicle = 1 }
            };
            db.PartFitments.AddRange(fitments);
            await db.SaveChangesAsync();
        }

        if (!await db.PartSupersessions.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org))
        {
            db.PartSupersessions.AddRange(
                new PartSupersession { OrgId = org, OldSku = "58101-OLD", NewSku = "PT-BRAKE-PAD", Direction = "OneWay", EffectiveDate = now.AddMonths(-6), Reason = "Cập nhật hợp chất gốm Ceramic đời mới" },
                new PartSupersession { OrgId = org, OldSku = "PT-BRAKE-PAD", NewSku = "PT-BRAKE-RR", Direction = "OneWay", EffectiveDate = now.AddMonths(-2), Reason = "Đồng bộ mã lắp chung cụm phanh thế hệ N9A" },
                new PartSupersession { OrgId = org, OldSku = "PT-AIR-FILT", NewSku = "PT-CABIN-FILT", Direction = "OneWay", EffectiveDate = now.AddMonths(-3), Reason = "Nâng cấp màng lọc than hoạt tính hiệu suất cao" },
                new PartSupersession { OrgId = org, OldSku = "PT-WIPER-16", NewSku = "PT-WIPER-24", Direction = "TwoWay", EffectiveDate = now.AddMonths(-4), Reason = "Gạt mưa bộ nâng cấp Silicone" }
            );
            await db.SaveChangesAsync();
        }

        // PriceLists
        if (!await db.PriceLists.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org))
        {
            db.PriceLists.AddRange(
                new PriceList { OrgId = org, Code = "PL-RETAIL-2026", Name = "Bảng giá Niêm yết Xưởng Dịch vụ 2026", Channel = "Workshop_Retail", DiscountDefaultPct = 0, ValidFrom = now.AddMonths(-3), IsActive = true },
                new PriceList { OrgId = org, Code = "PL-DEALER-TIER1", Name = "Bảng giá Đại lý 3S Cấp 1 (Chiết khấu 12%)", Channel = "Dealer_B2B", DiscountDefaultPct = 12, ValidFrom = now.AddMonths(-3), IsActive = true },
                new PriceList { OrgId = org, Code = "PL-WARRANTY-OEM", Name = "Bảng giá Quyết toán Bảo hành Hãng", Channel = "Warranty", DiscountDefaultPct = 18, ValidFrom = now.AddMonths(-3), IsActive = true }
            );
            var pli = new List<PriceListItem>();
            foreach (var sku in new[] { "PT-OIL-5W30", "PT-FILTER-OIL", "PT-BRAKE-PAD", "PT-BATT-60AH", "PT-LITHIUM-PACK", "PT-LED-TUC" })
            {
                if (!partsBySku.TryGetValue(sku, out var p)) continue;
                pli.Add(new PriceListItem { OrgId = org, PriceListCode = "PL-DEALER-TIER1", PartSku = p.Sku, MinQty = 10, UnitPrice = p.Price, DiscountPct = 12m, NetPrice = Math.Round(p.Price * 0.88m, 0) });
            }
            db.PriceListItems.AddRange(pli);
            await db.SaveChangesAsync();
        }

        // PartLots (bao gồm lô Pin LFP & ắc quy AGM cảnh báo sạc > 60 ngày)
        if (!await db.PartLots.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org))
        {
            db.PartLots.AddRange(
                new PartLot { OrgId = org, PartSku = "PT-OIL-5W30", LotNo = "LOT-SH2601A", ManufacturedDate = now.AddMonths(-4), ExpiryDate = now.AddYears(3), SupplierCode = "NCC-SHELL", GrnNo = "GRN-260301", Status = "Active" },
                new PartLot { OrgId = org, PartSku = "PT-COOLANT-4L", LotNo = "LOT-CL2601B", ManufacturedDate = now.AddMonths(-5), ExpiryDate = now.AddMonths(18), SupplierCode = "NCC-SHELL", GrnNo = "GRN-260301", Status = "Active" },
                new PartLot { OrgId = org, PartSku = "PT-BATT-60AH", LotNo = "LOT-AGM2511", ManufacturedDate = now.AddMonths(-6), ExpiryDate = now.AddMonths(18), LastChargeDate = now.AddDays(-74), SupplierCode = "NCC-LFP", GrnNo = "GRN-260302", Status = "RechargeDue" },
                new PartLot { OrgId = org, PartSku = "PT-LITHIUM-PACK", LotNo = "LOT-LFP2512", ManufacturedDate = now.AddMonths(-5), ExpiryDate = now.AddYears(5), LastChargeDate = now.AddDays(-68), SupplierCode = "NCC-LFP", GrnNo = "GRN-260302", Status = "RechargeDue" },
                new PartLot { OrgId = org, PartSku = "PT-BRAKE-PAD", LotNo = "LOT-MB2602", ManufacturedDate = now.AddMonths(-2), SupplierCode = "NCC-MOBIS", GrnNo = "GRN-260303", Status = "Active" }
            );
            await db.SaveChangesAsync();
        }

        // PartBinBalances (đồng bộ theo các SKU trong kho và Quarantine Q1-01)
        if (!await db.PartBinBalances.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org))
        {
            var balances = partsBySku.Values.Select(p => new PartBinBalance
            {
                OrgId = org, PartSku = p.Sku, WarehouseCode = p.WarehouseCode,
                BinCode = string.IsNullOrWhiteSpace(p.LocationBin) ? "A1-01" : p.LocationBin!,
                LotNo = p.Sku == "PT-BATT-60AH" ? "LOT-AGM2511" : p.Sku == "PT-LITHIUM-PACK" ? "LOT-LFP2512" : p.Sku == "PT-OIL-5W30" ? "LOT-SH2601A" : "DEFAULT",
                StockCondition = "Good", QtyOnHand = p.StockQty, QtyReserved = p.ReservedQty, LastCountedAt = now.AddDays(-6)
            }).ToList();
            balances.Add(new PartBinBalance { OrgId = org, PartSku = "PT-AIR-FILT", WarehouseCode = "KHO-PT01", BinCode = "Q1-01", LotNo = "LOT-IQC-HOLD", StockCondition = "Quarantine", QtyOnHand = 2, QtyReserved = 0, LastCountedAt = now.AddDays(-2) });
            db.PartBinBalances.AddRange(balances);
            await db.SaveChangesAsync();
        }

        // PurchaseRequisitions
        if (!await db.PurchaseRequisitions.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org))
        {
            var pr1 = new PurchaseRequisition { OrgId = org, PrNo = "PR-2603-01", WarehouseCode = "KHO-PT01", SupplierCode = "NCC-MOBIS", Status = "ConvertedToPo", TotalEstimatedCost = 26_400_000m, RequestedBy = "Auto ROP Engine", ApprovedBy = "Giám đốc Chuỗi cung ứng", ApprovedAt = now.AddDays(-4), ConvertedPoNo = "PO-NCC-260301", CreatedAt = now.AddDays(-4) };
            db.PurchaseRequisitions.Add(pr1);
            await db.SaveChangesAsync();
            db.PurchaseRequisitionLines.AddRange(
                new PurchaseRequisitionLine { OrgId = org, PurchaseRequisitionId = pr1.Id, Sku = "PT-BRAKE-PAD", PartName = "Bộ má phanh đĩa trước (Accent/Creta)", AvailableQty = 12, RopQty = 20, SuggestedQty = 30, UnitCost = 640_000m, LineTotal = 19_200_000m },
                new PurchaseRequisitionLine { OrgId = org, PurchaseRequisitionId = pr1.Id, Sku = "PT-AIR-FILT", PartName = "Lọc gió động cơ Tucson/SantaFe", AvailableQty = 8, RopQty = 25, SuggestedQty = 40, UnitCost = 180_000m, LineTotal = 7_200_000m }
            );
            var pr2 = new PurchaseRequisition { OrgId = org, PrNo = "PR-2603-02", WarehouseCode = "KHO-PT01", SupplierCode = "NCC-BOSCH", Status = "Approved", TotalEstimatedCost = 22_040_000m, RequestedBy = "Nguyễn Văn Hùng", ApprovedBy = "Giám đốc Chuỗi cung ứng", ApprovedAt = now.AddDays(-1), Note = "Bổ sung gạt mưa & đĩa phanh mùa mưa", CreatedAt = now.AddDays(-1) };
            db.PurchaseRequisitions.Add(pr2);
            await db.SaveChangesAsync();
            db.PurchaseRequisitionLines.AddRange(
                new PurchaseRequisitionLine { OrgId = org, PurchaseRequisitionId = pr2.Id, Sku = "PT-WIPER-24", PartName = "Chổi gạt mưa trước silicon 24\"", AvailableQty = 6, RopQty = 16, SuggestedQty = 24, UnitCost = 290_000m, LineTotal = 6_960_000m },
                new PurchaseRequisitionLine { OrgId = org, PurchaseRequisitionId = pr2.Id, Sku = "PT-ROTOR-FR", PartName = "Đĩa phanh trước thông gió 305mm", AvailableQty = 7, RopQty = 10, SuggestedQty = 13, UnitCost = 1_150_000m, LineTotal = 14_950_000m }
            );
            await db.SaveChangesAsync();
        }

        // GoodsReceipts (GRN + IQC + 3-Way Match)
        if (!await db.GoodsReceipts.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org))
        {
            var grn1 = new GoodsReceipt { OrgId = org, GrnNo = "GRN-260301", PoNo = "PO-NCC-260303", SupplierCode = "NCC-SHELL", WarehouseCode = "KHO-PT01", Status = "Matched3Way", InvoiceNo = "HD-SHELL-8812", InvoiceAmount = 40_480_000m, PoAmount = 40_480_000m, AcceptedAmount = 36_800_000m, VariancePct = 0m, MatchStatus = "Matched", InspectedBy = "Thủ kho IQC", PostedAt = now.AddDays(-1), CreatedAt = now.AddDays(-2) };
            db.GoodsReceipts.Add(grn1);
            await db.SaveChangesAsync();
            db.GoodsReceiptLines.AddRange(
                new GoodsReceiptLine { OrgId = org, GoodsReceiptId = grn1.Id, Sku = "PT-OIL-5W30", PartName = "Dầu động cơ tổng hợp 5W30 4L", OrderedQty = 80, ReceivedQty = 80, AcceptedQty = 80, RejectedQty = 0, TargetBinCode = "A1-01", LotNo = "LOT-SH2601A", UnitCost = 340_000m, IqcNote = "Tem chống giả & seal nắp đạt 100%" },
                new GoodsReceiptLine { OrgId = org, GoodsReceiptId = grn1.Id, Sku = "PT-COOLANT-4L", PartName = "Nước làm mát động cơ LLC-2 4L", OrderedQty = 40, ReceivedQty = 40, AcceptedQty = 40, RejectedQty = 0, TargetBinCode = "A1-08", LotNo = "LOT-CL2601B", UnitCost = 240_000m, IqcNote = "Đạt chuẩn" }
            );
            var grn2 = new GoodsReceipt { OrgId = org, GrnNo = "GRN-260302", PoNo = "PO-NCC-260301", SupplierCode = "NCC-MOBIS", WarehouseCode = "KHO-PT01", Status = "IQC_Inspecting", InvoiceNo = "HD-MOBIS-2603", InvoiceAmount = 26_400_000m, PoAmount = 26_400_000m, AcceptedAmount = 0m, MatchStatus = "Pending", InspectedBy = "Thủ kho PT", Note = "Xe tải NCC Mobis giao cổng số 2", CreatedAt = now.AddHours(-5) };
            db.GoodsReceipts.Add(grn2);
            await db.SaveChangesAsync();
            db.GoodsReceiptLines.AddRange(
                new GoodsReceiptLine { OrgId = org, GoodsReceiptId = grn2.Id, Sku = "PT-BRAKE-PAD", PartName = "Bộ má phanh đĩa trước (Accent/Creta)", OrderedQty = 30, ReceivedQty = 30, AcceptedQty = 0, RejectedQty = 0, TargetBinCode = "B2-03", LotNo = "LOT-MB2603", UnitCost = 640_000m },
                new GoodsReceiptLine { OrgId = org, GoodsReceiptId = grn2.Id, Sku = "PT-AIR-FILT", PartName = "Lọc gió động cơ Tucson/SantaFe", OrderedQty = 40, ReceivedQty = 40, AcceptedQty = 0, RejectedQty = 0, TargetBinCode = "A2-02", LotNo = "LOT-MB2603", UnitCost = 180_000m }
            );
            await db.SaveChangesAsync();
        }

        // CoreReturns (Thu hồi xác phụ tùng cũ)
        if (!await db.CoreReturns.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org))
        {
            db.CoreReturns.AddRange(
                new CoreReturn { OrgId = org, CoreNo = "CORE-2603-01", ReqNo = "REQ-RO-001", RoNo = "RO26030101", Sku = "PT-BATT-60AH", PartName = "Ắc quy AGM 12V-60Ah chính hãng", TechnicianName = "Nguyễn Văn Hùng", CoreBinCode = "X1-01", Qty = 1, Status = "ReceivedAtCoreBin", CoreValue = 450_000m, InspectionNote = "Thu hồi bình cũ đúng số seri", CreatedAt = now.AddDays(-2), ReceivedAt = now.AddDays(-1) },
                new CoreReturn { OrgId = org, CoreNo = "CORE-2603-02", ReqNo = "REQ-RO-003", RoNo = "RO26030103", Sku = "PT-LITHIUM-PACK", PartName = "Pin Lithium thay thế 12V-45Ah LiFePO4", TechnicianName = "Bùi Hoàng Long", CoreBinCode = "X1-01", Qty = 1, Status = "PendingFromTech", CoreValue = 1_200_000m, WarrantyClaimNo = "WC-HYU-260308", InspectionNote = "Chờ KTV nộp xác pin bảo hành về quầy Core", CreatedAt = now.AddDays(-1) },
                new CoreReturn { OrgId = org, CoreNo = "CORE-2603-03", ReqNo = "REQ-RO-001", RoNo = "RO26030101", Sku = "PT-LED-TUC", PartName = "Cụm đèn pha LED trái Tucson", TechnicianName = "Trần Minh Tuấn", CoreBinCode = "X1-01", Qty = 1, Status = "ReturnedToOem", CoreValue = 2_800_000m, WarrantyClaimNo = "WC-HYU-260290", InspectionNote = "Đã hoàn trả xác đèn lỗi về nhà máy Hyundai Mobis", CreatedAt = now.AddDays(-6), ReceivedAt = now.AddDays(-5), ClosedAt = now.AddDays(-3) }
            );
            await db.SaveChangesAsync();
        }

        // SalesReturns (RMA B2B)
        if (!await db.SalesReturns.IgnoreQueryFilters().AnyAsync(x => x.OrgId == org))
        {
            var rma1 = new SalesReturn { OrgId = org, RmaNo = "RMA-260301", OrderNo = "PO26030104", DealerCode = "VN001", WarehouseCode = "KHO-PT01", Status = "Restocked", TotalRefund = 640_000m, Reason = "Đại lý đặt nhầm 2 lọc điều hòa mã cũ", CreatedBy = "Nguyễn Hoàng Nam", CreatedAt = now.AddDays(-3), ProcessedAt = now.AddDays(-2) };
            db.SalesReturns.Add(rma1);
            await db.SaveChangesAsync();
            db.SalesReturnLines.Add(new SalesReturnLine { OrgId = org, SalesReturnId = rma1.Id, Sku = "PT-CABIN-FILT", PartName = "Lọc gió điều hòa than hoạt tính", Qty = 2, UnitPrice = 320_000m, Condition = "Good", LineRefund = 640_000m });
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
            "ALTER TABLE Parts ADD COLUMN XyzClass TEXT NOT NULL DEFAULT 'X'",
            "ALTER TABLE Parts ADD COLUMN AduQty REAL NOT NULL DEFAULT 1.5",
            "ALTER TABLE Parts ADD COLUMN SafetyStock INTEGER NOT NULL DEFAULT 6",
            "ALTER TABLE Parts ADD COLUMN RequiresCoreReturn INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE Parts ADD COLUMN IsHazmat INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE Parts ADD COLUMN LastMovedAt TEXT NULL",
            "ALTER TABLE Parts ADD COLUMN ImageUrl TEXT NULL",
            "CREATE TABLE IF NOT EXISTS MediaAssets (Id TEXT NOT NULL PRIMARY KEY, OwnerType TEXT NOT NULL, OwnerId TEXT NOT NULL, ContentType TEXT NOT NULL, Base64Data TEXT NOT NULL, UpdatedAtUtc TEXT NOT NULL)",
            "CREATE INDEX IF NOT EXISTS IX_MediaAssets_OwnerType_OwnerId ON MediaAssets(OwnerType, OwnerId)",
            "ALTER TABLE Parts ADD COLUMN UpdatedAt TEXT NOT NULL DEFAULT ''",
            "ALTER TABLE StockMovements ADD COLUMN UnitCost REAL NOT NULL DEFAULT 0",
            "ALTER TABLE StockMovements ADD COLUMN BinCode TEXT NULL",
            "ALTER TABLE Orders ADD COLUMN Note TEXT NULL",
            "ALTER TABLE Orders ADD COLUMN CreditOverrideApproved INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE Orders ADD COLUMN CreditOverrideReason TEXT NULL",
            "ALTER TABLE Orders ADD COLUMN InvoiceNo TEXT NULL",
            "CREATE TABLE IF NOT EXISTS PartLots (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, PartSku TEXT NOT NULL, LotNo TEXT NOT NULL, ManufacturedDate TEXT NOT NULL, ExpiryDate TEXT, LastChargeDate TEXT, SupplierCode TEXT, GrnNo TEXT, Status TEXT NOT NULL DEFAULT 'Active', CreatedAt TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS PartBinBalances (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, PartSku TEXT NOT NULL, WarehouseCode TEXT NOT NULL, BinCode TEXT NOT NULL, LotNo TEXT NOT NULL DEFAULT 'DEFAULT', StockCondition TEXT NOT NULL DEFAULT 'Good', QtyOnHand INTEGER NOT NULL DEFAULT 0, QtyReserved INTEGER NOT NULL DEFAULT 0, LastCountedAt TEXT)",
            "CREATE TABLE IF NOT EXISTS BinTransfers (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, TransferNo TEXT NOT NULL, PartSku TEXT NOT NULL, WarehouseCode TEXT NOT NULL, FromBinCode TEXT NOT NULL, ToBinCode TEXT NOT NULL, LotNo TEXT NOT NULL DEFAULT 'DEFAULT', StockCondition TEXT NOT NULL DEFAULT 'Good', Qty INTEGER NOT NULL DEFAULT 0, Reason TEXT, ExecutedBy TEXT, ExecutedAt TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS VehicleModels (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Brand TEXT NOT NULL, ModelName TEXT NOT NULL, YearFrom INTEGER NOT NULL, YearTo INTEGER NOT NULL, EngineCode TEXT NOT NULL, FuelType TEXT NOT NULL, VinPrefix TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS PartFitments (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, PartSku TEXT NOT NULL, VehicleModelId INTEGER NOT NULL, ModelLabel TEXT NOT NULL, PositionNote TEXT NOT NULL, QtyPerVehicle INTEGER NOT NULL DEFAULT 1)",
            "CREATE TABLE IF NOT EXISTS PartSupersessions (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, OldSku TEXT NOT NULL, NewSku TEXT NOT NULL, Direction TEXT NOT NULL DEFAULT 'OneWay', EffectiveDate TEXT NOT NULL, Reason TEXT NOT NULL DEFAULT '')",
            "CREATE TABLE IF NOT EXISTS PriceLists (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Code TEXT NOT NULL, Name TEXT NOT NULL, Channel TEXT NOT NULL, DiscountDefaultPct REAL NOT NULL DEFAULT 0, ValidFrom TEXT NOT NULL, ValidTo TEXT, IsActive INTEGER NOT NULL DEFAULT 1)",
            "CREATE TABLE IF NOT EXISTS PriceListItems (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, PriceListCode TEXT NOT NULL, PartSku TEXT NOT NULL, MinQty INTEGER NOT NULL DEFAULT 1, UnitPrice REAL NOT NULL DEFAULT 0, DiscountPct REAL NOT NULL DEFAULT 0, NetPrice REAL NOT NULL DEFAULT 0)",
            "CREATE TABLE IF NOT EXISTS UnitMasters (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Code TEXT NOT NULL, Name TEXT NOT NULL, BaseUnitCode TEXT, ConversionFactor INTEGER NOT NULL DEFAULT 1, Description TEXT)",
            "CREATE TABLE IF NOT EXISTS AdjustmentReasons (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Code TEXT NOT NULL, Name TEXT NOT NULL, AccountCode TEXT NOT NULL DEFAULT '632', RequiresApproval INTEGER NOT NULL DEFAULT 1, MaxAutoValue REAL NOT NULL DEFAULT 2000000)",
            "CREATE TABLE IF NOT EXISTS CarrierMasters (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, Code TEXT NOT NULL, Name TEXT NOT NULL, TrackingUrlTemplate TEXT, ContactPhone TEXT, CodSupported INTEGER NOT NULL DEFAULT 1, AvgTransitDays INTEGER NOT NULL DEFAULT 2)",
            "CREATE TABLE IF NOT EXISTS PurchaseRequisitions (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, PrNo TEXT NOT NULL, WarehouseCode TEXT NOT NULL, SupplierCode TEXT NOT NULL, Status TEXT NOT NULL DEFAULT 'Draft', TotalEstimatedCost REAL NOT NULL DEFAULT 0, RequestedBy TEXT NOT NULL, ApprovedBy TEXT, ConvertedPoNo TEXT, Note TEXT, CreatedAt TEXT NOT NULL, ApprovedAt TEXT)",
            "CREATE TABLE IF NOT EXISTS PurchaseRequisitionLines (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, PurchaseRequisitionId INTEGER NOT NULL, Sku TEXT NOT NULL, PartName TEXT NOT NULL, AvailableQty INTEGER NOT NULL DEFAULT 0, RopQty INTEGER NOT NULL DEFAULT 0, SuggestedQty INTEGER NOT NULL DEFAULT 0, UnitCost REAL NOT NULL DEFAULT 0, LineTotal REAL NOT NULL DEFAULT 0)",
            "CREATE TABLE IF NOT EXISTS GoodsReceipts (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, GrnNo TEXT NOT NULL, PoNo TEXT NOT NULL, SupplierCode TEXT NOT NULL, WarehouseCode TEXT NOT NULL, Status TEXT NOT NULL DEFAULT 'Receiving', InvoiceNo TEXT, InvoiceAmount REAL NOT NULL DEFAULT 0, PoAmount REAL NOT NULL DEFAULT 0, AcceptedAmount REAL NOT NULL DEFAULT 0, VariancePct REAL NOT NULL DEFAULT 0, MatchStatus TEXT NOT NULL DEFAULT 'Pending', InspectedBy TEXT, Note TEXT, CreatedAt TEXT NOT NULL, PostedAt TEXT)",
            "CREATE TABLE IF NOT EXISTS GoodsReceiptLines (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, GoodsReceiptId INTEGER NOT NULL, Sku TEXT NOT NULL, PartName TEXT NOT NULL, OrderedQty INTEGER NOT NULL DEFAULT 0, ReceivedQty INTEGER NOT NULL DEFAULT 0, AcceptedQty INTEGER NOT NULL DEFAULT 0, RejectedQty INTEGER NOT NULL DEFAULT 0, TargetBinCode TEXT NOT NULL, LotNo TEXT NOT NULL DEFAULT '', UnitCost REAL NOT NULL DEFAULT 0, ExpiryDate TEXT, IqcNote TEXT)",
            "CREATE TABLE IF NOT EXISTS CoreReturns (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, CoreNo TEXT NOT NULL, ReqNo TEXT NOT NULL, RoNo TEXT NOT NULL, Sku TEXT NOT NULL, PartName TEXT NOT NULL, TechnicianName TEXT NOT NULL, CoreBinCode TEXT NOT NULL DEFAULT 'X1-01', Qty INTEGER NOT NULL DEFAULT 1, Status TEXT NOT NULL DEFAULT 'PendingFromTech', CoreValue REAL NOT NULL DEFAULT 0, WarrantyClaimNo TEXT, InspectionNote TEXT, CreatedAt TEXT NOT NULL, ReceivedAt TEXT, ClosedAt TEXT)",
            "CREATE TABLE IF NOT EXISTS SalesReturns (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, RmaNo TEXT NOT NULL, OrderNo TEXT NOT NULL, DealerCode TEXT NOT NULL, WarehouseCode TEXT NOT NULL DEFAULT 'KHO-PT01', Status TEXT NOT NULL DEFAULT 'Requested', TotalRefund REAL NOT NULL DEFAULT 0, Reason TEXT NOT NULL DEFAULT '', CreatedBy TEXT, CreatedAt TEXT NOT NULL, ProcessedAt TEXT)",
            "CREATE TABLE IF NOT EXISTS SalesReturnLines (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, SalesReturnId INTEGER NOT NULL, Sku TEXT NOT NULL, PartName TEXT NOT NULL, Qty INTEGER NOT NULL DEFAULT 0, UnitPrice REAL NOT NULL DEFAULT 0, Condition TEXT NOT NULL DEFAULT 'Good', LineRefund REAL NOT NULL DEFAULT 0)",
            // P0 & P1 new columns on existing SQLite tables
            "ALTER TABLE Warehouses ADD COLUMN InventoryLevelCode TEXT NOT NULL DEFAULT 'CAP-1'",
            "ALTER TABLE Orders ADD COLUMN OrderType TEXT NOT NULL DEFAULT 'Stock'",
            "ALTER TABLE Orders ADD COLUMN PriceListCode TEXT NULL",
            "ALTER TABLE Orders ADD COLUMN Subtotal REAL NOT NULL DEFAULT 0",
            "ALTER TABLE Orders ADD COLUMN DiscountTotal REAL NOT NULL DEFAULT 0",
            "ALTER TABLE Orders ADD COLUMN CreditOverrideBy TEXT NULL",
            "ALTER TABLE Orders ADD COLUMN CreditOverrideAt TEXT NULL",
            "ALTER TABLE Orders ADD COLUMN CreatedBy TEXT NULL",
            "ALTER TABLE OrderLines ADD COLUMN OriginalSku TEXT NULL",
            "ALTER TABLE OrderLines ADD COLUMN AllocatedQty INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE OrderLines ADD COLUMN DeliveredQty INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE OrderLines ADD COLUMN BackorderQty INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE OrderLines ADD COLUMN ListPrice REAL NOT NULL DEFAULT 0",
            "ALTER TABLE OrderLines ADD COLUMN DiscountPct REAL NOT NULL DEFAULT 0",
            "ALTER TABLE PurchaseOrders ADD COLUMN OrderType TEXT NOT NULL DEFAULT 'Stock'",
            "ALTER TABLE PurchaseOrders ADD COLUMN ApprovedBy TEXT NULL",
            "ALTER TABLE WorkshopRequisitions ADD COLUMN PayerType TEXT NOT NULL DEFAULT 'Customer'",
            "ALTER TABLE WorkshopRequisitions ADD COLUMN WarrantyClaimNo TEXT NULL",
            "ALTER TABLE WorkshopRequisitions ADD COLUMN IsSettled INTEGER NOT NULL DEFAULT 0",
            "ALTER TABLE WorkshopRequisitions ADD COLUMN SettledAt TEXT NULL",
            "ALTER TABLE WorkshopRequisitions ADD COLUMN CreatedBy TEXT NULL",
            "ALTER TABLE StockTransfers ADD COLUMN OsdClaimNo TEXT NULL",
            "ALTER TABLE GoodsReceipts ADD COLUMN CreatedBy TEXT NULL",
            "ALTER TABLE GoodsReceipts ADD COLUMN RowVersion INTEGER NOT NULL DEFAULT 1",
            "ALTER TABLE SalesReturns ADD COLUMN RestockedAmount REAL NOT NULL DEFAULT 0",
            "ALTER TABLE SalesReturns ADD COLUMN CreditNoteNo TEXT NULL",
            "CREATE TABLE IF NOT EXISTS ImportShipments (Id INTEGER PRIMARY KEY AUTOINCREMENT, TenantId TEXT NOT NULL, ShipmentCode TEXT NOT NULL, SupplierId INTEGER NOT NULL, PurchaseOrderId INTEGER NULL, ContainerNo TEXT NOT NULL DEFAULT '', BillOfLadingNo TEXT NOT NULL DEFAULT '', VesselOrFlight TEXT NOT NULL DEFAULT '', EtaDate TEXT NOT NULL, ReceivedDate TEXT NULL, Status TEXT NOT NULL DEFAULT 'Planned', PackingListJson TEXT NOT NULL DEFAULT '[]', TotalFobValue REAL NOT NULL DEFAULT 0, FreightCost REAL NOT NULL DEFAULT 0, InsuranceCost REAL NOT NULL DEFAULT 0, ImportDutyCost REAL NOT NULL DEFAULT 0, PortHandlingCost REAL NOT NULL DEFAULT 0, TotalLandedCost REAL NOT NULL DEFAULT 0, LandedCostAllocated INTEGER NOT NULL DEFAULT 0, Notes TEXT NULL, CreatedBy TEXT NOT NULL DEFAULT 'system', CreatedAt TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS ImportShipmentLines (Id INTEGER PRIMARY KEY AUTOINCREMENT, TenantId TEXT NOT NULL, ShipmentId INTEGER NOT NULL, PartId INTEGER NOT NULL, PartCode TEXT NOT NULL, PartName TEXT NOT NULL, ExpectedQty INTEGER NOT NULL DEFAULT 0, ReceivedQty INTEGER NOT NULL DEFAULT 0, UnitFobPrice REAL NOT NULL DEFAULT 0, AllocatedLandedUnitCost REAL NOT NULL DEFAULT 0, BoxOrPalletNo TEXT NOT NULL DEFAULT '')",
            "CREATE TABLE IF NOT EXISTS WavePickBatches (Id INTEGER PRIMARY KEY AUTOINCREMENT, TenantId TEXT NOT NULL, WaveCode TEXT NOT NULL, WarehouseId INTEGER NOT NULL, AssignedPicker TEXT NOT NULL DEFAULT '', Status TEXT NOT NULL DEFAULT 'Open', TotalLines INTEGER NOT NULL DEFAULT 0, PickedLines INTEGER NOT NULL DEFAULT 0, PodSignedBy TEXT NULL, PodSignedAt TEXT NULL, PodNotes TEXT NULL, CreatedAt TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS WavePickLines (Id INTEGER PRIMARY KEY AUTOINCREMENT, TenantId TEXT NOT NULL, WaveId INTEGER NOT NULL, SourceDocType TEXT NOT NULL DEFAULT 'B2B', SourceDocCode TEXT NOT NULL DEFAULT '', PartId INTEGER NOT NULL, PartCode TEXT NOT NULL, SuggestedBinCode TEXT NOT NULL DEFAULT '', LotNumber TEXT NOT NULL DEFAULT 'DEFAULT', ExpiryDate TEXT NULL, RequiredQty INTEGER NOT NULL DEFAULT 0, PickedQty INTEGER NOT NULL DEFAULT 0, ScannedBarcode TEXT NULL, IsPicked INTEGER NOT NULL DEFAULT 0)",
            "CREATE TABLE IF NOT EXISTS PartKitBoms (Id INTEGER PRIMARY KEY AUTOINCREMENT, TenantId TEXT NOT NULL, KitPartId INTEGER NOT NULL, KitPartCode TEXT NOT NULL, KitName TEXT NOT NULL, ComponentPartId INTEGER NOT NULL, ComponentPartCode TEXT NOT NULL, ComponentQty INTEGER NOT NULL DEFAULT 1, Notes TEXT NULL, IsActive INTEGER NOT NULL DEFAULT 1)",
            "CREATE TABLE IF NOT EXISTS PartQualityClaims (Id INTEGER PRIMARY KEY AUTOINCREMENT, TenantId TEXT NOT NULL, ClaimCode TEXT NOT NULL, PartId INTEGER NOT NULL, PartCode TEXT NOT NULL, LotNumber TEXT NOT NULL DEFAULT '', DealerId INTEGER NULL, RepairOrderCode TEXT NULL, DefectCategory TEXT NOT NULL DEFAULT 'Lỗi sản xuất', QtyAffected INTEGER NOT NULL DEFAULT 0, ClaimAmount REAL NOT NULL DEFAULT 0, Status TEXT NOT NULL DEFAULT 'Submitted', EvidenceNotes TEXT NULL, ResolutionNotes TEXT NULL, CreatedBy TEXT NOT NULL DEFAULT 'system', CreatedAt TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS PartRecallCampaigns (Id INTEGER PRIMARY KEY AUTOINCREMENT, TenantId TEXT NOT NULL, RecallCode TEXT NOT NULL, Title TEXT NOT NULL, PartId INTEGER NOT NULL, PartCode TEXT NOT NULL, AffectedLotPattern TEXT NOT NULL DEFAULT '', Severity TEXT NOT NULL DEFAULT 'Cao', IssuedDate TEXT NOT NULL, Status TEXT NOT NULL DEFAULT 'Active', QuarantineWarehouseId INTEGER NULL, AffectedQty INTEGER NOT NULL DEFAULT 0, QuarantinedQty INTEGER NOT NULL DEFAULT 0, Notes TEXT NULL)",
            "CREATE TABLE IF NOT EXISTS IssuedEInvoices (Id INTEGER PRIMARY KEY AUTOINCREMENT, TenantId TEXT NOT NULL, InvoiceNo TEXT NOT NULL, InvoiceSeries TEXT NOT NULL DEFAULT 'C26TPT', FormNo TEXT NOT NULL DEFAULT '1', SalesInvoiceId INTEGER NULL, B2BOrderId INTEGER NULL, BuyerName TEXT NOT NULL DEFAULT '', BuyerTaxCode TEXT NOT NULL DEFAULT '', BuyerAddress TEXT NOT NULL DEFAULT '', OrgCertId INTEGER NULL, EInvoiceConfigId INTEGER NULL, Subtotal REAL NOT NULL DEFAULT 0, VatAmount REAL NOT NULL DEFAULT 0, TotalAmount REAL NOT NULL DEFAULT 0, TaxAuthorityCode TEXT NOT NULL DEFAULT '', Status TEXT NOT NULL DEFAULT 'Draft', XmlPayload TEXT NOT NULL DEFAULT '', SignedHashSha256 TEXT NOT NULL DEFAULT '', IssuedBy TEXT NOT NULL DEFAULT 'system', IssuedAt TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS EntityAuditLogs (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrgId TEXT NOT NULL, EntityType TEXT NOT NULL, EntityId TEXT NOT NULL, EntityLabel TEXT NULL, Action TEXT NOT NULL, ActionLabel TEXT NOT NULL, Actor TEXT NOT NULL, ActorRole TEXT NOT NULL, BeforeJson TEXT NOT NULL DEFAULT '{}', AfterJson TEXT NOT NULL DEFAULT '{}', FieldChangesJson TEXT NOT NULL DEFAULT '[]', ChangedFieldCount INTEGER NOT NULL DEFAULT 0, Note TEXT NULL, CreatedAtUtc TEXT NOT NULL)",
            "CREATE INDEX IF NOT EXISTS IX_EntityAuditLogs_OrgId_EntityType_EntityId ON EntityAuditLogs(OrgId, EntityType, EntityId)",
            "CREATE INDEX IF NOT EXISTS IX_EntityAuditLogs_OrgId_CreatedAtUtc ON EntityAuditLogs(OrgId, CreatedAtUtc)"
        };
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
        foreach (var s in sqls)
        {
            try
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = s;
                await cmd.ExecuteNonQueryAsync();
            }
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
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"XyzClass\" text NOT NULL DEFAULT 'X'",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"AduQty\" numeric NOT NULL DEFAULT 1.5",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"SafetyStock\" integer NOT NULL DEFAULT 6",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"RequiresCoreReturn\" boolean NOT NULL DEFAULT false",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"IsHazmat\" boolean NOT NULL DEFAULT false",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"LastMovedAt\" timestamp NULL",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"ImageUrl\" text NULL",
            "CREATE TABLE IF NOT EXISTS public.\"MediaAssets\" (\"Id\" uuid PRIMARY KEY, \"OwnerType\" text NOT NULL, \"OwnerId\" text NOT NULL, \"ContentType\" text NOT NULL, \"Base64Data\" text NOT NULL, \"UpdatedAtUtc\" timestamp NOT NULL DEFAULT now())",
            "CREATE INDEX IF NOT EXISTS \"IX_MediaAssets_OwnerType_OwnerId\" ON public.\"MediaAssets\"(\"OwnerType\", \"OwnerId\")",
            "ALTER TABLE public.\"Parts\" ADD COLUMN IF NOT EXISTS \"UpdatedAt\" timestamp NOT NULL DEFAULT now()",
            "ALTER TABLE public.\"StockMovements\" ADD COLUMN IF NOT EXISTS \"UnitCost\" numeric NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"StockMovements\" ADD COLUMN IF NOT EXISTS \"BinCode\" text NULL",
            "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"Note\" text NULL",
            "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"CreditOverrideApproved\" boolean NOT NULL DEFAULT false",
            "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"CreditOverrideReason\" text NULL",
            "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"InvoiceNo\" text NULL",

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
            "CREATE TABLE IF NOT EXISTS public.\"CycleCountLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"CycleCountId\" bigint NOT NULL, \"Sku\" text NOT NULL, \"PartName\" text NOT NULL, \"LocationBin\" text NULL, \"SystemQty\" integer NOT NULL DEFAULT 0, \"CountedQty\" integer NOT NULL DEFAULT 0, \"VarianceQty\" integer NOT NULL DEFAULT 0, \"UnitCost\" numeric NOT NULL DEFAULT 0, \"VarianceValue\" numeric NOT NULL DEFAULT 0, \"Reason\" text NULL)",

            "CREATE TABLE IF NOT EXISTS public.\"PartLots\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"PartSku\" text NOT NULL, \"LotNo\" text NOT NULL, \"ManufacturedDate\" timestamp NOT NULL DEFAULT now(), \"ExpiryDate\" timestamp NULL, \"LastChargeDate\" timestamp NULL, \"SupplierCode\" text NULL, \"GrnNo\" text NULL, \"Status\" text NOT NULL DEFAULT 'Active', \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_PartLots_OrgId_PartSku_LotNo\" ON public.\"PartLots\"(\"OrgId\", \"PartSku\", \"LotNo\")",
            "CREATE TABLE IF NOT EXISTS public.\"PartBinBalances\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"PartSku\" text NOT NULL, \"WarehouseCode\" text NOT NULL, \"BinCode\" text NOT NULL, \"LotNo\" text NOT NULL DEFAULT 'DEFAULT', \"StockCondition\" text NOT NULL DEFAULT 'Good', \"QtyOnHand\" integer NOT NULL DEFAULT 0, \"QtyReserved\" integer NOT NULL DEFAULT 0, \"LastCountedAt\" timestamp NULL)",
            "CREATE TABLE IF NOT EXISTS public.\"BinTransfers\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"TransferNo\" text NOT NULL, \"PartSku\" text NOT NULL, \"WarehouseCode\" text NOT NULL, \"FromBinCode\" text NOT NULL, \"ToBinCode\" text NOT NULL, \"LotNo\" text NOT NULL DEFAULT 'DEFAULT', \"StockCondition\" text NOT NULL DEFAULT 'Good', \"Qty\" integer NOT NULL DEFAULT 0, \"Reason\" text NULL, \"ExecutedBy\" text NULL, \"ExecutedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"VehicleModels\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Brand\" text NOT NULL, \"ModelName\" text NOT NULL, \"YearFrom\" integer NOT NULL DEFAULT 2020, \"YearTo\" integer NOT NULL DEFAULT 2026, \"EngineCode\" text NOT NULL DEFAULT '', \"FuelType\" text NOT NULL DEFAULT 'ICE', \"VinPrefix\" text NOT NULL DEFAULT '')",
            "CREATE TABLE IF NOT EXISTS public.\"PartFitments\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"PartSku\" text NOT NULL, \"VehicleModelId\" bigint NOT NULL, \"ModelLabel\" text NOT NULL DEFAULT '', \"PositionNote\" text NOT NULL DEFAULT '', \"QtyPerVehicle\" integer NOT NULL DEFAULT 1)",
            "CREATE TABLE IF NOT EXISTS public.\"PartSupersessions\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"OldSku\" text NOT NULL, \"NewSku\" text NOT NULL, \"Direction\" text NOT NULL DEFAULT 'OneWay', \"EffectiveDate\" timestamp NOT NULL DEFAULT now(), \"Reason\" text NOT NULL DEFAULT '')",
            "CREATE TABLE IF NOT EXISTS public.\"PriceLists\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"Name\" text NOT NULL, \"Channel\" text NOT NULL DEFAULT 'Dealer_B2B', \"DiscountDefaultPct\" numeric NOT NULL DEFAULT 0, \"ValidFrom\" timestamp NOT NULL DEFAULT now(), \"ValidTo\" timestamp NULL, \"IsActive\" boolean NOT NULL DEFAULT true)",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_PriceLists_OrgId_Code\" ON public.\"PriceLists\"(\"OrgId\", \"Code\")",
            "CREATE TABLE IF NOT EXISTS public.\"PriceListItems\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"PriceListCode\" text NOT NULL, \"PartSku\" text NOT NULL, \"MinQty\" integer NOT NULL DEFAULT 1, \"UnitPrice\" numeric NOT NULL DEFAULT 0, \"DiscountPct\" numeric NOT NULL DEFAULT 0, \"NetPrice\" numeric NOT NULL DEFAULT 0)",
            "CREATE TABLE IF NOT EXISTS public.\"UnitMasters\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"Name\" text NOT NULL, \"BaseUnitCode\" text NULL, \"ConversionFactor\" integer NOT NULL DEFAULT 1, \"Description\" text NULL)",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_UnitMasters_OrgId_Code\" ON public.\"UnitMasters\"(\"OrgId\", \"Code\")",
            "CREATE TABLE IF NOT EXISTS public.\"AdjustmentReasons\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"Name\" text NOT NULL, \"AccountCode\" text NOT NULL DEFAULT '632', \"RequiresApproval\" boolean NOT NULL DEFAULT true, \"MaxAutoValue\" numeric NOT NULL DEFAULT 2000000)",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_AdjustmentReasons_OrgId_Code\" ON public.\"AdjustmentReasons\"(\"OrgId\", \"Code\")",
            "CREATE TABLE IF NOT EXISTS public.\"CarrierMasters\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"Name\" text NOT NULL, \"TrackingUrlTemplate\" text NULL, \"ContactPhone\" text NULL, \"CodSupported\" boolean NOT NULL DEFAULT true, \"AvgTransitDays\" integer NOT NULL DEFAULT 2)",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_CarrierMasters_OrgId_Code\" ON public.\"CarrierMasters\"(\"OrgId\", \"Code\")",
            "CREATE TABLE IF NOT EXISTS public.\"PurchaseRequisitions\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"PrNo\" text NOT NULL, \"WarehouseCode\" text NOT NULL DEFAULT 'KHO-PT01', \"SupplierCode\" text NOT NULL DEFAULT '', \"Status\" text NOT NULL DEFAULT 'Draft', \"TotalEstimatedCost\" numeric NOT NULL DEFAULT 0, \"RequestedBy\" text NOT NULL DEFAULT 'Auto', \"ApprovedBy\" text NULL, \"ConvertedPoNo\" text NULL, \"Note\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"ApprovedAt\" timestamp NULL)",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_PurchaseRequisitions_OrgId_PrNo\" ON public.\"PurchaseRequisitions\"(\"OrgId\", \"PrNo\")",
            "CREATE TABLE IF NOT EXISTS public.\"PurchaseRequisitionLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"PurchaseRequisitionId\" bigint NOT NULL, \"Sku\" text NOT NULL, \"PartName\" text NOT NULL, \"AvailableQty\" integer NOT NULL DEFAULT 0, \"RopQty\" integer NOT NULL DEFAULT 0, \"SuggestedQty\" integer NOT NULL DEFAULT 0, \"UnitCost\" numeric NOT NULL DEFAULT 0, \"LineTotal\" numeric NOT NULL DEFAULT 0)",
            "CREATE TABLE IF NOT EXISTS public.\"GoodsReceipts\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"GrnNo\" text NOT NULL, \"PoNo\" text NOT NULL, \"SupplierCode\" text NOT NULL DEFAULT '', \"WarehouseCode\" text NOT NULL DEFAULT 'KHO-PT01', \"Status\" text NOT NULL DEFAULT 'Receiving', \"InvoiceNo\" text NULL, \"InvoiceAmount\" numeric NOT NULL DEFAULT 0, \"PoAmount\" numeric NOT NULL DEFAULT 0, \"AcceptedAmount\" numeric NOT NULL DEFAULT 0, \"VariancePct\" numeric NOT NULL DEFAULT 0, \"MatchStatus\" text NOT NULL DEFAULT 'Pending', \"InspectedBy\" text NULL, \"Note\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"PostedAt\" timestamp NULL)",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_GoodsReceipts_OrgId_GrnNo\" ON public.\"GoodsReceipts\"(\"OrgId\", \"GrnNo\")",
            "CREATE TABLE IF NOT EXISTS public.\"GoodsReceiptLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"GoodsReceiptId\" bigint NOT NULL, \"Sku\" text NOT NULL, \"PartName\" text NOT NULL, \"OrderedQty\" integer NOT NULL DEFAULT 0, \"ReceivedQty\" integer NOT NULL DEFAULT 0, \"AcceptedQty\" integer NOT NULL DEFAULT 0, \"RejectedQty\" integer NOT NULL DEFAULT 0, \"TargetBinCode\" text NOT NULL DEFAULT 'A1-01', \"LotNo\" text NOT NULL DEFAULT '', \"UnitCost\" numeric NOT NULL DEFAULT 0, \"ExpiryDate\" timestamp NULL, \"IqcNote\" text NULL)",
            "CREATE TABLE IF NOT EXISTS public.\"CoreReturns\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"CoreNo\" text NOT NULL, \"ReqNo\" text NOT NULL, \"RoNo\" text NOT NULL, \"Sku\" text NOT NULL, \"PartName\" text NOT NULL, \"TechnicianName\" text NOT NULL DEFAULT '', \"CoreBinCode\" text NOT NULL DEFAULT 'X1-01', \"Qty\" integer NOT NULL DEFAULT 1, \"Status\" text NOT NULL DEFAULT 'PendingFromTech', \"CoreValue\" numeric NOT NULL DEFAULT 0, \"WarrantyClaimNo\" text NULL, \"InspectionNote\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"ReceivedAt\" timestamp NULL, \"ClosedAt\" timestamp NULL)",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_CoreReturns_OrgId_CoreNo\" ON public.\"CoreReturns\"(\"OrgId\", \"CoreNo\")",
            "CREATE TABLE IF NOT EXISTS public.\"SalesReturns\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"RmaNo\" text NOT NULL, \"OrderNo\" text NOT NULL, \"DealerCode\" text NOT NULL, \"WarehouseCode\" text NOT NULL DEFAULT 'KHO-PT01', \"Status\" text NOT NULL DEFAULT 'Requested', \"TotalRefund\" numeric NOT NULL DEFAULT 0, \"Reason\" text NOT NULL DEFAULT '', \"CreatedBy\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"ProcessedAt\" timestamp NULL)",
            "CREATE UNIQUE INDEX IF NOT EXISTS \"IX_SalesReturns_OrgId_RmaNo\" ON public.\"SalesReturns\"(\"OrgId\", \"RmaNo\")",
            "CREATE TABLE IF NOT EXISTS public.\"SalesReturnLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"SalesReturnId\" bigint NOT NULL, \"Sku\" text NOT NULL, \"PartName\" text NOT NULL, \"Qty\" integer NOT NULL DEFAULT 0, \"UnitPrice\" numeric NOT NULL DEFAULT 0, \"Condition\" text NOT NULL DEFAULT 'Good', \"LineRefund\" numeric NOT NULL DEFAULT 0)",

            // P0 & P1 columns + 22 PPPT tables on Neon PostgreSQL
            "ALTER TABLE public.\"Warehouses\" ADD COLUMN IF NOT EXISTS \"InventoryLevelCode\" text NOT NULL DEFAULT 'CAP-1'",
            "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"OrderType\" text NOT NULL DEFAULT 'Stock'",
            "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"PriceListCode\" text NULL",
            "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"Subtotal\" numeric NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"DiscountTotal\" numeric NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"CreditOverrideBy\" text NULL",
            "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"CreditOverrideAt\" timestamp NULL",
            "ALTER TABLE public.\"Orders\" ADD COLUMN IF NOT EXISTS \"CreatedBy\" text NULL",
            "ALTER TABLE public.\"OrderLines\" ADD COLUMN IF NOT EXISTS \"OriginalSku\" text NULL",
            "ALTER TABLE public.\"OrderLines\" ADD COLUMN IF NOT EXISTS \"AllocatedQty\" integer NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"OrderLines\" ADD COLUMN IF NOT EXISTS \"DeliveredQty\" integer NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"OrderLines\" ADD COLUMN IF NOT EXISTS \"BackorderQty\" integer NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"OrderLines\" ADD COLUMN IF NOT EXISTS \"ListPrice\" numeric NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"OrderLines\" ADD COLUMN IF NOT EXISTS \"DiscountPct\" numeric NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"PurchaseOrders\" ADD COLUMN IF NOT EXISTS \"OrderType\" text NOT NULL DEFAULT 'Stock'",
            "ALTER TABLE public.\"PurchaseOrders\" ADD COLUMN IF NOT EXISTS \"ApprovedBy\" text NULL",
            "ALTER TABLE public.\"WorkshopRequisitions\" ADD COLUMN IF NOT EXISTS \"PayerType\" text NOT NULL DEFAULT 'Customer'",
            "ALTER TABLE public.\"WorkshopRequisitions\" ADD COLUMN IF NOT EXISTS \"WarrantyClaimNo\" text NULL",
            "ALTER TABLE public.\"WorkshopRequisitions\" ADD COLUMN IF NOT EXISTS \"IsSettled\" boolean NOT NULL DEFAULT false",
            "ALTER TABLE public.\"WorkshopRequisitions\" ADD COLUMN IF NOT EXISTS \"SettledAt\" timestamp NULL",
            "ALTER TABLE public.\"WorkshopRequisitions\" ADD COLUMN IF NOT EXISTS \"CreatedBy\" text NULL",
            "ALTER TABLE public.\"StockTransfers\" ADD COLUMN IF NOT EXISTS \"OsdClaimNo\" text NULL",
            "ALTER TABLE public.\"GoodsReceipts\" ADD COLUMN IF NOT EXISTS \"CreatedBy\" text NULL",
            "ALTER TABLE public.\"GoodsReceipts\" ADD COLUMN IF NOT EXISTS \"RowVersion\" integer NOT NULL DEFAULT 1",
            "ALTER TABLE public.\"SalesReturns\" ADD COLUMN IF NOT EXISTS \"RestockedAmount\" numeric NOT NULL DEFAULT 0",
            "ALTER TABLE public.\"SalesReturns\" ADD COLUMN IF NOT EXISTS \"CreditNoteNo\" text NULL",

            "CREATE TABLE IF NOT EXISTS public.\"DocumentSequences\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"DocType\" text NOT NULL, \"PeriodYm\" text NOT NULL, \"LastNumber\" integer NOT NULL DEFAULT 0)",
            "CREATE TABLE IF NOT EXISTS public.\"UserWarehouseScopes\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"UserEmail\" text NOT NULL, \"FullName\" text NOT NULL DEFAULT '', \"WarehouseCode\" text NOT NULL DEFAULT 'KHO-PT01', \"Role\" text NOT NULL DEFAULT 'Staff', \"CanView\" boolean NOT NULL DEFAULT true, \"CanCreate\" boolean NOT NULL DEFAULT true, \"CanApprove\" boolean NOT NULL DEFAULT false, \"MaxOverrideAmount\" numeric NOT NULL DEFAULT 0, \"IsActive\" boolean NOT NULL DEFAULT true, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"InventoryTypeMasters\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"Name\" text NOT NULL, \"Description\" text NULL, \"AllowOutboundSale\" boolean NOT NULL DEFAULT true, \"IsActive\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"InventoryLevelTypeMasters\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"Name\" text NOT NULL, \"LevelOrder\" integer NOT NULL DEFAULT 1, \"Description\" text NULL, \"IsActive\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"SalesChannelMasters\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"Name\" text NOT NULL, \"DefaultDiscountPct\" numeric NOT NULL DEFAULT 0, \"PriceListCode\" text NULL, \"IsActive\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"StockOutOrderTypeMasters\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Code\" text NOT NULL, \"Name\" text NOT NULL, \"DefaultDebitAccount\" text NOT NULL DEFAULT '632', \"RequiresApproval\" boolean NOT NULL DEFAULT true, \"IsActive\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"OrgDigitalCerts\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"CertCode\" text NOT NULL, \"SerialNumber\" text NOT NULL, \"SubjectName\" text NOT NULL, \"TaxCode\" text NOT NULL, \"IssuerCa\" text NOT NULL DEFAULT 'VNPT-CA', \"ValidFrom\" timestamp NOT NULL DEFAULT now(), \"ValidTo\" timestamp NOT NULL DEFAULT now(), \"IsDefault\" boolean NOT NULL DEFAULT false, \"Status\" text NOT NULL DEFAULT 'Active')",
            "CREATE TABLE IF NOT EXISTS public.\"EInvoiceSysConfigs\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"SellerTaxCode\" text NOT NULL, \"SellerName\" text NOT NULL, \"SellerAddress\" text NOT NULL, \"InvoiceFormNo\" text NOT NULL DEFAULT '1', \"InvoiceSerial\" text NOT NULL DEFAULT 'C26TPT', \"ProviderName\" text NOT NULL DEFAULT 'QInvoice / Hilo CQT', \"ApiEndpoint\" text NOT NULL DEFAULT '', \"AutoSignEnabled\" boolean NOT NULL DEFAULT true, \"UpdatedAt\" timestamp NOT NULL DEFAULT now(), \"UpdatedBy\" text NULL)",
            "CREATE TABLE IF NOT EXISTS public.\"PriceChangeRequests\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"RequestNo\" text NOT NULL, \"PriceListCode\" text NOT NULL, \"ChannelCode\" text NOT NULL, \"EffectiveDate\" timestamp NOT NULL DEFAULT now(), \"Reason\" text NOT NULL DEFAULT '', \"Status\" text NOT NULL DEFAULT 'Draft', \"CreatedBy\" text NOT NULL DEFAULT 'system', \"ApprovedBy\" text NULL, \"RejectReason\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"ApprovedAt\" timestamp NULL)",
            "CREATE TABLE IF NOT EXISTS public.\"PriceChangeRequestLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"RequestId\" bigint NOT NULL, \"PartSku\" text NOT NULL, \"PartName\" text NOT NULL, \"OldPrice\" numeric NOT NULL DEFAULT 0, \"NewPriceBeforeVat\" numeric NOT NULL DEFAULT 0, \"VatRate\" integer NOT NULL DEFAULT 8, \"NewPriceAfterVat\" numeric NOT NULL DEFAULT 0, \"ChangePct\" numeric NOT NULL DEFAULT 0)",
            "CREATE TABLE IF NOT EXISTS public.\"PriceQuoteRequests\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"RequestNo\" text NOT NULL, \"DealerCode\" text NOT NULL, \"ChannelCode\" text NOT NULL, \"Purpose\" text NOT NULL DEFAULT '', \"Status\" text NOT NULL DEFAULT 'Draft', \"CreatedBy\" text NOT NULL DEFAULT 'system', \"Level1ApprovedBy\" text NULL, \"Level1ApprovedAt\" timestamp NULL, \"Level2ApprovedBy\" text NULL, \"Level2ApprovedAt\" timestamp NULL, \"RejectReason\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"PriceQuoteRequestLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"RequestId\" bigint NOT NULL, \"PartSku\" text NOT NULL, \"PartName\" text NOT NULL, \"Qty\" integer NOT NULL DEFAULT 1, \"CostPrice\" numeric NOT NULL DEFAULT 0, \"ProposedPrice\" numeric NOT NULL DEFAULT 0, \"ApprovedPrice\" numeric NOT NULL DEFAULT 0, \"MarginPct\" numeric NOT NULL DEFAULT 0)",
            "CREATE TABLE IF NOT EXISTS public.\"StockOutOrders\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"OrderNo\" text NOT NULL, \"OrderTypeCode\" text NOT NULL, \"WarehouseCode\" text NOT NULL, \"RefDocNo\" text NULL, \"ReceiverName\" text NOT NULL DEFAULT '', \"Status\" text NOT NULL DEFAULT 'Draft', \"TotalCost\" numeric NOT NULL DEFAULT 0, \"Note\" text NULL, \"CreatedBy\" text NOT NULL DEFAULT 'system', \"ApprovedBy\" text NULL, \"IssuedBy\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"ApprovedAt\" timestamp NULL, \"IssuedAt\" timestamp NULL)",
            "CREATE TABLE IF NOT EXISTS public.\"StockOutOrderLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"StockOutOrderId\" bigint NOT NULL, \"PartSku\" text NOT NULL, \"PartName\" text NOT NULL, \"BinCode\" text NOT NULL DEFAULT 'A1-01', \"RequestedQty\" integer NOT NULL DEFAULT 0, \"IssuedQty\" integer NOT NULL DEFAULT 0, \"UnitCost\" numeric NOT NULL DEFAULT 0, \"LineTotal\" numeric NOT NULL DEFAULT 0)",
            "CREATE TABLE IF NOT EXISTS public.\"ShippingNotes\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"NoteNo\" text NOT NULL, \"RefType\" text NOT NULL, \"RefDocNo\" text NOT NULL, \"WarehouseCode\" text NOT NULL, \"ShipMethodCode\" text NOT NULL, \"CarrierName\" text NOT NULL DEFAULT '', \"TrackingNo\" text NULL, \"DriverName\" text NULL, \"VehiclePlate\" text NULL, \"DestinationAddress\" text NOT NULL DEFAULT '', \"FreightFee\" numeric NOT NULL DEFAULT 0, \"CodAmount\" numeric NOT NULL DEFAULT 0, \"PackageCount\" integer NOT NULL DEFAULT 1, \"TotalWeightKg\" numeric NOT NULL DEFAULT 0, \"Status\" text NOT NULL DEFAULT 'Created', \"PodSignedBy\" text NULL, \"DispatchedAt\" timestamp NULL, \"DeliveredAt\" timestamp NULL, \"CreatedBy\" text NOT NULL DEFAULT 'system', \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"ShippingNoteLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"ShippingNoteId\" bigint NOT NULL, \"PartSku\" text NOT NULL, \"PartName\" text NOT NULL, \"Qty\" integer NOT NULL DEFAULT 0, \"WeightKg\" numeric NOT NULL DEFAULT 0)",
            "CREATE TABLE IF NOT EXISTS public.\"PurchaseInvoiceDocuments\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"DocNo\" text NOT NULL, \"SupplierInvoiceNo\" text NOT NULL, \"SupplierInvoiceSerial\" text NOT NULL DEFAULT '1C26TAA', \"InvoiceDate\" timestamp NOT NULL DEFAULT now(), \"DueDate\" timestamp NOT NULL DEFAULT now(), \"SupplierCode\" text NOT NULL, \"SupplierName\" text NOT NULL DEFAULT '', \"PoNo\" text NOT NULL, \"GrnNo\" text NOT NULL, \"Subtotal\" numeric NOT NULL DEFAULT 0, \"VatAmount\" numeric NOT NULL DEFAULT 0, \"GrandTotal\" numeric NOT NULL DEFAULT 0, \"VarianceAmount\" numeric NOT NULL DEFAULT 0, \"MatchStatus\" text NOT NULL DEFAULT 'Pending', \"Status\" text NOT NULL DEFAULT 'Draft', \"CreatedBy\" text NOT NULL DEFAULT 'system', \"VerifiedBy\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"PostedAt\" timestamp NULL)",
            "CREATE TABLE IF NOT EXISTS public.\"PurchaseInvoiceDocumentLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"PurchaseInvoiceId\" bigint NOT NULL, \"PartSku\" text NOT NULL, \"PartName\" text NOT NULL, \"PoQty\" integer NOT NULL DEFAULT 0, \"GrnAcceptedQty\" integer NOT NULL DEFAULT 0, \"InvoiceQty\" integer NOT NULL DEFAULT 0, \"PoUnitCost\" numeric NOT NULL DEFAULT 0, \"InvoiceUnitCost\" numeric NOT NULL DEFAULT 0, \"VatRate\" integer NOT NULL DEFAULT 8, \"LineSubtotal\" numeric NOT NULL DEFAULT 0, \"LineVat\" numeric NOT NULL DEFAULT 0, \"LineTotal\" numeric NOT NULL DEFAULT 0, \"IsMatched\" boolean NOT NULL DEFAULT false)",
            "CREATE TABLE IF NOT EXISTS public.\"PartsQuotations\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"QuoteNo\" text NOT NULL, \"DealerCode\" text NOT NULL, \"OrderType\" text NOT NULL DEFAULT 'Stock', \"PriceListCode\" text NOT NULL DEFAULT 'BG-DL-TIER1', \"Subtotal\" numeric NOT NULL DEFAULT 0, \"DiscountTotal\" numeric NOT NULL DEFAULT 0, \"GrandTotal\" numeric NOT NULL DEFAULT 0, \"ValidUntil\" timestamp NOT NULL DEFAULT now(), \"Status\" text NOT NULL DEFAULT 'Draft', \"ConvertedOrderNo\" text NULL, \"CreatedBy\" text NOT NULL DEFAULT 'system', \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"PartsQuotationLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"QuotationId\" bigint NOT NULL, \"Sku\" text NOT NULL, \"OriginalSku\" text NOT NULL DEFAULT '', \"PartName\" text NOT NULL, \"Qty\" integer NOT NULL DEFAULT 1, \"ListPrice\" numeric NOT NULL DEFAULT 0, \"DiscountPct\" numeric NOT NULL DEFAULT 0, \"NetPrice\" numeric NOT NULL DEFAULT 0, \"LineTotal\" numeric NOT NULL DEFAULT 0)",
            "CREATE TABLE IF NOT EXISTS public.\"BackorderAllocations\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"OrderNo\" text NOT NULL, \"DealerCode\" text NOT NULL, \"OrderType\" text NOT NULL DEFAULT 'Stock', \"PriorityRank\" integer NOT NULL DEFAULT 4, \"WarehouseCode\" text NOT NULL DEFAULT 'KHO-PT01', \"PartSku\" text NOT NULL, \"PartName\" text NOT NULL, \"RequestedQty\" integer NOT NULL DEFAULT 0, \"AllocatedQty\" integer NOT NULL DEFAULT 0, \"RemainingQty\" integer NOT NULL DEFAULT 0, \"Status\" text NOT NULL DEFAULT 'Open', \"AllocatedByGrnNo\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now(), \"FulfilledAt\" timestamp NULL)",
            "CREATE TABLE IF NOT EXISTS public.\"SalesInvoices\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"InvoiceNo\" text NOT NULL, \"OrderNo\" text NOT NULL, \"DealerCode\" text NOT NULL, \"Subtotal\" numeric NOT NULL DEFAULT 0, \"VatAmount\" numeric NOT NULL DEFAULT 0, \"TotalAmount\" numeric NOT NULL DEFAULT 0, \"PaidAmount\" numeric NOT NULL DEFAULT 0, \"CreditApplied\" numeric NOT NULL DEFAULT 0, \"IssuedAt\" timestamp NOT NULL DEFAULT now(), \"DueDate\" timestamp NOT NULL DEFAULT now(), \"Status\" text NOT NULL DEFAULT 'Unpaid', \"TaxAuthorityCode\" text NULL, \"CertSerial\" text NULL)",
            "CREATE TABLE IF NOT EXISTS public.\"DealerPaymentReceipts\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"ReceiptNo\" text NOT NULL, \"DealerCode\" text NOT NULL, \"InvoiceNo\" text NULL, \"Amount\" numeric NOT NULL DEFAULT 0, \"PaymentMethod\" text NOT NULL DEFAULT 'BankTransfer', \"BankRef\" text NULL, \"CreatedBy\" text NOT NULL DEFAULT 'system', \"PaidAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"CreditNotes\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"CreditNoteNo\" text NOT NULL, \"RmaNo\" text NOT NULL, \"OrderNo\" text NOT NULL, \"DealerCode\" text NOT NULL, \"Amount\" numeric NOT NULL DEFAULT 0, \"Reason\" text NOT NULL DEFAULT '', \"IssuedBy\" text NOT NULL DEFAULT 'system', \"IssuedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"InventoryPeriods\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"PeriodYm\" text NOT NULL, \"StartDate\" timestamp NOT NULL, \"EndDate\" timestamp NOT NULL, \"IsClosed\" boolean NOT NULL DEFAULT false, \"ClosedBy\" text NULL, \"ClosedAt\" timestamp NULL)",
            "CREATE TABLE IF NOT EXISTS public.\"PeriodClosingSnapshots\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"PeriodYm\" text NOT NULL, \"WarehouseCode\" text NOT NULL, \"PartSku\" text NOT NULL, \"ClosingQty\" integer NOT NULL DEFAULT 0, \"ClosingUnitCost\" numeric NOT NULL DEFAULT 0, \"ClosingValue\" numeric NOT NULL DEFAULT 0)",
            "CREATE TABLE IF NOT EXISTS public.\"InventoryJournalEntries\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"JournalNo\" text NOT NULL, \"PeriodYm\" text NOT NULL, \"RefType\" text NOT NULL, \"RefNo\" text NOT NULL, \"DebitAccount\" text NOT NULL, \"CreditAccount\" text NOT NULL, \"Amount\" numeric NOT NULL DEFAULT 0, \"Description\" text NOT NULL DEFAULT '', \"PostedBy\" text NOT NULL DEFAULT 'system', \"PostedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"OsdClaims\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"ClaimNo\" text NOT NULL, \"SourceType\" text NOT NULL, \"RefDocNo\" text NOT NULL, \"PartSku\" text NOT NULL, \"PartName\" text NOT NULL, \"ClaimType\" text NOT NULL, \"ClaimQty\" integer NOT NULL DEFAULT 0, \"ClaimValue\" numeric NOT NULL DEFAULT 0, \"Status\" text NOT NULL DEFAULT 'Open', \"Note\" text NULL, \"CreatedBy\" text NOT NULL DEFAULT 'system', \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"PriceSyncJobRuns\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"Tid\" text NOT NULL, \"TriggeredBy\" text NOT NULL DEFAULT 'Scheduler-23h', \"OverallStatus\" text NOT NULL DEFAULT 'Success', \"Block1InactiveStatus\" text NOT NULL DEFAULT 'OK', \"Block1Count\" integer NOT NULL DEFAULT 0, \"Block2ActiveStatus\" text NOT NULL DEFAULT 'OK', \"Block2Count\" integer NOT NULL DEFAULT 0, \"Block3SendDmsStatus\" text NOT NULL DEFAULT 'OK', \"Block3Count\" integer NOT NULL DEFAULT 0, \"Block4SendMailStatus\" text NOT NULL DEFAULT 'OK', \"TotalAttempts\" integer NOT NULL DEFAULT 4, \"EmailNotified\" boolean NOT NULL DEFAULT true, \"LogDetail\" text NULL, \"StartedAt\" timestamp NOT NULL DEFAULT now(), \"FinishedAt\" timestamp NOT NULL DEFAULT now())",

            // P2 Enterprise Tables on Neon PostgreSQL
            "CREATE TABLE IF NOT EXISTS public.\"ImportShipments\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"TenantId\" uuid NOT NULL, \"ShipmentCode\" text NOT NULL, \"SupplierId\" bigint NOT NULL, \"PurchaseOrderId\" bigint NULL, \"ContainerNo\" text NOT NULL DEFAULT '', \"BillOfLadingNo\" text NOT NULL DEFAULT '', \"VesselOrFlight\" text NOT NULL DEFAULT '', \"EtaDate\" timestamp NOT NULL DEFAULT now(), \"ReceivedDate\" timestamp NULL, \"Status\" text NOT NULL DEFAULT 'Planned', \"PackingListJson\" text NOT NULL DEFAULT '[]', \"TotalFobValue\" numeric NOT NULL DEFAULT 0, \"FreightCost\" numeric NOT NULL DEFAULT 0, \"InsuranceCost\" numeric NOT NULL DEFAULT 0, \"ImportDutyCost\" numeric NOT NULL DEFAULT 0, \"PortHandlingCost\" numeric NOT NULL DEFAULT 0, \"TotalLandedCost\" numeric NOT NULL DEFAULT 0, \"LandedCostAllocated\" boolean NOT NULL DEFAULT false, \"Notes\" text NULL, \"CreatedBy\" text NOT NULL DEFAULT 'system', \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"ImportShipmentLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"TenantId\" uuid NOT NULL, \"ShipmentId\" bigint NOT NULL, \"PartId\" bigint NOT NULL, \"PartCode\" text NOT NULL, \"PartName\" text NOT NULL, \"ExpectedQty\" integer NOT NULL DEFAULT 0, \"ReceivedQty\" integer NOT NULL DEFAULT 0, \"UnitFobPrice\" numeric NOT NULL DEFAULT 0, \"AllocatedLandedUnitCost\" numeric NOT NULL DEFAULT 0, \"BoxOrPalletNo\" text NOT NULL DEFAULT '')",
            "CREATE TABLE IF NOT EXISTS public.\"WavePickBatches\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"TenantId\" uuid NOT NULL, \"WaveCode\" text NOT NULL, \"WarehouseId\" bigint NOT NULL, \"AssignedPicker\" text NOT NULL DEFAULT '', \"Status\" text NOT NULL DEFAULT 'Open', \"TotalLines\" integer NOT NULL DEFAULT 0, \"PickedLines\" integer NOT NULL DEFAULT 0, \"PodSignedBy\" text NULL, \"PodSignedAt\" timestamp NULL, \"PodNotes\" text NULL, \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"WavePickLines\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"TenantId\" uuid NOT NULL, \"WaveId\" bigint NOT NULL, \"SourceDocType\" text NOT NULL DEFAULT 'B2B', \"SourceDocCode\" text NOT NULL DEFAULT '', \"PartId\" bigint NOT NULL, \"PartCode\" text NOT NULL, \"SuggestedBinCode\" text NOT NULL DEFAULT '', \"LotNumber\" text NOT NULL DEFAULT 'DEFAULT', \"ExpiryDate\" timestamp NULL, \"RequiredQty\" integer NOT NULL DEFAULT 0, \"PickedQty\" integer NOT NULL DEFAULT 0, \"ScannedBarcode\" text NULL, \"IsPicked\" boolean NOT NULL DEFAULT false)",
            "CREATE TABLE IF NOT EXISTS public.\"PartKitBoms\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"TenantId\" uuid NOT NULL, \"KitPartId\" bigint NOT NULL, \"KitPartCode\" text NOT NULL, \"KitName\" text NOT NULL, \"ComponentPartId\" bigint NOT NULL, \"ComponentPartCode\" text NOT NULL, \"ComponentQty\" integer NOT NULL DEFAULT 1, \"Notes\" text NULL, \"IsActive\" boolean NOT NULL DEFAULT true)",
            "CREATE TABLE IF NOT EXISTS public.\"PartQualityClaims\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"TenantId\" uuid NOT NULL, \"ClaimCode\" text NOT NULL, \"PartId\" bigint NOT NULL, \"PartCode\" text NOT NULL, \"LotNumber\" text NOT NULL DEFAULT '', \"DealerId\" bigint NULL, \"RepairOrderCode\" text NULL, \"DefectCategory\" text NOT NULL DEFAULT 'Lỗi sản xuất', \"QtyAffected\" integer NOT NULL DEFAULT 0, \"ClaimAmount\" numeric NOT NULL DEFAULT 0, \"Status\" text NOT NULL DEFAULT 'Submitted', \"EvidenceNotes\" text NULL, \"ResolutionNotes\" text NULL, \"CreatedBy\" text NOT NULL DEFAULT 'system', \"CreatedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"PartRecallCampaigns\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"TenantId\" uuid NOT NULL, \"RecallCode\" text NOT NULL, \"Title\" text NOT NULL, \"PartId\" bigint NOT NULL, \"PartCode\" text NOT NULL, \"AffectedLotPattern\" text NOT NULL DEFAULT '', \"Severity\" text NOT NULL DEFAULT 'Cao', \"IssuedDate\" timestamp NOT NULL DEFAULT now(), \"Status\" text NOT NULL DEFAULT 'Active', \"QuarantineWarehouseId\" bigint NULL, \"AffectedQty\" integer NOT NULL DEFAULT 0, \"QuarantinedQty\" integer NOT NULL DEFAULT 0, \"Notes\" text NULL)",
            "CREATE TABLE IF NOT EXISTS public.\"IssuedEInvoices\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"TenantId\" uuid NOT NULL, \"InvoiceNo\" text NOT NULL, \"InvoiceSeries\" text NOT NULL DEFAULT 'C26TPT', \"FormNo\" text NOT NULL DEFAULT '1', \"SalesInvoiceId\" bigint NULL, \"B2BOrderId\" bigint NULL, \"BuyerName\" text NOT NULL DEFAULT '', \"BuyerTaxCode\" text NOT NULL DEFAULT '', \"BuyerAddress\" text NOT NULL DEFAULT '', \"OrgCertId\" bigint NULL, \"EInvoiceConfigId\" bigint NULL, \"Subtotal\" numeric NOT NULL DEFAULT 0, \"VatAmount\" numeric NOT NULL DEFAULT 0, \"TotalAmount\" numeric NOT NULL DEFAULT 0, \"TaxAuthorityCode\" text NOT NULL DEFAULT '', \"Status\" text NOT NULL DEFAULT 'Draft', \"XmlPayload\" text NOT NULL DEFAULT '', \"SignedHashSha256\" text NOT NULL DEFAULT '', \"IssuedBy\" text NOT NULL DEFAULT 'system', \"IssuedAt\" timestamp NOT NULL DEFAULT now())",
            "CREATE TABLE IF NOT EXISTS public.\"EntityAuditLogs\" (\"Id\" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, \"OrgId\" uuid NOT NULL, \"EntityType\" text NOT NULL, \"EntityId\" text NOT NULL, \"EntityLabel\" text NULL, \"Action\" text NOT NULL, \"ActionLabel\" text NOT NULL, \"Actor\" text NOT NULL, \"ActorRole\" text NOT NULL, \"BeforeJson\" text NOT NULL DEFAULT '{}', \"AfterJson\" text NOT NULL DEFAULT '{}', \"FieldChangesJson\" text NOT NULL DEFAULT '[]', \"ChangedFieldCount\" integer NOT NULL DEFAULT 0, \"Note\" text NULL, \"CreatedAtUtc\" timestamp NOT NULL DEFAULT now())",
            "CREATE INDEX IF NOT EXISTS \"IX_EntityAuditLogs_OrgId_EntityType_EntityId\" ON public.\"EntityAuditLogs\"(\"OrgId\", \"EntityType\", \"EntityId\")",
            "CREATE INDEX IF NOT EXISTS \"IX_EntityAuditLogs_OrgId_CreatedAtUtc\" ON public.\"EntityAuditLogs\"(\"OrgId\", \"CreatedAtUtc\")"
        };
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
        foreach (var s in sqls)
        {
            try
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = s;
                await cmd.ExecuteNonQueryAsync();
            }
            catch (Exception ex) { Log.Warning("Postgres schema migration ({Sql}): {Msg}", s, ex.Message); }
        }
    }

    private static async Task SeedPpptEnterpriseDataAsync(AppDbContext db)
    {
        var org = TenantContext.DefaultOrgId;
        var now = DateTime.Now;

        if (!await db.InventoryTypeMasters.AnyAsync(x => x.OrgId == org))
        {
            db.InventoryTypeMasters.AddRange(
                new InventoryTypeMaster { OrgId = org, Code = "HUB", Name = "Kho Trung tâm Phân phối (PPPT)", Description = "Kho tổng nhận hàng OEM & phân phối toàn quốc", AllowOutboundSale = true },
                new InventoryTypeMaster { OrgId = org, Code = "BRANCH", Name = "Kho Chi nhánh Vùng", Description = "Kho vùng miền Trung / miền Nam", AllowOutboundSale = true },
                new InventoryTypeMaster { OrgId = org, Code = "WORKSHOP", Name = "Kho Cấp phát Xưởng 3S", Description = "Kho cấp phát trực tiếp theo Lệnh sửa chữa RO", AllowOutboundSale = true },
                new InventoryTypeMaster { OrgId = org, Code = "QUARANTINE", Name = "Kho Cách ly IQC / Hàng hỏng", Description = "Không cho phép xuất bán thương mại", AllowOutboundSale = false },
                new InventoryTypeMaster { OrgId = org, Code = "IN_TRANSIT", Name = "Kho Hàng đang đi đường", Description = "Treo tồn giữa kho xuất và kho nhận", AllowOutboundSale = false });
        }

        if (!await db.InventoryLevelTypeMasters.AnyAsync(x => x.OrgId == org))
        {
            db.InventoryLevelTypeMasters.AddRange(
                new InventoryLevelTypeMaster { OrgId = org, Code = "CAP-1", Name = "Cấp 1 · Kho Trung tâm Hãng", LevelOrder = 1, Description = "Nhập khẩu trực tiếp OEM / Mobis" },
                new InventoryLevelTypeMaster { OrgId = org, Code = "CAP-2", Name = "Cấp 2 · Kho Phân phối Vùng", LevelOrder = 2, Description = "Phân phối cho cụm đại lý 3S" },
                new InventoryLevelTypeMaster { OrgId = org, Code = "CAP-3", Name = "Cấp 3 · Kho Đại lý / Xưởng 3S", LevelOrder = 3, Description = "Xuất bán lẻ & lắp đặt RO" });
        }

        if (!await db.SalesChannelMasters.AnyAsync(x => x.OrgId == org))
        {
            db.SalesChannelMasters.AddRange(
                new SalesChannelMaster { OrgId = org, Code = "DEALER_B2B", Name = "Kênh Đại lý 3S (B2B)", DefaultDiscountPct = 12, PriceListCode = "BG-DL-TIER1" },
                new SalesChannelMaster { OrgId = org, Code = "WORKSHOP_3S", Name = "Kênh Xưởng Dịch vụ 3S", DefaultDiscountPct = 0, PriceListCode = "BG-XUONG-3S" },
                new SalesChannelMaster { OrgId = org, Code = "WARRANTY_OEM", Name = "Kênh Bảo hành Hãng (Claim)", DefaultDiscountPct = 18, PriceListCode = "BG-BAO-HANH" },
                new SalesChannelMaster { OrgId = org, Code = "FLEET", Name = "Kênh Đội xe Doanh nghiệp", DefaultDiscountPct = 8, PriceListCode = "BG-DL-TIER2" });
        }

        if (!await db.StockOutOrderTypeMasters.AnyAsync(x => x.OrgId == org))
        {
            db.StockOutOrderTypeMasters.AddRange(
                new StockOutOrderTypeMaster { OrgId = org, Code = "XK-BAN", Name = "Xuất bán Đại lý B2B", DefaultDebitAccount = "632", RequiresApproval = true },
                new StockOutOrderTypeMaster { OrgId = org, Code = "XK-XUONG", Name = "Xuất cấp Xưởng dịch vụ RO", DefaultDebitAccount = "632", RequiresApproval = false },
                new StockOutOrderTypeMaster { OrgId = org, Code = "XK-BH", Name = "Xuất Bảo hành Hãng", DefaultDebitAccount = "641", RequiresApproval = true },
                new StockOutOrderTypeMaster { OrgId = org, Code = "XK-NOIBO", Name = "Xuất sử dụng Nội bộ", DefaultDebitAccount = "642", RequiresApproval = true },
                new StockOutOrderTypeMaster { OrgId = org, Code = "XK-HUY", Name = "Xuất hủy / Thanh lý hàng hỏng", DefaultDebitAccount = "811", RequiresApproval = true });
        }

        if (!await db.OrgDigitalCerts.AnyAsync(x => x.OrgId == org))
        {
            db.OrgDigitalCerts.Add(new OrgDigitalCert
            {
                OrgId = org, CertCode = "CKS-VNPT-2026", SerialNumber = "540108123499002026A1",
                SubjectName = "CÔNG TY PHÂN PHỐI PHỤ TÙNG CHÍNH HÃNG VINACORE", TaxCode = "0108123499",
                IssuerCa = "VNPT-CA", ValidFrom = now.AddMonths(-6), ValidTo = now.AddYears(2), IsDefault = true, Status = "Active"
            });
        }

        if (!await db.EInvoiceSysConfigs.AnyAsync(x => x.OrgId == org))
        {
            db.EInvoiceSysConfigs.Add(new EInvoiceSysConfig
            {
                OrgId = org, SellerTaxCode = "0108123499", SellerName = "Công ty Phân phối Phụ tùng Chính hãng VinaCore",
                SellerAddress = "KCN Bắc Thăng Long, Đông Anh, Hà Nội", InvoiceFormNo = "1", InvoiceSerial = "C26TPT",
                ProviderName = "QInvoice / Hilo CQT", ApiEndpoint = EInvoiceDefaults.ApiEndpoint,
                AutoSignEnabled = true, UpdatedBy = "system"
            });
        }

        if (!await db.UserWarehouseScopes.AnyAsync(x => x.OrgId == org))
        {
            db.UserWarehouseScopes.AddRange(
                new UserWarehouseScope { OrgId = org, UserEmail = "tltkien1705@gmail.com", FullName = "Trần Lê Trung Kiên", WarehouseCode = "*", Role = "Admin", CanView = true, CanCreate = true, CanApprove = true, MaxOverrideAmount = 2_000_000_000m },
                new UserWarehouseScope { OrgId = org, UserEmail = "kientlt59@mmail.com", FullName = "Kiên TLT Admin", WarehouseCode = "*", Role = "Admin", CanView = true, CanCreate = true, CanApprove = true, MaxOverrideAmount = 2_000_000_000m },
                new UserWarehouseScope { OrgId = org, UserEmail = "vun75584@gmail.com", FullName = "Vũ Nguyễn Admin", WarehouseCode = "*", Role = "Admin", CanView = true, CanCreate = true, CanApprove = true, MaxOverrideAmount = 2_000_000_000m },
                new UserWarehouseScope { OrgId = org, UserEmail = "thukho.hn@vinacore.vn", FullName = "Nguyễn Văn Hùng (Thủ kho HN)", WarehouseCode = "KHO-PT01", Role = "WarehouseManager", CanView = true, CanCreate = true, CanApprove = true, MaxOverrideAmount = 100_000_000m },
                new UserWarehouseScope { OrgId = org, UserEmail = "ketoantruong@vinacore.vn", FullName = "Phạm Minh Châu (Kế toán trưởng)", WarehouseCode = "*", Role = "ChiefAccountant", CanView = true, CanCreate = true, CanApprove = true, MaxOverrideAmount = 500_000_000m });
        }

        if (!await db.InventoryPeriods.AnyAsync(x => x.OrgId == org))
        {
            var curYm = now.ToString("yyyy-MM");
            var curStart = new DateTime(now.Year, now.Month, 1);
            db.InventoryPeriods.Add(new InventoryPeriod
            {
                OrgId = org, PeriodYm = curYm, StartDate = curStart, EndDate = curStart.AddMonths(1).AddSeconds(-1), IsClosed = false
            });
        }

        if (!await db.PriceSyncJobRuns.AnyAsync(x => x.OrgId == org))
        {
            db.PriceSyncJobRuns.Add(new PriceSyncJobRun
            {
                OrgId = org, Tid = now.ToUniversalTime().AddMinutes(-1).ToString("yyyyMMdd.HHmmss"), TriggeredBy = "Scheduler-23h",
                OverallStatus = "Success", Block1InactiveStatus = "OK", Block1Count = 3,
                Block2ActiveStatus = "OK", Block2Count = 28, Block3SendDmsStatus = "OK", Block3Count = 28,
                Block4SendMailStatus = "OK", TotalAttempts = 4, EmailNotified = true,
                LogDetail = "Seeded initial 4-block DMSJob_SyncForInvPrdPrice execution (SaveForInactive -> SaveForActive -> SendPartInfo_DMS -> SendMailGuaService).",
                StartedAt = now.ToUniversalTime().AddMinutes(-1), FinishedAt = now.ToUniversalTime()
            });
        }

        await db.SaveChangesAsync();

        // ===== SEED MULTI-LINE TRANSACTIONAL SAMPLES FOR 10 PPPT & P2 ERP MODULES (IDEMPOTENT) =====
        if (!await db.PriceChangeRequests.AnyAsync(x => x.OrgId == org))
        {
            var rpc1 = new PriceChangeRequest
            {
                OrgId = org, RequestNo = "RPC-2603-001", PriceListCode = "PL-DEALER-TIER1", ChannelCode = "DEALER_B2B",
                EffectiveDate = now.AddDays(1), Reason = "Điều chỉnh bảng giá dầu nhớt & lọc bảo dưỡng Q2/2026",
                Status = "Submitted", CreatedBy = "thukho.hn@vinacore.vn", CreatedAt = now.AddDays(-2)
            };
            db.PriceChangeRequests.Add(rpc1);
            await db.SaveChangesAsync();
            db.PriceChangeRequestLines.AddRange(
                new PriceChangeRequestLine { OrgId = org, RequestId = rpc1.Id, PartSku = "PT-OIL-5W30", PartName = "Dầu động cơ tổng hợp 5W30 4L", OldPrice = 450_000m, NewPriceBeforeVat = 475_000m, VatRate = 10, NewPriceAfterVat = 522_500m, ChangePct = 5.56m },
                new PriceChangeRequestLine { OrgId = org, RequestId = rpc1.Id, PartSku = "PT-FILTER-OIL", PartName = "Lọc dầu động cơ chính hãng", OldPrice = 125_000m, NewPriceBeforeVat = 135_000m, VatRate = 8, NewPriceAfterVat = 145_800m, ChangePct = 8.00m }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.PriceQuoteRequests.AnyAsync(x => x.OrgId == org))
        {
            var rpp1 = new PriceQuoteRequest
            {
                OrgId = org, RequestNo = "RPP-2603-001", DealerCode = "VN001", ChannelCode = "DEALER_B2B",
                Purpose = "Báo giá đặc biệt lô bảo dưỡng định kỳ 40.000km cho đại lý 3S Hà Nội",
                Status = "Level1Approved", CreatedBy = "thukho.hn@vinacore.vn",
                Level1ApprovedBy = "sales.mgr@vinacore.vn", Level1ApprovedAt = now.AddHours(-6),
                CreatedAt = now.AddDays(-1)
            };
            db.PriceQuoteRequests.Add(rpp1);
            await db.SaveChangesAsync();
            db.PriceQuoteRequestLines.AddRange(
                new PriceQuoteRequestLine { OrgId = org, RequestId = rpp1.Id, PartSku = "PT-BRAKE-PAD", PartName = "Bộ má phanh đĩa trước (Accent/Creta)", Qty = 20, CostPrice = 640_000m, ProposedPrice = 810_000m, ApprovedPrice = 820_000m, MarginPct = 21.95m },
                new PriceQuoteRequestLine { OrgId = org, RequestId = rpp1.Id, PartSku = "PT-OIL-5W30", PartName = "Dầu động cơ tổng hợp 5W30 4L", Qty = 40, CostPrice = 340_000m, ProposedPrice = 420_000m, ApprovedPrice = 425_000m, MarginPct = 20.00m },
                new PriceQuoteRequestLine { OrgId = org, RequestId = rpp1.Id, PartSku = "PT-CABIN-FILT", PartName = "Lọc gió điều hòa than hoạt tính", Qty = 30, CostPrice = 210_000m, ProposedPrice = 290_000m, ApprovedPrice = 295_000m, MarginPct = 28.81m }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.StockOutOrders.AnyAsync(x => x.OrgId == org))
        {
            var soo1 = new StockOutOrder
            {
                OrgId = org, OrderNo = "SOO-2603-001", OrderTypeCode = "XK-BAN", WarehouseCode = "KHO-PT01",
                RefDocNo = "PO26030101", ReceiverName = "Đại lý 3S Hà Nội Auto Center (VN001)",
                Status = "Approved", TotalCost = 4_250_000m, Note = "Xuất bán sỉ theo đơn đại lý VN001",
                CreatedBy = "thukho.hn@vinacore.vn", ApprovedBy = "ketoantruong@vinacore.vn",
                CreatedAt = now.AddDays(-1), ApprovedAt = now.AddHours(-4)
            };
            db.StockOutOrders.Add(soo1);
            await db.SaveChangesAsync();
            db.StockOutOrderLines.AddRange(
                new StockOutOrderLine { OrgId = org, StockOutOrderId = soo1.Id, PartSku = "PT-OIL-5W30", PartName = "Dầu động cơ tổng hợp 5W30 4L", BinCode = "A1-01", RequestedQty = 10, IssuedQty = 0, UnitCost = 340_000m, LineTotal = 3_400_000m },
                new StockOutOrderLine { OrgId = org, StockOutOrderId = soo1.Id, PartSku = "PT-FILTER-OIL", PartName = "Lọc dầu động cơ chính hãng", BinCode = "A1-05", RequestedQty = 10, IssuedQty = 0, UnitCost = 85_000m, LineTotal = 850_000m }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.ShippingNotes.AnyAsync(x => x.OrgId == org))
        {
            var shp1 = new ShippingNote
            {
                OrgId = org, NoteNo = "SHP-2603-001", RefType = "B2B_ORDER", RefDocNo = "PO26030101",
                WarehouseCode = "KHO-PT01", ShipMethodCode = "GHN", CarrierName = "Giao Hàng Nhanh B2B",
                TrackingNo = "TRK-SHP-2603-001", DriverName = "Nguyễn Văn Tùng", VehiclePlate = "29C-884.12",
                DestinationAddress = "Số 128 Phạm Văn Đồng, Bắc Từ Liêm, Hà Nội",
                FreightFee = 120_000m, CodAmount = 0m, PackageCount = 3, TotalWeightKg = 24.5m,
                Status = "InTransit", DispatchedAt = now.AddHours(-5), CreatedBy = "thukho.hn@vinacore.vn", CreatedAt = now.AddDays(-1)
            };
            db.ShippingNotes.Add(shp1);
            await db.SaveChangesAsync();
            db.ShippingNoteLines.AddRange(
                new ShippingNoteLine { OrgId = org, ShippingNoteId = shp1.Id, PartSku = "PT-OIL-5W30", PartName = "Dầu động cơ tổng hợp 5W30 4L", Qty = 10, WeightKg = 19.5m },
                new ShippingNoteLine { OrgId = org, ShippingNoteId = shp1.Id, PartSku = "PT-FILTER-OIL", PartName = "Lọc dầu động cơ chính hãng", Qty = 10, WeightKg = 5.0m }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.PurchaseInvoiceDocuments.AnyAsync(x => x.OrgId == org))
        {
            var pinv1 = new PurchaseInvoiceDocument
            {
                OrgId = org, DocNo = "PINV-2603-001", SupplierInvoiceNo = "0008812", SupplierInvoiceSerial = "1C26TSH",
                InvoiceDate = now.AddDays(-1), DueDate = now.AddDays(44),
                SupplierCode = "NCC-SHELL", SupplierName = "Shell Lubricants Distribution VN",
                PoNo = "PO-NCC-260303", GrnNo = "GRN-260301",
                Subtotal = 36_800_000m, VatAmount = 3_680_000m, GrandTotal = 40_480_000m, VarianceAmount = 0m,
                MatchStatus = "Matched", Status = "Verified", CreatedBy = "thukho.hn@vinacore.vn", CreatedAt = now.AddDays(-1)
            };
            db.PurchaseInvoiceDocuments.Add(pinv1);
            await db.SaveChangesAsync();
            db.PurchaseInvoiceDocumentLines.AddRange(
                new PurchaseInvoiceDocumentLine { OrgId = org, PurchaseInvoiceId = pinv1.Id, PartSku = "PT-OIL-5W30", PartName = "Dầu động cơ tổng hợp 5W30 4L", PoQty = 80, GrnAcceptedQty = 80, InvoiceQty = 80, PoUnitCost = 340_000m, InvoiceUnitCost = 340_000m, VatRate = 10, LineSubtotal = 27_200_000m, LineVat = 2_720_000m, LineTotal = 29_920_000m, IsMatched = true },
                new PurchaseInvoiceDocumentLine { OrgId = org, PurchaseInvoiceId = pinv1.Id, PartSku = "PT-COOLANT-4L", PartName = "Nước làm mát động cơ LLC-2 4L", PoQty = 40, GrnAcceptedQty = 40, InvoiceQty = 40, PoUnitCost = 240_000m, InvoiceUnitCost = 240_000m, VatRate = 10, LineSubtotal = 9_600_000m, LineVat = 960_000m, LineTotal = 10_560_000m, IsMatched = true }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.PartsQuotations.AnyAsync(x => x.OrgId == org))
        {
            var qte1 = new PartsQuotation
            {
                OrgId = org, QuoteNo = "QTE-2603-001", DealerCode = "VN002", OrderType = "VOR",
                PriceListCode = "PL-DEALER-TIER1", Subtotal = 9_800_000m, DiscountTotal = 1_176_000m, GrandTotal = 8_624_000m,
                ValidUntil = now.AddDays(14), Status = "Sent", CreatedBy = "sales.mgr@vinacore.vn", CreatedAt = now.AddDays(-1)
            };
            db.PartsQuotations.Add(qte1);
            await db.SaveChangesAsync();
            db.PartsQuotationLines.AddRange(
                new PartsQuotationLine { OrgId = org, QuotationId = qte1.Id, Sku = "PT-OIL-5W30", OriginalSku = "PT-OIL-5W30", PartName = "Dầu động cơ tổng hợp 5W30 4L", Qty = 12, ListPrice = 450_000m, DiscountPct = 12m, NetPrice = 396_000m, LineTotal = 4_752_000m },
                new PartsQuotationLine { OrgId = org, QuotationId = qte1.Id, Sku = "PT-BRAKE-PAD", OriginalSku = "PT-BRAKE-PAD", PartName = "Bộ má phanh đĩa trước (Accent/Creta)", Qty = 5, ListPrice = 890_000m, DiscountPct = 12m, NetPrice = 783_200m, LineTotal = 3_916_000m }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.SalesInvoices.AnyAsync(x => x.OrgId == org))
        {
            db.SalesInvoices.AddRange(
                new SalesInvoice
                {
                    OrgId = org, InvoiceNo = "SINV-2603-001", OrderNo = "PO26030101", DealerCode = "VN001",
                    Subtotal = 5_750_000m, VatAmount = 550_000m, TotalAmount = 6_300_000m, PaidAmount = 3_000_000m,
                    CreditApplied = 0m, IssuedAt = now.AddDays(-4), DueDate = now.AddDays(26), Status = "Partial",
                    TaxAuthorityCode = "M1-26-C26TPT-88A91B4C2011", CertSerial = "540108123499002026A1"
                },
                new SalesInvoice
                {
                    OrgId = org, InvoiceNo = "SINV-2603-002", OrderNo = "PO26030104", DealerCode = "VN001",
                    Subtotal = 7_680_000m, VatAmount = 614_400m, TotalAmount = 8_294_400m, PaidAmount = 0m,
                    CreditApplied = 640_000m, IssuedAt = now.AddDays(-6), DueDate = now.AddDays(24), Status = "Unpaid",
                    TaxAuthorityCode = "M1-26-C26TPT-92F41C1188A2", CertSerial = "540108123499002026A1"
                }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.ImportShipments.AnyAsync(x => x.TenantId == org))
        {
            var supMobis = await db.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.OrgId == org && s.Code == "NCC-MOBIS");
            var po1 = await db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == org && p.PoNo == "PO-NCC-260301");
            var pBrake = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == org && p.Sku == "PT-BRAKE-PAD");
            var pAir = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == org && p.Sku == "PT-AIR-FILT");
            if (supMobis is not null && pBrake is not null && pAir is not null)
            {
                var sh = new ImportShipment
                {
                    TenantId = org, ShipmentCode = "ASN-2603-001", SupplierId = supMobis.Id, PurchaseOrderId = po1?.Id,
                    ContainerNo = "MSCU-4455981", BillOfLadingNo = "BL-KR-2603-018", VesselOrFlight = "MV HYUNDAI BUSAN",
                    EtaDate = now.ToUniversalTime().AddDays(4), Status = "InTransit",
                    TotalFobValue = 26_400_000m, FreightCost = 3_200_000m, InsuranceCost = 450_000m,
                    ImportDutyCost = 2_100_000m, PortHandlingCost = 850_000m, TotalLandedCost = 33_000_000m,
                    LandedCostAllocated = false, Notes = "Busan (Hàn Quốc) -> Cảng Hải Phòng", CreatedBy = "thukho.hn@vinacore.vn",
                    CreatedAt = now.ToUniversalTime().AddDays(-3)
                };
                db.ImportShipments.Add(sh);
                await db.SaveChangesAsync();
                db.ImportShipmentLines.AddRange(
                    new ImportShipmentLine { TenantId = org, ShipmentId = sh.Id, PartId = pBrake.Id, PartCode = pBrake.Sku, PartName = pBrake.Name, ExpectedQty = 30, ReceivedQty = 0, UnitFobPrice = 640_000m, AllocatedLandedUnitCost = 640_000m, BoxOrPalletNo = "PAL-01" },
                    new ImportShipmentLine { TenantId = org, ShipmentId = sh.Id, PartId = pAir.Id, PartCode = pAir.Sku, PartName = pAir.Name, ExpectedQty = 40, ReceivedQty = 0, UnitFobPrice = 180_000m, AllocatedLandedUnitCost = 180_000m, BoxOrPalletNo = "PAL-02" }
                );
                await db.SaveChangesAsync();
            }
        }

        if (!await db.PartRecallCampaigns.AnyAsync(x => x.TenantId == org))
        {
            var pBrake = await db.Parts.AsNoTracking().FirstOrDefaultAsync(p => p.OrgId == org && p.Sku == "PT-BRAKE-PAD");
            if (pBrake is not null)
            {
                db.PartRecallCampaigns.Add(new PartRecallCampaign
                {
                    TenantId = org, RecallCode = "RCL-2603-001",
                    Title = "Chiến dịch kiểm tra & thu hồi má phanh đĩa trước lô LOT-MB26*",
                    PartId = pBrake.Id, PartCode = pBrake.Sku, AffectedLotPattern = "LOT-MB26*",
                    Severity = "Cao", IssuedDate = now.ToUniversalTime().AddDays(-2), Status = "Active",
                    AffectedQty = 12, QuarantinedQty = 0, Notes = "Thông báo kỹ thuật từ nhà máy Mobis yêu cầu cách ly lô kiểm định độ dày bố phanh."
                });
                await db.SaveChangesAsync();
            }
        }

        if (!await db.IssuedEInvoices.AnyAsync(x => x.TenantId == org))
        {
            var sinv1 = await db.SalesInvoices.AsNoTracking().FirstOrDefaultAsync(s => s.OrgId == org && s.InvoiceNo == "SINV-2603-001");
            var ord1 = await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.OrgId == org && o.OrderNo == "PO26030101");
            var cert = await db.OrgDigitalCerts.AsNoTracking().FirstOrDefaultAsync(c => c.OrgId == org && c.IsDefault);
            var cfg = await db.EInvoiceSysConfigs.AsNoTracking().FirstOrDefaultAsync(c => c.OrgId == org);
            var sampleXml = $"""
                <?xml version="1.0" encoding="utf-8"?>
                <HDon>
                  <DLHDon Id="HDon-EINV-2603-001">
                    <TTChung>
                      <PBan>2.1.0</PBan>
                      <THDon>HÓA ĐƠN GIÁ TRỊ GIA TĂNG</THDon>
                      <KHMSHDon>1</KHMSHDon>
                      <KHHDon>C26TPT</KHHDon>
                      <SHDon>EINV-2603-001</SHDon>
                      <NLap>{now:yyyy-MM-dd}</NLap>
                      <DVTTe>VND</DVTTe>
                      <TGia>1</TGia>
                    </TTChung>
                    <NDHDon>
                      <NBan>
                        <Ten>Công ty Phân phối Phụ tùng Chính hãng VinaCore</Ten>
                        <MST>0108123499</MST>
                        <DChi>KCN Bắc Thăng Long, Đông Anh, Hà Nội</DChi>
                      </NBan>
                      <NMua>
                        <MKHang>VN001</MKHang>
                        <Ten>Đại lý 3S Hà Nội Auto Center</Ten>
                        <MST>0101234501</MST>
                        <DChi>Phạm Văn Đồng, Hà Nội</DChi>
                      </NMua>
                      <DSHHDVu>
                        <HHDVu>
                          <TChat>1</TChat>
                          <STT>1</STT>
                          <MHHDVu>PT-OIL-5W30</MHHDVu>
                          <THHDVu>Dầu động cơ tổng hợp 5W30 4L</THHDVu>
                          <DVTinh>Chai</DVTinh>
                          <SLuong>10</SLuong>
                          <DGia>450000</DGia>
                          <ThTien>4500000</ThTien>
                          <TSuat>10%</TSuat>
                        </HHDVu>
                        <HHDVu>
                          <TChat>1</TChat>
                          <STT>2</STT>
                          <MHHDVu>PT-FILTER-OIL</MHHDVu>
                          <THHDVu>Lọc dầu động cơ chính hãng</THHDVu>
                          <DVTinh>Cái</DVTinh>
                          <SLuong>10</SLuong>
                          <DGia>125000</DGia>
                          <ThTien>1250000</ThTien>
                          <TSuat>8%</TSuat>
                        </HHDVu>
                      </DSHHDVu>
                      <TToan>
                        <TgTCThue>5750000</TgTCThue>
                        <TgTThue>550000</TgTThue>
                        <TgTTTBSo>6300000</TgTTTBSo>
                        <TgTTTBChu>Sáu triệu ba trăm nghìn đồng chẵn</TgTTTBChu>
                      </TToan>
                    </NDHDon>
                  </DLHDon>
                  <DSCKS>
                    <NBan>
                      <Signature Id="Sig-XAdES-BES">
                        <SignedInfo>
                          <DigestMethod>http://www.w3.org/2001/04/xmlenc#sha256</DigestMethod>
                          <DigestValue>U2FtcGxlWElkRVNCSVNEaWdlc3RWYWx1ZTIwMjZNaW5pUGFydHM=</DigestValue>
                          <SigningCertificate>
                            <SerialNumber>540108123499002026A1</SerialNumber>
                            <IssuerCA>VNPT-CA</IssuerCA>
                          </SigningCertificate>
                        </SignedInfo>
                      </Signature>
                    </NBan>
                  </DSCKS>
                </HDon>
                """;
            db.IssuedEInvoices.Add(new IssuedEInvoice
            {
                TenantId = org, InvoiceNo = "EINV-2603-001", InvoiceSeries = "C26TPT", FormNo = "1",
                SalesInvoiceId = sinv1?.Id, B2BOrderId = ord1?.Id,
                BuyerName = "Đại lý 3S Hà Nội Auto Center", BuyerTaxCode = "0101234501", BuyerAddress = "Phạm Văn Đồng, Hà Nội",
                OrgCertId = cert?.Id, EInvoiceConfigId = cfg?.Id,
                Subtotal = 5_750_000m, VatAmount = 550_000m, TotalAmount = 6_300_000m,
                TaxAuthorityCode = "M1-26-C26TPT-88A91B4C2011", Status = "Accepted",
                XmlPayload = sampleXml, SignedHashSha256 = "88A91B4C2011F3E2D4C5A6B709182736455463728190AABBCCDDEEFF00112233",
                IssuedBy = "ketoantruong@vinacore.vn", IssuedAt = now.ToUniversalTime().AddDays(-4)
            });
            await db.SaveChangesAsync();
        }

        if (!await db.EntityAuditLogs.AnyAsync(x => x.OrgId == org))
        {
            var jsonOpts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            EntityAuditLog BuildSeedAudit(
                string entityType, string entityId, string entityLabel,
                string action, string actionLabel, string actor, string role,
                object beforeObj, object afterObj, string note, int hoursAgo)
            {
                var b = AuditTrailService.ToSnapshotDictionary(beforeObj);
                var a = AuditTrailService.ToSnapshotDictionary(afterObj);
                var diffs = AuditTrailService.ComputeFieldDiffs(b, a);
                return new EntityAuditLog
                {
                    OrgId = org,
                    EntityType = entityType,
                    EntityId = entityId,
                    EntityLabel = entityLabel,
                    Action = action,
                    ActionLabel = actionLabel,
                    Actor = actor,
                    ActorRole = role,
                    BeforeJson = JsonSerializer.Serialize(b, jsonOpts),
                    AfterJson = JsonSerializer.Serialize(a, jsonOpts),
                    FieldChangesJson = JsonSerializer.Serialize(diffs, jsonOpts),
                    ChangedFieldCount = diffs.Count,
                    Note = note,
                    CreatedAtUtc = DateTime.UtcNow.AddHours(-hoursAgo)
                };
            }

            db.EntityAuditLogs.AddRange(
                BuildSeedAudit(
                    "Part", "PT-BRAKE-PAD", "Bộ má phanh đĩa trước (Accent/Creta)",
                    "Update", "Cập nhật giá bán & định mức phụ tùng", "Nguyễn Văn Hùng", "WarehouseManager",
                    new { sku = "PT-BRAKE-PAD", price = 850000m, minStock = 12, reorderPoint = 16, maxStock = 50, locationBin = "B2-01", preferredSupplierCode = "NCC-BOSCH" },
                    new { sku = "PT-BRAKE-PAD", price = 890000m, minStock = 15, reorderPoint = 20, maxStock = 60, locationBin = "B2-03", preferredSupplierCode = "NCC-MOBIS" },
                    "Điều chỉnh bảng giá quý mới và chuyển sang NCC OEM chính hãng.", 72),
                BuildSeedAudit(
                    "ReorderRule", "PT-AIR-FILT", "Lọc gió động cơ Tucson/SantaFe",
                    "UpdateReorderRule", "Điều chỉnh định mức tái đặt ROP", "Trần Thu Hà", "PurchasingManager",
                    new { sku = "PT-AIR-FILT", minStock = 15, reorderPoint = 20, maxStock = 60, safetyStock = 5, leadTimeDays = 5, abcClass = "B" },
                    new { sku = "PT-AIR-FILT", minStock = 20, reorderPoint = 25, maxStock = 80, safetyStock = 6, leadTimeDays = 4, abcClass = "A" },
                    "Tăng tồn an toàn do nhu cầu bảo dưỡng 40.000km tăng cao.", 48),
                BuildSeedAudit(
                    "CycleCount", "CC-2603-001", "Kiểm kê định kỳ nhóm A tháng 03",
                    "PostVariance", "Chốt chênh lệch kiểm kê & hạch toán sổ kho", "Kế toán trưởng", "ChiefAccountant",
                    new { status = "Submitted", warehouseCode = "KHO-PT01", blindCount = true, totalSystemQty = 720, totalCountedQty = 716, totalVarianceQty = -4, totalVarianceValue = -1920000m, approvedBy = (string?)null },
                    new { status = "Approved", warehouseCode = "KHO-PT01", blindCount = true, totalSystemQty = 720, totalCountedQty = 716, totalVarianceQty = -4, totalVarianceValue = -1920000m, approvedBy = "Kế toán trưởng" },
                    "Duyệt biên bản kiểm kê nhóm A và hạch toán TK 1381/156.", 24),
                BuildSeedAudit(
                    "Part", "PT-OIL-5W30", "Dầu động cơ tổng hợp 5W30 4L",
                    "AdjustStock", "Điều chỉnh xuất kho xưởng dịch vụ", "Lê Đức Anh", "Staff",
                    new { sku = "PT-OIL-5W30", stockQty = 220, reservedQty = 0, warehouseCode = "KHO-PT01", locationBin = "A1-01" },
                    new { sku = "PT-OIL-5W30", stockQty = 200, reservedQty = 0, warehouseCode = "KHO-PT01", locationBin = "A1-01" },
                    "Xuất xưởng bảo dưỡng nhanh XK-2603-011.", 12),
                BuildSeedAudit(
                    "ReorderRule", "PT-WIPER-24", "Chổi gạt mưa trước silicon 24\"",
                    "UpdateReorderRule", "Cập nhật thông số tái đặt hàng mùa mưa", "Phạm Quốc Bảo", "PurchasingManager",
                    new { sku = "PT-WIPER-24", minStock = 10, reorderPoint = 12, maxStock = 40, safetyStock = 4, leadTimeDays = 6 },
                    new { sku = "PT-WIPER-24", minStock = 12, reorderPoint = 16, maxStock = 50, safetyStock = 6, leadTimeDays = 5 },
                    "Chuẩn bị tồn kho cho chiến dịch chăm sóc xe mùa mưa.", 6)
            );
            await db.SaveChangesAsync();
        }
    }
}
