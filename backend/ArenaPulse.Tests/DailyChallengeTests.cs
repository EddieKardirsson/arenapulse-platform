using ArenaPulse.Api.Data;
using ArenaPulse.Api.Data.Entities;
using ArenaPulse.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ArenaPulse.Tests;

public sealed class DailyChallengeTests : IAsyncLifetime
{
    private static readonly DateOnly Day = new(2026, 12, 17);

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(2026, 12, 17, 23, 59, 0, TimeSpan.Zero));
    private ArenaPulseDbContext _db = null!;
    private DailyChallengeService _challenges = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        _db = CreateContext();
        await _db.Database.EnsureCreatedAsync();
        _challenges = new DailyChallengeService(_db, _clock);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private ArenaPulseDbContext CreateContext(params IInterceptor[] interceptors) => new(
        new DbContextOptionsBuilder<ArenaPulseDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(interceptors)
            .Options);

    [Fact]
    public async Task GetToday_CreatesTheSeedForTheUtcDate()
    {
        var challenge = await _challenges.GetTodayAsync(CancellationToken.None);

        var row = await _db.DailySeeds.AsNoTracking().SingleAsync();
        Assert.Equal(row.Id, challenge.DailySeedId);
        Assert.Equal(Day, challenge.Date);
        Assert.Equal(20261217, challenge.Seed);
        Assert.Equal(new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc), challenge.NextResetAtUtc);
        Assert.Equal(DateTimeKind.Utc, challenge.NextResetAtUtc.Kind);
    }

    [Fact]
    public async Task GetToday_UsesUtc_WhateverTheClockOffset()
    {
        _clock.Now = new DateTimeOffset(2026, 12, 18, 0, 30, 0, TimeSpan.FromHours(1));

        Assert.Equal(Day, (await _challenges.GetTodayAsync(CancellationToken.None)).Date);
    }

    [Fact]
    public async Task GetToday_SameDay_ReturnsTheSameRow()
    {
        var first = await _challenges.GetTodayAsync(CancellationToken.None);
        var second = await _challenges.GetTodayAsync(CancellationToken.None);

        Assert.Equal(first, second);
        Assert.Equal(1, await _db.DailySeeds.CountAsync());
    }

    [Fact]
    public async Task GetToday_DifferentDays_GiveDifferentSeeds()
    {
        var first = await _challenges.GetTodayAsync(CancellationToken.None);
        _clock.Now = _clock.Now.AddMinutes(2);
        var second = await _challenges.GetTodayAsync(CancellationToken.None);

        Assert.NotEqual(first.DailySeedId, second.DailySeedId);
        Assert.NotEqual(first.Seed, second.Seed);
        Assert.Equal(2, await _db.DailySeeds.CountAsync());
    }

    [Fact]
    public async Task GetToday_LosingTheInsertRace_ReturnsTheWinningRow()
    {
        var winner = new DailySeed { ChallengeDate = Day, SeedValue = 42 };
        await using var db = CreateContext(new InsertFirst(() => CreateContext(), winner));

        var challenge = await new DailyChallengeService(db, _clock).GetTodayAsync(CancellationToken.None);

        Assert.Equal(winner.Id, challenge.DailySeedId);
        Assert.Equal(42, challenge.Seed);
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Equal(1, await _db.DailySeeds.CountAsync());
    }

    /// <summary>Stands in for a parallel request that inserts between the lookup and the save.</summary>
    private sealed class InsertFirst(Func<ArenaPulseDbContext> createContext, DailySeed seed) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            await using var other = createContext();
            other.DailySeeds.Add(seed);
            await other.SaveChangesAsync(cancellationToken);
            return result;
        }
    }
}
