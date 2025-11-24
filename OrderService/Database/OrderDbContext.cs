using Microsoft.EntityFrameworkCore;
using OrderService.Entities;

namespace OrderService.Database;

public class OrderDbContext(DbContextOptions<OrderDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders { get; set; }
    
    public DbSet<Operation> Operations { get; set; }
    
    public DbSet<User> Users { get; set; } 
    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Operation>()
            .HasOne(o => o.Employee)
            .WithMany()
            .HasForeignKey(o => o.EmployeeId);

        modelBuilder.Entity<User>().HasData(
            new User { Id = 1, Username = "Ivan Mechanic", Email = "ivan@sto.com", Telephone = "+348954395834"},
            new User { Id = 2, Username = "Petro Manager", Email = "petro@sto.com", Telephone = "+348954395834" }
        );
    }
}
