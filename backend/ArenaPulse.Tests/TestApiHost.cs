using System.Net.Http.Headers;
using System.Security.Claims;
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
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ArenaPulse.Tests;

/// <summary>A registered player and a client that sends their token.</summary>
internal sealed record TestUser(Guid UserId, string Email, string Token, HttpClient Client);

/// <summary>What is wrong with a token made by <see cref="TestApiHost.CreateToken"/>.</summary>
public enum TokenFlaw
{
    None,
    Expired,
    WrongKey,
    WrongIssuer,
    WrongAudience,
    WrongAlgorithm,
    Unsigned,
    NoSubject,
}

/// <summary>
/// The API's routes over real HTTP on an ephemeral loopback port, backed by an in-memory SQLite
/// database. Routes are registered with the same extension methods as <c>Program.cs</c>, so the
/// two cannot drift apart. Nothing touches Docker, PostgreSQL or the disk.
/// </summary>
internal sealed class TestApiHost : IAsyncDisposable
{
    public const string Password = "correct-horse-battery";

    public static readonly JwtOptions Jwt = new()
    {
        Issuer = "ArenaPulse.Api",
        Audience = "ArenaPulse.Web",
        Key = "unit-test-signing-key-0123456789-abcdef",
        ExpiresInMinutes = 60,
    };

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly List<HttpClient> _clients = [];
    private WebApplication? _app;

    /// <summary>The clock the daily challenge reads. It starts at the real time.</summary>
    public FixedTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    /// <summary>A client that sends no token.</summary>
    public HttpClient Anonymous { get; private set; } = null!;

    public static async Task<TestApiHost> StartAsync()
    {
        var host = new TestApiHost();
        try
        {
            await host.InitializeAsync();
        }
        catch
        {
            await host.DisposeAsync();
            throw;
        }

        return host;
    }

    private async Task InitializeAsync()
    {
        await _connection.OpenAsync();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddDbContext<ArenaPulseDbContext>(options => options.UseSqlite(_connection));
        builder.Services.AddSingleton(Jwt);
        builder.Services.AddSingleton<TimeProvider>(Clock);
        builder.Services.AddScoped<AuthService>();
        builder.Services.AddScoped<PlayerService>();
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
        _app.MapAuthEndpoints();
        _app.MapPlayerEndpoints();
        _app.MapRunEndpoints();
        _app.MapDailyChallengeEndpoints();

        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ArenaPulseDbContext>();
            await db.Database.EnsureCreatedAsync();
            await DatabaseSeeder.SeedAsync(db, CancellationToken.None);
        }

        await _app.StartAsync();
        Anonymous = CreateClient();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
            client.Dispose();

        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }

        await _connection.DisposeAsync();
    }

    public HttpClient CreateClient(string? token = null)
    {
        var client = new HttpClient { BaseAddress = new Uri(_app!.Urls.First()) };
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        _clients.Add(client);
        return client;
    }

    /// <summary>Registers through <see cref="AuthService"/> and returns a client signed in as that player.</summary>
    public async Task<TestUser> RegisterAsync(string email = "pilot@example.com", string username = "Pilot_01")
    {
        await using var scope = _app!.Services.CreateAsyncScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var result = await auth.RegisterAsync(new RegisterRequest(email, username, Password), CancellationToken.None);
        var session = result.Response ?? throw new InvalidOperationException($"Registration failed: {result.Status}");

        return new TestUser(session.UserId, session.Email, session.Token, CreateClient(session.Token));
    }

    public async Task<T> UseDbAsync<T>(Func<ArenaPulseDbContext, Task<T>> action)
    {
        await using var scope = _app!.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<ArenaPulseDbContext>());
    }

    public Task UseDbAsync(Func<ArenaPulseDbContext, Task> action) =>
        UseDbAsync(async db =>
        {
            await action(db);
            return 0;
        });

    public Task SetCoinsAsync(Guid userId, int coins) =>
        UseDbAsync(db => db.PlayerProfiles
            .Where(p => p.UserId == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.CoinBalance, coins)));

    /// <summary>A token for <paramref name="userId"/> that is valid, or wrong in exactly one way.</summary>
    public static string CreateToken(Guid userId, TokenFlaw flaw = TokenFlaw.None)
    {
        var now = DateTime.UtcNow;
        var expired = flaw == TokenFlaw.Expired;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Email, "pilot@example.com"),
            new(ClaimTypes.Name, "Pilot_01"),
        };
        if (flaw != TokenFlaw.NoSubject)
            claims.Add(new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()));

        SecurityKey key = flaw == TokenFlaw.WrongKey
            ? new SymmetricSecurityKey(Encoding.UTF8.GetBytes("a-different-signing-key-0123456789-xyz"))
            : Jwt.CreateSigningKey();

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = flaw == TokenFlaw.WrongIssuer ? "someone-else" : Jwt.Issuer,
            Audience = flaw == TokenFlaw.WrongAudience ? "someone-else" : Jwt.Audience,
            IssuedAt = expired ? now.AddHours(-2) : now,
            NotBefore = expired ? now.AddHours(-2) : now,
            Expires = expired ? now.AddHours(-1) : now.AddHours(1),
            Subject = new ClaimsIdentity(claims),
            SigningCredentials = flaw == TokenFlaw.Unsigned ? null : new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        });

        return flaw == TokenFlaw.WrongAlgorithm ? ResignWithHs512(token) : token;
    }

    // Same claims and the right key, but signed with HS512, which the API does not accept.
    // Raw HMAC, because the token library refuses a key this short for HS512.
    private static string ResignWithHs512(string token)
    {
        var parts = token.Split('.');
        var header = Base64UrlEncoder.Encode("""{"alg":"HS512","typ":"JWT"}""");
        var input = $"{header}.{parts[1]}";
        var signature = System.Security.Cryptography.HMACSHA512.HashData(
            Encoding.UTF8.GetBytes(Jwt.Key), Encoding.ASCII.GetBytes(input));

        return $"{input}.{Base64UrlEncoder.Encode(signature)}";
    }

    /// <summary>Swaps the subject inside a signed token, leaving the old signature in place.</summary>
    public static string Tamper(string token)
    {
        var parts = token.Split('.');
        var subject = new JsonWebTokenHandler().ReadJsonWebToken(token).Subject;
        var payload = Base64UrlEncoder.Decode(parts[1]).Replace(subject, Guid.NewGuid().ToString());

        return $"{parts[0]}.{Base64UrlEncoder.Encode(payload)}.{parts[2]}";
    }

    /// <summary>A JSON request body. A string is sent as it is, so tests can send malformed JSON.</summary>
    public static StringContent Json(object value) => new(
        value as string ?? JsonSerializer.Serialize(value, JsonSerializerOptions.Web),
        Encoding.UTF8,
        "application/json");

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }
}
