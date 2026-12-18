using System.Net;
using System.Text.Json;
using ArenaPulse.Api.Data.Entities;
using ArenaPulse.Api.Services;

namespace ArenaPulse.Tests;

/// <summary><c>GET /api/leaderboard</c> over HTTP: query binding, clamping and the response shape.</summary>
public sealed class LeaderboardEndpointTests : IAsyncLifetime
{
    private static readonly DateOnly PastDay = new(2026, 1, 1);

    private TestApiHost _host = null!;
    private TestUser _pilot = null!;

    public async Task InitializeAsync()
    {
        _host = await TestApiHost.StartAsync();
        _pilot = await _host.RegisterAsync();
    }

    public Task DisposeAsync() => _host.DisposeAsync().AsTask();

    private Task SeedRunsAsync(int count, string mode = "standard", DailySeed? seed = null) =>
        _host.UseDbAsync(async db =>
        {
            if (seed is not null)
                db.DailySeeds.Add(seed);

            db.GameRuns.AddRange(Enumerable.Range(1, count).Select(score => new GameRun
            {
                UserId = _pilot.UserId,
                Mode = mode,
                DailySeedId = seed?.Id,
                SeedUsed = seed?.SeedValue ?? 0,
                Score = score,
                SurvivalSeconds = 100,
                Kills = score,
                Victory = score % 2 == 0,
                StartedAt = DateTime.UtcNow,
                CompletedAt = DateTime.UtcNow,
                IsValidated = true,
            }));
            await db.SaveChangesAsync();
        });

