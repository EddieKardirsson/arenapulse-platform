using ArenaPulse.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArenaPulse.Api.Data;

public class ArenaPulseDbContext(DbContextOptions<ArenaPulseDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<PlayerProfile> PlayerProfiles => Set<PlayerProfile>();
    public DbSet<Unlockable> Unlockables => Set<Unlockable>();
    public DbSet<PlayerUnlockable> PlayerUnlockables => Set<PlayerUnlockable>();
    public DbSet<DailySeed> DailySeeds => Set<DailySeed>();
    public DbSet<GameRun> GameRuns => Set<GameRun>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Explicit PostgreSQL types; other providers (e.g. SQLite in tests) use their defaults.
        var pg = Database.IsNpgsql();
        const string uuid = "uuid";
        const string tstz = "timestamptz";

        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(255).IsRequired();
            e.Property(x => x.Username).HasColumnName("username").HasMaxLength(50).IsRequired();
            e.Property(x => x.PasswordHash).HasColumnName("password_hash").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => x.Username).IsUnique();
            e.HasOne(x => x.PlayerProfile).WithOne(p => p.User)
                .HasForeignKey<PlayerProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.GameRuns).WithOne(r => r.User)
                .HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            if (pg)
            {
                e.Property(x => x.Id).HasColumnType(uuid);
                e.Property(x => x.Email).HasColumnType("varchar(255)");
                e.Property(x => x.Username).HasColumnType("varchar(50)");
                e.Property(x => x.PasswordHash).HasColumnType("text");
                e.Property(x => x.CreatedAt).HasColumnType(tstz);
            }
        });

        modelBuilder.Entity<PlayerProfile>(e =>
        {
            e.ToTable("player_profiles");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.CoinBalance).HasColumnName("coin_balance").HasDefaultValue(0);
            e.Property(x => x.TotalRuns).HasColumnName("total_runs").HasDefaultValue(0);
            e.Property(x => x.TotalKills).HasColumnName("total_kills").HasDefaultValue(0);
            e.Property(x => x.BestSurvivalSeconds).HasColumnName("best_survival_seconds").HasDefaultValue(0);
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasMany(x => x.PlayerUnlockables).WithOne(u => u.PlayerProfile)
                .HasForeignKey(u => u.PlayerProfileId).OnDelete(DeleteBehavior.Cascade);
            if (pg)
            {
                e.Property(x => x.Id).HasColumnType(uuid);
                e.Property(x => x.UserId).HasColumnType(uuid);
                e.Property(x => x.UpdatedAt).HasColumnType(tstz);
            }
        });

        modelBuilder.Entity<Unlockable>(e =>
        {
            e.ToTable("unlockables");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            e.Property(x => x.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
            e.Property(x => x.Category).HasColumnName("category").HasMaxLength(20).IsRequired();
            e.Property(x => x.Description).HasColumnName("description").IsRequired();
            e.Property(x => x.CoinCost).HasColumnName("coin_cost").HasDefaultValue(0);
            e.Property(x => x.IsDefaultUnlocked).HasColumnName("is_default_unlocked").HasDefaultValue(false);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasMany(x => x.PlayerUnlockables).WithOne(u => u.Unlockable)
                .HasForeignKey(u => u.UnlockableId).OnDelete(DeleteBehavior.Restrict);
            if (pg)
            {
                e.Property(x => x.Id).HasColumnType(uuid);
                e.Property(x => x.Code).HasColumnType("varchar(64)");
                e.Property(x => x.Name).HasColumnType("varchar(100)");
                e.Property(x => x.Category).HasColumnType("varchar(20)");
                e.Property(x => x.Description).HasColumnType("text");
            }
        });

        modelBuilder.Entity<PlayerUnlockable>(e =>
        {
            e.ToTable("player_unlockables");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            e.Property(x => x.PlayerProfileId).HasColumnName("player_profile_id");
            e.Property(x => x.UnlockableId).HasColumnName("unlockable_id");
            e.Property(x => x.IsEquipped).HasColumnName("is_equipped").HasDefaultValue(false);
            e.Property(x => x.UnlockedAt).HasColumnName("unlocked_at");
            e.HasIndex(x => new { x.PlayerProfileId, x.UnlockableId }).IsUnique();
            if (pg)
            {
                e.Property(x => x.Id).HasColumnType(uuid);
                e.Property(x => x.PlayerProfileId).HasColumnType(uuid);
                e.Property(x => x.UnlockableId).HasColumnType(uuid);
                e.Property(x => x.UnlockedAt).HasColumnType(tstz);
            }
        });

        modelBuilder.Entity<DailySeed>(e =>
        {
            e.ToTable("daily_seeds");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            e.Property(x => x.ChallengeDate).HasColumnName("challenge_date");
            e.Property(x => x.SeedValue).HasColumnName("seed_value");
            e.Property(x => x.ModifierName).HasColumnName("modifier_name").HasMaxLength(100);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.ChallengeDate).IsUnique();
            e.HasMany(x => x.GameRuns).WithOne(r => r.DailySeed)
                .HasForeignKey(r => r.DailySeedId).OnDelete(DeleteBehavior.SetNull);
            if (pg)
            {
                e.Property(x => x.Id).HasColumnType(uuid);
                e.Property(x => x.ChallengeDate).HasColumnType("date");
                e.Property(x => x.ModifierName).HasColumnType("varchar(100)");
                e.Property(x => x.CreatedAt).HasColumnType(tstz);
            }
        });

        modelBuilder.Entity<GameRun>(e =>
        {
            e.ToTable("game_runs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.DailySeedId).HasColumnName("daily_seed_id");
            e.Property(x => x.Mode).HasColumnName("mode").HasMaxLength(20).IsRequired();
            e.Property(x => x.SeedUsed).HasColumnName("seed_used");
            e.Property(x => x.StartedAt).HasColumnName("started_at");
            e.Property(x => x.CompletedAt).HasColumnName("completed_at");
            e.Property(x => x.SurvivalSeconds).HasColumnName("survival_seconds").HasDefaultValue(0);
            e.Property(x => x.Score).HasColumnName("score").HasDefaultValue(0);
            e.Property(x => x.Kills).HasColumnName("kills").HasDefaultValue(0);
            e.Property(x => x.CoinsEarned).HasColumnName("coins_earned").HasDefaultValue(0);
            e.Property(x => x.Victory).HasColumnName("victory").HasDefaultValue(false);
            e.Property(x => x.IsValidated).HasColumnName("is_validated").HasDefaultValue(false);
            e.HasIndex(x => new { x.IsValidated, x.Score, x.SurvivalSeconds })
                .IsDescending(false, true, true);
            e.HasIndex(x => new { x.DailySeedId, x.IsValidated, x.Score })
                .IsDescending(false, false, true);
            if (pg)
            {
                e.Property(x => x.Id).HasColumnType(uuid);
                e.Property(x => x.UserId).HasColumnType(uuid);
                e.Property(x => x.DailySeedId).HasColumnType(uuid);
                e.Property(x => x.Mode).HasColumnType("varchar(20)");
                e.Property(x => x.StartedAt).HasColumnType(tstz);
                e.Property(x => x.CompletedAt).HasColumnType(tstz);
            }
        });
    }
}
