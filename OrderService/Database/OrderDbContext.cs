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

        // Configure User entity to allow manual ID assignment (for syncing with IdentityService)
        modelBuilder.Entity<User>()
            .Property(u => u.Id)
            .ValueGeneratedNever();
    }
}
