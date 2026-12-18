using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ArenaPulse.Api.Common;
using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Data;
using ArenaPulse.Api.Endpoints;
using ArenaPulse.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ArenaPulse.Tests;

/// <summary>
/// Real HTTP against an in-process server on an ephemeral port, backed by SQLite. Covers what the
/// service tests cannot: body and query binding, status codes and JSON shapes.
/// </summary>
public sealed class RunEndpointTests : IAsyncLifetime
{
    private static readonly JwtOptions Jwt = new()
    {
        Issuer = "ArenaPulse.Api",
        Audience = "ArenaPulse.Web",
        Key = "unit-test-signing-key-0123456789-abcdef",
        ExpiresInMinutes = 60,
    };

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddDbContext<ArenaPulseDbContext>(options => options.UseSqlite(_connection));
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddScoped<IRunService, RunService>();
        builder.Services.AddScoped<LeaderboardService>();
        builder.Services.AddScoped<DailyChallengeService>();
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = Jwt.CreateValidationParameters();
            });
        builder.Services.AddAuthorization();

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapRunEndpoints();
        _app.MapDailyChallengeEndpoints();

        string token;
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ArenaPulseDbContext>();
            await db.Database.EnsureCreatedAsync();
            await DatabaseSeeder.SeedAsync(db, CancellationToken.None);
            var registered = await new AuthService(db, Jwt).RegisterAsync(
                new RegisterRequest("pilot@example.com", "Pilot_01", "correct-horse-battery"),
                CancellationToken.None);
            token = registered.Response!.Token;
        }

        await _app.StartAsync();
        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.First()) };
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private static StringContent Body(string json) => new(json, Encoding.UTF8, "application/json");

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    // null: no body at all, as the current frontend sends it.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("""{"mode":"standard"}""")]
    public async Task Start_WithoutAMode_IsStandard(string? body)
    {
        var response = await _client.PostAsync("/api/runs/start", body is null ? null : Body(body));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await JsonAsync(response);
        Assert.True(Guid.TryParse(json.GetProperty("runSessionId").GetString(), out _));
        Assert.Equal("standard", json.GetProperty("mode").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("seed").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("dailySeedId").ValueKind);
    }

    [Fact]
    public async Task Start_Daily_IgnoresAClientSuppliedSeed()
    {
        var response = await _client.PostAsync(
            "/api/runs/start",
            Body("""{"mode":"daily","seed":1,"dailySeedId":"11111111-1111-1111-1111-111111111111"}"""));
        var challenge = await JsonAsync(await _client.GetAsync("/api/daily-challenge"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await JsonAsync(response);
        Assert.Equal("daily", json.GetProperty("mode").GetString());
        Assert.Equal(challenge.GetProperty("seed").GetInt32(), json.GetProperty("seed").GetInt32());
        Assert.Equal(challenge.GetProperty("dailySeedId").GetGuid(), json.GetProperty("dailySeedId").GetGuid());
    }

    [Theory]
    [InlineData("""{"mode":"endless"}""")]
    [InlineData("""{"mode":""}""")]
    [InlineData("""{"mode":5}""")]
    [InlineData("not json")]
    public async Task Start_InvalidBody_ReturnsBadRequest(string body)
    {
        var response = await _client.PostAsync("/api/runs/start", Body(body));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DailyChallenge_IsPublic_AndShapedForClients()
    {
        _client.DefaultRequestHeaders.Authorization = null;

        var response = await _client.GetAsync("/api/daily-challenge");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await JsonAsync(response);
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", json.GetProperty("date").GetString());
        Assert.EndsWith("T00:00:00Z", json.GetProperty("nextResetAtUtc").GetString());
        Assert.True(json.GetProperty("seed").GetInt32() > 0);
        Assert.NotEqual(Guid.Empty, json.GetProperty("dailySeedId").GetGuid());
    }

    [Theory]
    [InlineData("", "standard")]
    [InlineData("?mode=daily", "daily")]
    [InlineData("?mode=daily&date=2026-01-01", "daily")]
    public async Task Leaderboard_ValidQuery_ReturnsTheBoard(string query, string mode)
    {
        _client.DefaultRequestHeaders.Authorization = null;

        var response = await _client.GetAsync($"/api/leaderboard{query}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await JsonAsync(response);
        Assert.Equal(mode, json.GetProperty("mode").GetString());
        Assert.Equal(0, json.GetProperty("entries").GetArrayLength());
    }

    [Theory]
    [InlineData("?mode=endless")]
    [InlineData("?mode=daily&date=17-12-2026")]
    [InlineData("?mode=daily&date=2026-13-01")]
    [InlineData("?date=yesterday")]
    public async Task Leaderboard_InvalidQuery_ReturnsBadRequest(string query)
    {
        var response = await _client.GetAsync($"/api/leaderboard{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
