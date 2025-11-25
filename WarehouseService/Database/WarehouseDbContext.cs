using Microsoft.EntityFrameworkCore;
using WarehouseService.Entities;

namespace WarehouseService.Database;

public class WarehouseDbContext(DbContextOptions<WarehouseDbContext> options) : DbContext(options)
{
    public DbSet<Detail> Details { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Detail>().HasData(
            new Detail { Id = 1, Name = "Motor Oil 5W-40", Price = 500, Quantity = 100 },
            new Detail { Id = 2, Name = "Oil Filter Bosch", Price = 250, Quantity = 50 },
            new Detail { Id = 3, Name = "Brake Pads Front", Price = 1200, Quantity = 20 },
            new Detail { Id = 4, Name = "Air Filter", Price = 300, Quantity = 0 }
        );
    }
}