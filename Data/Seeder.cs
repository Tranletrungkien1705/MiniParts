using Microsoft.EntityFrameworkCore;
using MiniParts.Models;

namespace MiniParts.Data;

public static class Seeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        if (!await db.Orgs.AnyAsync(o => o.Id == TenantContext.DefaultOrgId))
            db.Orgs.Add(new Org { Id = TenantContext.DefaultOrgId, Name = "Demo Parts Distributor", ApiKey = "demo-parts" });
        if (!await db.Parts.AnyAsync())
        {
            var org = TenantContext.DefaultOrgId;
            db.Parts.AddRange(
                new Part { OrgId = org, Sku = "PT-OIL-5W30", Name = "Dầu động cơ 5W30 4L", Unit = "Chai", Price = 450000, StockQty = 200 },
                new Part { OrgId = org, Sku = "PT-FILTER-OIL", Name = "Lọc dầu", Unit = "Cái", Price = 120000, StockQty = 500 },
                new Part { OrgId = org, Sku = "PT-BRAKE-PAD", Name = "Má phanh trước", Unit = "Bộ", Price = 850000, StockQty = 80 }
            );
        }
        await db.SaveChangesAsync();
    }
}
