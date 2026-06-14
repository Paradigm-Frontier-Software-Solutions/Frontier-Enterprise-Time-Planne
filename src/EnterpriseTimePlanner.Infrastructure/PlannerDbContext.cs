using EnterpriseTimePlanner.Core;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseTimePlanner.Infrastructure;

public sealed class PlannerDbContext(DbContextOptions<PlannerDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<ActivityRequest> ActivityRequests => Set<ActivityRequest>();
    public DbSet<TimeBlock> TimeBlocks => Set<TimeBlock>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
            entity.Property(x => x.ColorHex).HasMaxLength(7).IsRequired();
            entity.HasOne(x => x.Approver)
                .WithMany(x => x.CategoriesToApprove)
                .HasForeignKey(x => x.ApproverId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ActivityRequest>(entity =>
        {
            entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(4000);
            entity.Property(x => x.DecisionComment).HasMaxLength(2000);
            entity.Ignore(x => x.IsLocked);
            entity.Ignore(x => x.TotalHours);
            entity.HasOne(x => x.Requester)
                .WithMany(x => x.Requests)
                .HasForeignKey(x => x.RequesterId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.DecidedBy)
                .WithMany()
                .HasForeignKey(x => x.DecidedById)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Category)
                .WithMany(x => x.Requests)
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TimeBlock>()
            .HasOne(x => x.ActivityRequest)
            .WithMany(x => x.TimeBlocks)
            .HasForeignKey(x => x.ActivityRequestId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<AuditEntry>(entity =>
        {
            entity.Property(x => x.Details).HasMaxLength(2000);
            entity.HasOne(x => x.ActivityRequest)
                .WithMany(x => x.AuditEntries)
                .HasForeignKey(x => x.ActivityRequestId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Actor)
                .WithMany()
                .HasForeignKey(x => x.ActorId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
