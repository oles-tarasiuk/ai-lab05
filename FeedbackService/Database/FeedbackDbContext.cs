using FeedbackService.Entities;
using Microsoft.EntityFrameworkCore;

namespace FeedbackService.Database;

public class FeedbackDbContext(DbContextOptions<FeedbackDbContext> options) : DbContext(options)
{
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<WorkerRating> WorkerRatings => Set<WorkerRating>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Feedback>(entity =>
        {
            entity.HasKey(f => f.Id);
            entity.Property(f => f.Comment).HasMaxLength(2000);
            entity.HasIndex(f => new { f.OrderId, f.CustomerId }).IsUnique();
        });

        modelBuilder.Entity<WorkerRating>(entity =>
        {
            entity.HasKey(w => w.Id);
            entity.HasOne<Feedback>()
                .WithMany()
                .HasForeignKey(w => w.FeedbackId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
