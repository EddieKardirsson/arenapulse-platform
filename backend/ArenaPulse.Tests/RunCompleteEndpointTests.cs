using System.Net;
using System.Text.Json;

namespace ArenaPulse.Tests;

/// <summary><c>POST /api/runs/complete</c> over HTTP: binding, status codes and JSON shapes.</summary>
public sealed class RunCompleteEndpointTests : IAsyncLifetime
{
    private const string Blaster = "weapon_pulse_blaster";

    private TestApiHost _host = null!;
    private TestUser _pilot = null!;

    public async Task InitializeAsync()
    {
        _host = await TestApiHost.StartAsync();
        _pilot = await _host.RegisterAsync();
    }

    public Task DisposeAsync() => _host.DisposeAsync().AsTask();

    private static async Task<Guid> StartAsync(HttpClient client, string? mode = null)
    {
        var response = await client.PostAsync("/api/runs/start", TestApiHost.Json(mode is null ? "{}" : new { mode }));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await TestApiHost.ReadAsync(response)).GetProperty("runSessionId").GetGuid();
    }

    private static Dictionary<string, object?> Payload(Guid sessionId) => new()
    {
        ["runSessionId"] = sessionId,
        ["survived"] = true,
        ["durationSeconds"] = 122,
        ["enemiesDefeated"] = 210,
        ["coinsEarned"] = 95,
        ["score"] = 11_400,
        ["finalLevel"] = 11,
        ["weaponUsedCode"] = Blaster,
        ["completedAtUtc"] = DateTimeOffset.UtcNow,
    };

    private Task<HttpResponseMessage> CompleteAsync(object payload, HttpClient? client = null) =>
        (client ?? _pilot.Client).PostAsync("/api/runs/complete", TestApiHost.Json(payload));

    private async Task<JsonElement> ProfileAsync() =>
        await TestApiHost.ReadAsync(await _pilot.Client.GetAsync("/api/profile"));

    private async Task AssertNothingAwardedAsync()
    {
        var profile = await ProfileAsync();
        Assert.Equal(0, profile.GetProperty("coinBalance").GetInt32());
        Assert.Equal(0, profile.GetProperty("totalRuns").GetInt32());
    }

    private static async Task<string?> TitleAsync(HttpResponseMessage response) =>
        (await TestApiHost.ReadAsync(response)).GetProperty("title").GetString();

    [Fact]
    public async Task Complete_AValidRun_Returns200WithTheReward()
    {
        var id = await StartAsync(_pilot.Client);

        var response = await CompleteAsync(Payload(id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await TestApiHost.ReadAsync(response);
        Assert.Equal(id, json.GetProperty("runId").GetGuid());
        Assert.Equal(95, json.GetProperty("coinsAwarded").GetInt32());
        Assert.Equal(95, json.GetProperty("newCoinBalance").GetInt32());
        Assert.True(json.GetProperty("isNewBestScore").GetBoolean());

        var profile = await ProfileAsync();
        Assert.Equal(95, profile.GetProperty("coinBalance").GetInt32());
        Assert.Equal(1, profile.GetProperty("totalRuns").GetInt32());
        Assert.Equal(210, profile.GetProperty("totalKills").GetInt32());
        Assert.Equal(122, profile.GetProperty("bestSurvivalSeconds").GetInt32());
    }

    // 95 is a boss-kill victory; 180 is the full run; 185 is the 5 s clock tolerance.
    [Theory]
    [InlineData(1)]
    [InlineData(95)]
    [InlineData(180)]
    [InlineData(185)]
    public async Task Complete_AnyDurationInBounds_IsAccepted(int duration)
    {
        var payload = Payload(await StartAsync(_pilot.Client));
        payload["durationSeconds"] = duration;

        var response = await CompleteAsync(payload);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("durationSeconds", 0)]
    [InlineData("durationSeconds", -1)]
    [InlineData("durationSeconds", 186)]
    [InlineData("enemiesDefeated", -1)]
    [InlineData("enemiesDefeated", 5001)]
    [InlineData("coinsEarned", -1)]
    [InlineData("coinsEarned", 5001)]
    [InlineData("score", -1)]
    [InlineData("score", 500_001)]
    [InlineData("finalLevel", 0)]
    [InlineData("finalLevel", 101)]
    public async Task Complete_OutOfBounds_Returns400NamingTheField(string field, int value)
    {
        var payload = Payload(await StartAsync(_pilot.Client));
        payload[field] = value;

        var response = await CompleteAsync(payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await TestApiHost.ReadAsync(response)).GetProperty("errors");
        Assert.Equal([field], errors.EnumerateObject().Select(e => e.Name));
        await AssertNothingAwardedAsync();
    }

    [Fact]
    public async Task Complete_SeveralBadFields_ReportsAllOfThem()
    {
        var payload = Payload(await StartAsync(_pilot.Client));
        payload["durationSeconds"] = 0;
        payload["score"] = -5;
        payload["finalLevel"] = 101;

        var response = await CompleteAsync(payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await TestApiHost.ReadAsync(response)).GetProperty("errors");
        Assert.Equal(["durationSeconds", "finalLevel", "score"], errors.EnumerateObject().Select(e => e.Name).Order());
    }

    [Fact]
    public async Task Complete_AnUnknownSession_Returns400()
    {
        var response = await CompleteAsync(Payload(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Unknown run session", await TitleAsync(response));
    }

    [Fact]
    public async Task Complete_AnotherPlayersSession_Returns400AndLeavesItOpen()
    {
        var other = await _host.RegisterAsync("other@example.com", "Other_02");
        var theirs = await StartAsync(other.Client);

        var stolen = await CompleteAsync(Payload(theirs));
        var own = await CompleteAsync(Payload(theirs), other.Client);

        Assert.Equal(HttpStatusCode.BadRequest, stolen.StatusCode);
        Assert.Equal("Unknown run session", await TitleAsync(stolen));
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        await AssertNothingAwardedAsync();
    }

    [Fact]
    public async Task Complete_WithoutASessionId_Returns400()
    {
        var response = await CompleteAsync("{}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("weapon_arc_lance")]
    [InlineData("perk_magnet_core")]
    [InlineData("weapon_nope")]
    [InlineData("")]
    public async Task Complete_AWeaponThePlayerCannotUse_Returns400(string weapon)
    {
        var payload = Payload(await StartAsync(_pilot.Client));
        payload["weaponUsedCode"] = weapon;

        var response = await CompleteAsync(payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Weapon is not unlocked", await TitleAsync(response));
        await AssertNothingAwardedAsync();
    }

    [Fact]
    public async Task Complete_Twice_Returns409AndAwardsOnce()
    {
        var payload = Payload(await StartAsync(_pilot.Client));
        Assert.Equal(HttpStatusCode.OK, (await CompleteAsync(payload)).StatusCode);
        payload["coinsEarned"] = 5000;

        var replay = await CompleteAsync(payload);

        Assert.Equal(HttpStatusCode.Conflict, replay.StatusCode);
        Assert.Equal("Run already completed", await TitleAsync(replay));
        var profile = await ProfileAsync();
        Assert.Equal(95, profile.GetProperty("coinBalance").GetInt32());
        Assert.Equal(1, profile.GetProperty("totalRuns").GetInt32());
    }

    [Fact]
    public async Task Complete_ExtraFields_AreIgnored()
    {
        var payload = Payload(await StartAsync(_pilot.Client));
        payload["isValidated"] = false;
        payload["userId"] = Guid.NewGuid();
        payload["mode"] = "daily";

        var response = await CompleteAsync(payload);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Complete_ANumberTooLargeForTheField_Returns400()
    {
        var payload = Payload(await StartAsync(_pilot.Client));
        payload["score"] = 99_999_999_999L;

        var response = await CompleteAsync(payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertNothingAwardedAsync();
    }

    [Theory]
    [InlineData("score", "lots")]
    [InlineData("survived", "yes")]
    [InlineData("durationSeconds", 12.5)]
    [InlineData("runSessionId", "not-a-guid")]
    public async Task Complete_AWrongTypedField_Returns400(string field, object value)
    {
        var payload = Payload(await StartAsync(_pilot.Client));
        payload[field] = value;

        var response = await CompleteAsync(payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertNothingAwardedAsync();
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    public async Task Complete_UnreadableBody_Returns400(string body)
    {
        var response = await CompleteAsync(body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Complete_ADailyRun_ReachesTheDailyBoardOnly()
    {
        var id = await StartAsync(_pilot.Client, "daily");
        Assert.Equal(HttpStatusCode.OK, (await CompleteAsync(Payload(id))).StatusCode);

        var daily = await TestApiHost.ReadAsync(await _host.Anonymous.GetAsync("/api/leaderboard?mode=daily"));
        var standard = await TestApiHost.ReadAsync(await _host.Anonymous.GetAsync("/api/leaderboard"));

        var entry = Assert.Single(daily.GetProperty("entries").EnumerateArray());
        Assert.Equal(id, entry.GetProperty("runId").GetGuid());
        Assert.Equal("Pilot_01", entry.GetProperty("displayName").GetString());
        Assert.Equal(0, standard.GetProperty("entries").GetArrayLength());
    }
}
