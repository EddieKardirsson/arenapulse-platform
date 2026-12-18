using ArenaPulse.Api.Common;
using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Data;
using ArenaPulse.Api.Data.Entities;
using ArenaPulse.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ArenaPulse.Tests;

public sealed class RunServiceTests : IAsyncLifetime
{
    private const string Blaster = "weapon_pulse_blaster";
    private const string Lance = "weapon_arc_lance";

    private static readonly JwtOptions Jwt = new()
    {
        Issuer = "ArenaPulse.Api",
        Audience = "ArenaPulse.Web",
        Key = "unit-test-signing-key-0123456789-abcdef",
        ExpiresInMinutes = 60,
    };

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly FixedTimeProvider _clock = new(new DateTimeOffset(2026, 12, 17, 23, 59, 0, TimeSpan.Zero));
    private ArenaPulseDbContext _db = null!;
    private RunService _runs = null!;
    private Guid _userId;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ArenaPulseDbContext>().UseSqlite(_connection).Options;
        _db = new ArenaPulseDbContext(options);
        await _db.Database.EnsureCreatedAsync();
        await DatabaseSeeder.SeedAsync(_db, CancellationToken.None);

        _userId = await RegisterAsync("pilot@example.com", "Pilot_01");
        _runs = CreateRunService(_db);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private RunService CreateRunService(ArenaPulseDbContext db) =>
        new(db, new DailyChallengeService(db, _clock));

    private async Task<Guid> RegisterAsync(string email, string username)
    {
        var registered = await new AuthService(_db, Jwt).RegisterAsync(
            new RegisterRequest(email, username, "correct-horse-battery"), CancellationToken.None);
        _db.ChangeTracker.Clear();
        return registered.Response!.UserId;
    }

    private async Task<RunStartResponse> StartRunAsync(string? mode = null, Guid? userId = null)
    {
        var result = await _runs.StartRunAsync(userId ?? _userId, mode, CancellationToken.None);
        _db.ChangeTracker.Clear();
        return result.Value!;
    }

    private async Task<Guid> StartAsync(Guid? userId = null, string? mode = null) =>
        (await StartRunAsync(mode, userId)).RunSessionId;

    private Task<RunResult<RunCompleteResponse>> CompleteAsync(RunResultPayloadDto payload) =>
        _runs.CompleteRunAsync(_userId, payload, CancellationToken.None);

    private static RunResultPayloadDto Payload(Guid sessionId) => new(
        sessionId,
        Survived: true,
        DurationSeconds: 122,
        EnemiesDefeated: 210,
        CoinsEarned: 95,
        Score: 11_400,
        FinalLevel: 11,
        WeaponUsedCode: Blaster,
        CompletedAtUtc: DateTimeOffset.UtcNow);

    private Task<PlayerProfile> ProfileAsync() =>
        _db.PlayerProfiles.AsNoTracking().SingleAsync(p => p.UserId == _userId);

    private Task<GameRun> RunAsync(Guid id) => _db.GameRuns.AsNoTracking().SingleAsync(r => r.Id == id);

    private async Task AssertNothingAwardedAsync(Guid sessionId)
    {
        var profile = await ProfileAsync();
        Assert.Equal(0, profile.CoinBalance);
        Assert.Equal(0, profile.TotalRuns);
        var run = await RunAsync(sessionId);
        Assert.Null(run.CompletedAt);
        Assert.False(run.IsValidated);
    }

    [Fact]
    public async Task Start_CreatesPendingRun()
    {
        var id = await StartAsync();

        var run = await RunAsync(id);
        Assert.Equal(_userId, run.UserId);
        Assert.Null(run.CompletedAt);
        Assert.False(run.IsValidated);
        Assert.False(run.Victory);
        Assert.Equal(0, run.SurvivalSeconds);
        Assert.Equal(0, run.Kills);
        Assert.Equal(0, run.CoinsEarned);
        Assert.Equal(0, run.Score);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("standard")]
    public async Task Start_Standard_HasNoSeed(string? mode)
    {
        var seedRows = await _db.DailySeeds.CountAsync();

        var started = await StartRunAsync(mode);

        Assert.Equal(new RunStartResponse(started.RunSessionId, "standard", null, null), started);
        var run = await RunAsync(started.RunSessionId);
        Assert.Equal("standard", run.Mode);
        Assert.Null(run.DailySeedId);
        Assert.Equal(0, run.SeedUsed);
        Assert.Equal(seedRows, await _db.DailySeeds.CountAsync());
    }

