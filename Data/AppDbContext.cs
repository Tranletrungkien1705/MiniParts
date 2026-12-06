using Microsoft.EntityFrameworkCore;
using MiniParts.Models;

namespace MiniParts.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> opt) : DbContext(opt)
{
    public DbSet<Org> Orgs => Set<Org>();
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<PartsOrder> Orders => Set<PartsOrder>();
    public DbSet<PartsOrderLine> OrderLines => Set<PartsOrderLine>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Org>().HasIndex(x => x.ApiKey).IsUnique();
        b.Entity<Part>().HasIndex(x => new { x.OrgId, x.Sku }).IsUnique();
        b.Entity<StockMovement>().HasIndex(x => new { x.OrgId, x.Sku });
        b.Entity<PartsOrder>().HasIndex(x => new { x.OrgId, x.OrderNo }).IsUnique();
        b.Entity<PartsOrder>().Property(x => x.Status).HasConversion<int>();
    }
}