    private async Task<JsonElement> BoardAsync(string query = "")
    {
        var response = await _host.Anonymous.GetAsync($"/api/leaderboard{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await TestApiHost.ReadAsync(response);
    }

    [Theory]
    [InlineData("", 10)]
    [InlineData("?limit=1", 1)]
    [InlineData("?limit=0", 1)]
    [InlineData("?limit=-5", 1)]
    [InlineData("?limit=25", 25)]
    [InlineData("?limit=50", 50)]
    [InlineData("?limit=51", 50)]
    [InlineData("?limit=500", 50)]
    public async Task Limit_IsDefaultedAndClamped(string query, int expected)
    {
        await SeedRunsAsync(55);

        var board = await BoardAsync(query);

        Assert.Equal(expected, board.GetProperty("entries").GetArrayLength());
    }

    [Theory]
    [InlineData("?limit=abc")]
    [InlineData("?limit=1.5")]
    [InlineData("?limit=99999999999")]
    public async Task Limit_ThatIsNotAnInteger_Returns400(string query)
    {
        var response = await _host.Anonymous.GetAsync($"/api/leaderboard{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("?mode=Daily")]
    [InlineData("?mode=DAILY")]
    [InlineData("?mode=weekly")]
    [InlineData("?mode=")]
    public async Task Mode_IsCaseSensitiveAndMustBeKnown(string query)
    {
        var response = await _host.Anonymous.GetAsync($"/api/leaderboard{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await TestApiHost.ReadAsync(response)).GetProperty("errors");
        Assert.Equal(["mode"], errors.EnumerateObject().Select(e => e.Name));
    }

    [Theory]
    [InlineData("?mode=daily&date=2026-02-30")]
    [InlineData("?mode=daily&date=2026-1-5")]
    [InlineData("?mode=daily&date=20261217")]
    [InlineData("?mode=daily&date=2026-12-17T00:00:00")]
    [InlineData("?mode=daily&date=")]
    public async Task Date_MustBeARealYyyyMmDd(string query)
    {
        var response = await _host.Anonymous.GetAsync($"/api/leaderboard{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await TestApiHost.ReadAsync(response)).GetProperty("errors");
        Assert.Equal(["date"], errors.EnumerateObject().Select(e => e.Name));
    }

    [Fact]
    public async Task BadMode_AndBadDate_AreBothReported()
    {
        var response = await _host.Anonymous.GetAsync("/api/leaderboard?mode=weekly&date=soon");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await TestApiHost.ReadAsync(response)).GetProperty("errors");
        Assert.Equal(["date", "mode"], errors.EnumerateObject().Select(e => e.Name).Order());
    }

    [Fact]
    public async Task StandardBoard_HasNoDateOrSeed_AndRanksEntriesFromOne()
    {
        await SeedRunsAsync(3);

        var board = await BoardAsync();

        Assert.Equal("standard", board.GetProperty("mode").GetString());
        Assert.Equal(JsonValueKind.Null, board.GetProperty("date").ValueKind);
        Assert.Equal(JsonValueKind.Null, board.GetProperty("seed").ValueKind);
        var entries = board.GetProperty("entries").EnumerateArray().ToList();
        Assert.Equal([1, 2, 3], entries.Select(e => e.GetProperty("rank").GetInt32()));
        Assert.Equal([3, 2, 1], entries.Select(e => e.GetProperty("score").GetInt32()));

        var top = entries[0];
        Assert.Equal(_pilot.UserId, top.GetProperty("userId").GetGuid());
        Assert.Equal("Pilot_01", top.GetProperty("displayName").GetString());
        Assert.Equal(3, top.GetProperty("kills").GetInt32());
        Assert.Equal(100, top.GetProperty("survivalSeconds").GetInt32());
        Assert.False(top.GetProperty("victory").GetBoolean());
        Assert.NotEqual(Guid.Empty, top.GetProperty("runId").GetGuid());
        Assert.True(top.TryGetProperty("completedAt", out _));
    }

    [Fact]
    public async Task StandardBoard_IgnoresTheDate()
    {
        await SeedRunsAsync(2);

        var board = await BoardAsync($"?date={PastDay:yyyy-MM-dd}");

        Assert.Equal(JsonValueKind.Null, board.GetProperty("date").ValueKind);
        Assert.Equal(2, board.GetProperty("entries").GetArrayLength());
    }

    [Fact]
    public async Task DailyBoard_WithoutADate_IsTodaysChallenge()
    {
        var today = DateOnly.FromDateTime(_host.Clock.GetUtcNow().UtcDateTime);

        var board = await BoardAsync("?mode=daily");

        Assert.Equal("daily", board.GetProperty("mode").GetString());
        Assert.Equal($"{today:yyyy-MM-dd}", board.GetProperty("date").GetString());
        // Today's row exists once the host has seeded it; reading the board never creates one.
        Assert.Equal(DailyChallengeService.SeedFor(today), board.GetProperty("seed").GetInt32());
        Assert.Equal(0, board.GetProperty("entries").GetArrayLength());
    }

    [Fact]
    public async Task DailyBoard_ForADate_ListsOnlyThatDaysRuns()
    {
        var seed = new DailySeed { ChallengeDate = PastDay, SeedValue = DailyChallengeService.SeedFor(PastDay) };
        await SeedRunsAsync(2, mode: "daily", seed: seed);
        await SeedRunsAsync(4);

        var board = await BoardAsync($"?mode=daily&date={PastDay:yyyy-MM-dd}");

        Assert.Equal("2026-01-01", board.GetProperty("date").GetString());
        Assert.Equal(20260101, board.GetProperty("seed").GetInt32());
        Assert.Equal(2, board.GetProperty("entries").GetArrayLength());
    }

    [Fact]
    public async Task DailyBoard_ForADateWithoutAChallenge_IsEmptyWithANullSeed()
    {
        var board = await BoardAsync("?mode=daily&date=2020-06-15");

        Assert.Equal("2020-06-15", board.GetProperty("date").GetString());
        Assert.Equal(JsonValueKind.Null, board.GetProperty("seed").ValueKind);
        Assert.Equal(0, board.GetProperty("entries").GetArrayLength());
    }

    [Fact]
    public async Task DailyBoard_ForAPastDate_DoesNotCreateAChallenge()
    {
        await BoardAsync("?mode=daily&date=2020-06-15");

        var rows = await _host.UseDbAsync(db => Task.FromResult(db.DailySeeds.Count()));

        // Only today's row, written when the host started.
        Assert.Equal(1, rows);
    }
}