    [Fact]
    public async Task Start_Daily_AssignsTodaysSeed()
    {
        var started = await StartRunAsync("daily");

        var seed = await _db.DailySeeds.AsNoTracking()
            .SingleAsync(d => d.ChallengeDate == new DateOnly(2026, 12, 17));
        Assert.Equal(new RunStartResponse(started.RunSessionId, "daily", 20261217, seed.Id), started);
        var run = await RunAsync(started.RunSessionId);
        Assert.Equal("daily", run.Mode);
        Assert.Equal(seed.Id, run.DailySeedId);
        Assert.Equal(20261217, run.SeedUsed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Daily")]
    [InlineData("endless")]
    public async Task Start_UnknownMode_CreatesNothing(string mode)
    {
        var result = await _runs.StartRunAsync(_userId, mode, CancellationToken.None);

        Assert.Equal(RunStatus.ValidationFailed, result.Status);
        Assert.Equal(["mode"], result.Errors.Keys);
        Assert.Equal(0, await _db.GameRuns.CountAsync());
    }

    [Fact]
    public async Task Complete_DailyAfterMidnight_KeepsTheStartingDay()
    {
        var started = await StartRunAsync("daily");
        _clock.Now = _clock.Now.AddMinutes(3);

        var result = await CompleteAsync(Payload(started.RunSessionId));

        Assert.Equal(RunStatus.Success, result.Status);
        Assert.Equal(95, result.Value!.NewCoinBalance);
        var run = await RunAsync(started.RunSessionId);
        Assert.True(run.IsValidated);
        Assert.True(run.Victory);
        Assert.Equal(122, run.SurvivalSeconds);
        Assert.Equal("daily", run.Mode);
        Assert.Equal(started.DailySeedId, run.DailySeedId);
        Assert.Equal(started.Seed, run.SeedUsed);
    }

    [Fact]
    public async Task Complete_NewBestScore_IsJudgedWithinTheMode()
    {
        async Task<bool> PlayAsync(string mode, int score) =>
            (await CompleteAsync(Payload(await StartAsync(mode: mode)) with { Score = score }))
                .Value!.IsNewBestScore;

        Assert.True(await PlayAsync("standard", 5000));
        Assert.True(await PlayAsync("daily", 1000));
        Assert.False(await PlayAsync("daily", 900));
        Assert.False(await PlayAsync("standard", 4000));
    }

    [Fact]
    public async Task UnknownUser_ReturnsPlayerNotFound()
    {
        var stranger = Guid.NewGuid();
        var ct = CancellationToken.None;

        Assert.Equal(RunStatus.PlayerNotFound, (await _runs.StartRunAsync(stranger, null, ct)).Status);
        Assert.Equal(
            RunStatus.PlayerNotFound,
            (await _runs.CompleteRunAsync(stranger, Payload(Guid.NewGuid()), ct)).Status);
    }

    [Fact]
    public async Task Complete_BossKillVictory_PersistsRunAndUpdatesProfile()
    {
        var id = await StartAsync();

        var result = await CompleteAsync(Payload(id));

        Assert.Equal(RunStatus.Success, result.Status);
        Assert.Equal(new RunCompleteResponse(id, 95, 95, IsNewBestScore: true), result.Value);

        var run = await RunAsync(id);
        Assert.True(run.Victory);
        Assert.True(run.IsValidated);
        Assert.NotNull(run.CompletedAt);
        Assert.Equal(122, run.SurvivalSeconds);
        Assert.Equal(210, run.Kills);
        Assert.Equal(95, run.CoinsEarned);
        Assert.Equal(11_400, run.Score);

        var profile = await ProfileAsync();
        Assert.Equal(95, profile.CoinBalance);
        Assert.Equal(1, profile.TotalRuns);
        Assert.Equal(210, profile.TotalKills);
        Assert.Equal(122, profile.BestSurvivalSeconds);
    }

    [Fact]
    public async Task Complete_Twice_ReturnsConflictAndAwardsOnce()
    {
        var id = await StartAsync();
        await CompleteAsync(Payload(id));

        var second = await CompleteAsync(Payload(id));

        Assert.Equal(RunStatus.AlreadyCompleted, second.Status);
        var profile = await ProfileAsync();
        Assert.Equal(95, profile.CoinBalance);
        Assert.Equal(1, profile.TotalRuns);
    }

    [Fact]
    public async Task Complete_AccumulatesStats_AndFlagsOnlyStrictlyBetterScores()
    {
        async Task<RunCompleteResponse> PlayAsync(int score, int duration) =>
            (await CompleteAsync(Payload(await StartAsync()) with { Score = score, DurationSeconds = duration })).Value!;

        Assert.True((await PlayAsync(1000, 150)).IsNewBestScore);
        Assert.False((await PlayAsync(1000, 90)).IsNewBestScore);
        Assert.False((await PlayAsync(999, 90)).IsNewBestScore);
        var best = await PlayAsync(1001, 90);

        Assert.True(best.IsNewBestScore);
        Assert.Equal(380, best.NewCoinBalance);
        var profile = await ProfileAsync();
        Assert.Equal(4, profile.TotalRuns);
        Assert.Equal(840, profile.TotalKills);
        Assert.Equal(150, profile.BestSurvivalSeconds);
    }

    [Fact]
    public async Task Complete_ZeroScoreFirstRun_IsNotANewBest()
    {
        var result = await CompleteAsync(Payload(await StartAsync()) with { Score = 0 });

        Assert.False(result.Value!.IsNewBestScore);
    }

    [Fact]
    public async Task Complete_UnknownSession_IsRejected()
    {
        var result = await CompleteAsync(Payload(Guid.NewGuid()));

        Assert.Equal(RunStatus.SessionNotFound, result.Status);
        Assert.Equal(0, (await ProfileAsync()).CoinBalance);
    }

    [Fact]
    public async Task Complete_AnotherPlayersSession_IsRejected()
    {
        var other = await RegisterAsync("rival@example.com", "Rival_01");
        var id = await StartAsync(other);

        var result = await CompleteAsync(Payload(id));

        Assert.Equal(RunStatus.SessionNotFound, result.Status);
        Assert.Null((await RunAsync(id)).CompletedAt);
        Assert.Equal(0, (await ProfileAsync()).CoinBalance);
    }

    [Theory]
    [InlineData(1, 0, 0, 0, 1)]
    [InlineData(185, 5000, 5000, 500_000, 100)]
    public async Task Complete_AtTheBounds_IsAccepted(int duration, int enemies, int coins, int score, int level)
    {
        var result = await CompleteAsync(Payload(await StartAsync()) with
        {
            DurationSeconds = duration,
            EnemiesDefeated = enemies,
            CoinsEarned = coins,
            Score = score,
            FinalLevel = level,
        });

        Assert.Equal(RunStatus.Success, result.Status);
    }

    [Theory]
    [InlineData("durationSeconds", 0)]
    [InlineData("durationSeconds", 186)]
    [InlineData("enemiesDefeated", -1)]
    [InlineData("enemiesDefeated", 5001)]
    [InlineData("coinsEarned", -1)]
    [InlineData("coinsEarned", 5001)]
    [InlineData("score", -1)]
    [InlineData("score", 500_001)]
    [InlineData("finalLevel", 0)]
    [InlineData("finalLevel", 101)]
    public async Task Complete_OutOfBounds_ChangesNothing(string field, int value)
    {
        var id = await StartAsync();
        var payload = Payload(id);
        payload = field switch
        {
            "durationSeconds" => payload with { DurationSeconds = value },
            "enemiesDefeated" => payload with { EnemiesDefeated = value },
            "coinsEarned" => payload with { CoinsEarned = value },
            "score" => payload with { Score = value },
            _ => payload with { FinalLevel = value },
        };

        var result = await CompleteAsync(payload);

        Assert.Equal(RunStatus.ValidationFailed, result.Status);
        Assert.Equal([field], result.Errors.Keys);
        await AssertNothingAwardedAsync(id);
    }

    [Theory]
    [InlineData(Lance)]
    [InlineData("perk_magnet_core")]
    [InlineData("weapon_nope")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Complete_DisallowedWeapon_ChangesNothing(string? code)
    {
        var id = await StartAsync();

        var result = await CompleteAsync(Payload(id) with { WeaponUsedCode = code! });

        Assert.Equal(RunStatus.WeaponNotAllowed, result.Status);
        await AssertNothingAwardedAsync(id);
    }

    [Fact]
    public async Task Complete_LosingTheRace_ReturnsConflictAndRollsBack()
    {
        var id = await StartAsync();
        var options = new DbContextOptionsBuilder<ArenaPulseDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new CompleteRunOnTransactionStart(id))
            .Options;
        await using var db = new ArenaPulseDbContext(options);

        var result = await CreateRunService(db).CompleteRunAsync(_userId, Payload(id), CancellationToken.None);

        Assert.Equal(RunStatus.AlreadyCompleted, result.Status);
        var profile = await ProfileAsync();
        Assert.Equal(0, profile.CoinBalance);
        Assert.Equal(0, profile.TotalRuns);
        Assert.Equal(0, profile.TotalKills);
        Assert.Equal(0, profile.BestSurvivalSeconds);
    }

    [Fact]
    public async Task Complete_WithUnlockedWeapon_IsAccepted()
    {
        await _db.PlayerProfiles.ExecuteUpdateAsync(s => s.SetProperty(p => p.CoinBalance, 250));
        await new PlayerService(_db).UnlockItemAsync(_userId, new UnlockItemRequest(Lance), CancellationToken.None);
        _db.ChangeTracker.Clear();

        var result = await CompleteAsync(Payload(await StartAsync()) with { WeaponUsedCode = Lance });

        Assert.Equal(RunStatus.Success, result.Status);
        Assert.Equal(95, result.Value!.NewCoinBalance);
    }

    /// <summary>
    /// Stands in for a parallel request that completes the run after the early
    /// "already completed" check has passed.
    /// </summary>
    private sealed class CompleteRunOnTransactionStart(Guid runId) : DbTransactionInterceptor
    {
        public override async ValueTask<System.Data.Common.DbTransaction> TransactionStartedAsync(
            System.Data.Common.DbConnection connection,
            TransactionEndEventData eventData,
            System.Data.Common.DbTransaction result,
            CancellationToken cancellationToken = default)
        {
            var context = eventData.Context!;
            await context.Set<GameRun>()
                .Where(r => r.Id == runId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.CompletedAt, DateTime.UtcNow), cancellationToken);
            return result;
        }
    }
}
