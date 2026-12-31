using Microsoft.EntityFrameworkCore;

namespace Gymbert.Data;

// Keep private account and message contents opaque.
public sealed class AccountRow
{
    public required string Id { get; init; }
    public required string Generation { get; init; }
    public string? Telegram { get; set; }
    public string? Link { get; set; }
    public required string Data { get; set; }
    public List<ChatMessageRow> Messages { get; } = [];
}

public sealed class ChatMessageRow
{
    public Guid Id { get; init; }
    public required string Owner { get; init; }
    public long Sequence { get; init; }
    public required string Data { get; init; }
}

public sealed class WorkoutJob
{
    public required string Owner { get; init; }
    public required string Workout { get; init; }
    public long? Due { get; set; }
    public int Attempts { get; set; }
    public Guid Revision { get; set; } = Guid.NewGuid();
}

public sealed class MonthlyBudget
{
    public required string Month { get; init; }
    public int Calls { get; set; }
}

public sealed class GymbertDbContext(DbContextOptions<GymbertDbContext> options) : DbContext(options)
{
    public DbSet<AccountRow> Users => Set<AccountRow>();
    public DbSet<ChatMessageRow> ChatMessages => Set<ChatMessageRow>();
    public DbSet<WorkoutJob> Jobs => Set<WorkoutJob>();
    public DbSet<MonthlyBudget> Budget => Set<MonthlyBudget>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var users = model.Entity<AccountRow>();
        users.ToTable("Users");
        users.HasKey(u => u.Id);
        users.Property(u => u.Id).HasMaxLength(64).IsUnicode(false);
        users.Property(u => u.Generation).HasMaxLength(32).IsUnicode(false).IsConcurrencyToken();
        users.Property(u => u.Telegram).HasMaxLength(64).IsUnicode(false);
        users.Property(u => u.Link).HasMaxLength(64).IsUnicode(false);
        users.HasIndex(u => u.Telegram).IsUnique().HasFilter("[Telegram] IS NOT NULL");
        users.HasIndex(u => u.Link).IsUnique().HasFilter("[Link] IS NOT NULL");
        users.Property(u => u.Data).IsUnicode(false);

        var messages = model.Entity<ChatMessageRow>();
        messages.ToTable("ChatMessages");
        messages.HasKey(m => m.Id);
        messages.Property(m => m.Id).ValueGeneratedNever();
        messages.Property(m => m.Data).IsUnicode(false);
        messages.HasOne<AccountRow>().WithMany(u => u.Messages).HasForeignKey(m => m.Owner).OnDelete(DeleteBehavior.Cascade);
        messages.HasIndex(m => new { m.Owner, m.Sequence }).IsUnique();

        var jobs = model.Entity<WorkoutJob>();
        jobs.ToTable("Jobs", table => table.HasCheckConstraint("CK_Jobs_Attempts", "[Attempts] >= 0"));
        jobs.HasKey(j => new { j.Owner, j.Workout });
        jobs.Property(j => j.Workout).HasMaxLength(64).IsUnicode(false);
        jobs.HasOne<AccountRow>().WithMany().HasForeignKey(j => j.Owner).OnDelete(DeleteBehavior.Cascade);
        jobs.HasIndex(j => j.Due).HasFilter("[Due] IS NOT NULL");
        jobs.Property(j => j.Revision).IsConcurrencyToken();

        var budget = model.Entity<MonthlyBudget>();
        budget.ToTable("Budget", table => table.HasCheckConstraint("CK_Budget_Calls", "[Calls] >= 0"));
        budget.HasKey(b => b.Month);
        budget.Property(b => b.Month).HasMaxLength(7).IsUnicode(false);
    }
}
