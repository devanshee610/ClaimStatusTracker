using ClaimStatusTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ClaimStatusTracker.Api.Data;

// The DbContext is EF Core's gateway to the database.
// Each DbSet<T> becomes a table. OnModelCreating holds the rules EF Core cannot guess
// from the classes alone: unique indexes, relationships, and how enums are stored.
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<ClaimStatusHistory> StatusHistories => Set<ClaimStatusHistory>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Claim>(entity =>
        {
            // Two claims can never share a claim number.
            entity.HasIndex(c => c.ClaimNumber).IsUnique();

            // Save enums as readable text ("Approved") rather than numbers (3).
            entity.Property(c => c.Status).HasConversion<string>();
        });

        modelBuilder.Entity<ClaimStatusHistory>(entity =>
        {
            // Restrict: a claim with history cannot be deleted. The audit trail must survive.
            entity.HasOne(h => h.Claim)
                  .WithMany(c => c.StatusHistory)
                  .HasForeignKey(h => h.ClaimId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.Property(h => h.FromStatus).HasConversion<string>();
            entity.Property(h => h.ToStatus).HasConversion<string>();

            // Fast lookup of one claim's history in time order (used by the adjuster screen).
            entity.HasIndex(h => new { h.ClaimId, h.ChangedAt });
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            // The idempotency key must be unique. A second insert with the same key fails,
            // so the same message can never be queued twice.
            entity.HasIndex(n => n.IdempotencyKey).IsUnique();

            // Speeds up the worker's query: "Pending rows whose NextAttemptAt has passed".
            entity.HasIndex(n => new { n.Status, n.NextAttemptAt });

            entity.HasOne(n => n.Claim)
                  .WithMany(c => c.Notifications)
                  .HasForeignKey(n => n.ClaimId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(n => n.StatusHistory)
                  .WithMany(h => h.Notifications)
                  .HasForeignKey(n => n.StatusHistoryId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.Property(n => n.Channel).HasConversion<string>();
            entity.Property(n => n.Status).HasConversion<string>();
            entity.Property(n => n.FailureReason).HasConversion<string>();
        });

        // Seed data (Appendix B). EF Core writes these rows into the migration, so they
        // exist as soon as the database is created. See SeedData.cs.
        modelBuilder.Entity<Claim>().HasData(SeedData.Claims());
        modelBuilder.Entity<ClaimStatusHistory>().HasData(SeedData.StatusHistories());
        modelBuilder.Entity<Notification>().HasData(SeedData.Notifications());
    }
}
