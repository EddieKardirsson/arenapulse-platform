using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Data;
using ArenaPulse.Api.Data.Entities;
using ArenaPulse.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace ArenaPulse.Tests;

public sealed class LeaderboardTests : IAsyncLifetime
{
    private static readonly DateTime Noon = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly List<string> _commands = [];
    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(Noon));
    private ArenaPulseDbContext _db = null!;
    private LeaderboardService _leaderboard = null!;
    private User _pilot = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ArenaPulseDbContext>()
            .UseSqlite(_connection)
            .LogTo(_commands.Add, [RelationalEventId.CommandExecuted], LogLevel.Information)
            .Options;
        _db = new ArenaPulseDbContext(options);
        await _db.Database.EnsureCreatedAsync();

        _pilot = new User { Email = "pilot@example.com", Username = "Pilot_01", PasswordHash = "unused" };
        _db.Users.Add(_pilot);
        await _db.SaveChangesAsync();

        _leaderboard = new LeaderboardService(_db, new DailyChallengeService(_db, _clock));
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private GameRun Run(int score, int survival = 100, int minutes = 0) => new()
    {
        UserId = _pilot.Id,
        Score = score,
        SurvivalSeconds = survival,
        CompletedAt = Noon.AddMinutes(minutes),
        IsValidated = true,
    };

    private async Task SeedAsync(params GameRun[] runs)
    {
        _db.GameRuns.AddRange(runs);
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();
        _commands.Clear();
    }

    private Task<LeaderboardResponse> BoardAsync(
        string mode, DateOnly? date = null, int limit = LeaderboardService.DefaultLimit) =>
        _leaderboard.GetLeaderboardAsync(limit, mode, date, CancellationToken.None);

    private async Task<IReadOnlyList<LeaderboardEntryDto>> TopAsync(int limit = LeaderboardService.DefaultLimit) =>
        (await BoardAsync("standard", limit: limit)).Entries;

    private static DailySeed Seed(int day) => new()
    {
        ChallengeDate = new DateOnly(2026, 12, day),
        SeedValue = 20261200 + day,
    };

    private GameRun DailyRun(DailySeed seed, int score)
    {
        var run = Run(score);
        run.Mode = "daily";
        run.DailySeedId = seed.Id;
        run.SeedUsed = seed.SeedValue;
        return run;
    }

    [Fact]
    public async Task EmptyDatabase_ReturnsNoEntries()
    {
        Assert.Empty(await TopAsync());
    }

    [Fact]
    public async Task Entry_CarriesRunAndPlayerDetails()
    {
        var run = Run(1200, survival: 140);
        run.Kills = 77;
        run.Victory = true;
        await SeedAsync(run);

        var entry = Assert.Single(await TopAsync());

        Assert.Equal(new LeaderboardEntryDto(1, run.Id, _pilot.Id, "Pilot_01", 1200, 77, 140, true, Noon), entry);
    }

    [Fact]
    public async Task RanksByScore_ThenSurvival_ThenEarliestCompletion()
    {
        var top = Run(900, survival: 10);
        var longer = Run(500, survival: 150, minutes: 5);
        var earlier = Run(500, survival: 100, minutes: 1);
        var later = Run(500, survival: 100, minutes: 2);
        var last = Run(100, survival: 180);
        await SeedAsync(later, last, earlier, top, longer);

        var entries = await TopAsync();

        Assert.Equal([top.Id, longer.Id, earlier.Id, later.Id, last.Id], entries.Select(e => e.RunId));
        Assert.Equal([1, 2, 3, 4, 5], entries.Select(e => e.Rank));
    }

    [Fact]
    public async Task ExcludesUnvalidatedIncompleteAndNonStandardRuns()
    {
        var counted = Run(100);
        var unvalidated = Run(900);
        unvalidated.IsValidated = false;
        var incomplete = Run(800);
        incomplete.CompletedAt = null;
        var daily = Run(700);
        daily.Mode = "daily";
        await SeedAsync(counted, unvalidated, incomplete, daily);

        var entry = Assert.Single(await TopAsync());

        Assert.Equal(counted.Id, entry.RunId);
        Assert.Equal(1, entry.Rank);
    }

    [Theory]
    [InlineData(int.MinValue, 1)]
    [InlineData(0, 1)]
    [InlineData(3, 3)]
    [InlineData(50, 50)]
    [InlineData(int.MaxValue, 50)]
    public async Task Limit_IsClamped(int limit, int expected)
    {
        await SeedAsync([.. Enumerable.Range(1, 55).Select(score => Run(score))]);

        var entries = await TopAsync(limit);

        Assert.Equal(expected, entries.Count);
        Assert.Equal(55, entries[0].Score);
    }

    [Fact]
    public async Task DefaultLimit_IsTen()
    {
        await SeedAsync([.. Enumerable.Range(1, 12).Select(score => Run(score))]);

        Assert.Equal(10, (await TopAsync()).Count);
    }

    [Fact]
    public async Task ReadsTheBoardInOneJoinedQuery()
    {
        await SeedAsync(Run(100), Run(200));

        await TopAsync();

        var command = Assert.Single(_commands);
        Assert.Equal(1, command.Split("JOIN").Length - 1);
        Assert.Empty(_db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task StandardAndDailyBoards_AreSeparate_AndDailyIsScopedToItsDate()
    {
        var yesterday = Seed(15);
        var today = Seed(16);
        _db.DailySeeds.AddRange(yesterday, today);
        var standard = Run(100);
        var todays = DailyRun(today, 200);
        var yesterdays = DailyRun(yesterday, 900);
        await SeedAsync(standard, todays, yesterdays);

        var standardBoard = await BoardAsync("standard", new DateOnly(2026, 12, 15));
        var defaultDaily = await BoardAsync("daily");
        var earlierDaily = await BoardAsync("daily", new DateOnly(2026, 12, 15));

        Assert.Equal(("standard", null, null), (standardBoard.Mode, standardBoard.Date, standardBoard.Seed));
        Assert.Equal(standard.Id, Assert.Single(standardBoard.Entries).RunId);
        Assert.Equal(("daily", today.ChallengeDate, 20261216), (defaultDaily.Mode, defaultDaily.Date!.Value, defaultDaily.Seed!.Value));
        Assert.Equal(todays.Id, Assert.Single(defaultDaily.Entries).RunId);
        Assert.Equal(20261215, earlierDaily.Seed);
        Assert.Equal(yesterdays.Id, Assert.Single(earlierDaily.Entries).RunId);
    }

    [Fact]
    public async Task DailyBoard_WithoutValidatedRuns_IsEmpty()
    {
        var seed = Seed(16);
        _db.DailySeeds.Add(seed);
        var pending = DailyRun(seed, 500);
        pending.IsValidated = false;
        await SeedAsync(pending);

        var seededDay = await BoardAsync("daily");
        var unseededDay = await BoardAsync("daily", new DateOnly(2026, 1, 1));

        Assert.Empty(seededDay.Entries);
        Assert.Equal(20261216, seededDay.Seed);
        Assert.Empty(unseededDay.Entries);
        Assert.Null(unseededDay.Seed);
        // Reading a board never creates a seed.
        Assert.Equal(1, await _db.DailySeeds.CountAsync());
    }

    [Fact]
    public async Task DailyBoard_ReadsRunsInOneJoinedQuery()
    {
        var seed = Seed(16);
        _db.DailySeeds.Add(seed);
        await SeedAsync(DailyRun(seed, 100));

        await BoardAsync("daily");

        // One lookup for the day's seed, then the board itself.
        Assert.Equal(2, _commands.Count);
        Assert.Equal(1, _commands[1].Split("JOIN").Length - 1);
        Assert.Empty(_db.ChangeTracker.Entries());
    }
}
