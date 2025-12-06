using Microsoft.EntityFrameworkCore;
using FeedbackService.Entities;

namespace FeedbackService.Database;

public class FeedbackDbContext(DbContextOptions<FeedbackDbContext> options) : DbContext(options)
{
    public DbSet<Feedback> Feedbacks { get; set; }
    
    public DbSet<WorkerRating> WorkerRatings { get; set; }
    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Feedback>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Rating).IsRequired();
            entity.Property(e => e.OrderId).IsRequired();
            entity.Property(e => e.CustomerId).IsRequired();
            entity.HasIndex(e => new { e.OrderId, e.CustomerId }).IsUnique();
            
            entity.HasMany(e => e.WorkerRatings)
                .WithOne(wr => wr.Feedback)
                .HasForeignKey(wr => wr.FeedbackId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        
        modelBuilder.Entity<WorkerRating>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Rating).IsRequired();
            entity.Property(e => e.WorkerId).IsRequired();
            entity.HasIndex(e => new { e.FeedbackId, e.WorkerId }).IsUnique();
        });
    }
}

