using ArenaPulse.Api.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ArenaPulse.Tests;

public class DatabaseSeederTests
{
    private static async Task<(SqliteConnection Conn, ArenaPulseDbContext Db)> CreateDbAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<ArenaPulseDbContext>().UseSqlite(conn).Options;
        var db = new ArenaPulseDbContext(options);
        await db.Database.EnsureCreatedAsync();
        return (conn, db);
    }

    [Fact]
    public async Task SeedAsync_PopulatesCatalogAndTodaysSeed()
    {
        var (conn, db) = await CreateDbAsync();
        await using var _c = conn;
        await using var _d = db;

        await DatabaseSeeder.SeedAsync(db, CancellationToken.None);

        Assert.Equal(5, await db.Unlockables.CountAsync());
        var blaster = await db.Unlockables.SingleAsync(u => u.Code == "weapon_pulse_blaster");
        Assert.True(blaster.IsDefaultUnlocked);
        Assert.Equal(0, blaster.CoinCost);
        Assert.Equal(300, (await db.Unlockables.SingleAsync(u => u.Code == "perk_overclock_coil")).CoinCost);
        Assert.Equal(1, await db.DailySeeds.CountAsync(d => d.ChallengeDate == DateOnly.FromDateTime(DateTime.UtcNow)));
    }

    [Fact]
    public async Task SeedAsync_IsIdempotent()
    {
        var (conn, db) = await CreateDbAsync();
        await using var _c = conn;
        await using var _d = db;

        await DatabaseSeeder.SeedAsync(db, CancellationToken.None);
        await DatabaseSeeder.SeedAsync(db, CancellationToken.None);

        Assert.Equal(5, await db.Unlockables.CountAsync());
        Assert.Equal(5, await db.Unlockables.Select(u => u.Code).Distinct().CountAsync());
        Assert.Equal(1, await db.DailySeeds.CountAsync());
    }
}
