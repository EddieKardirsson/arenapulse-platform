using System.Security.Claims;
using ArenaPulse.Api.Common;
using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Data;
using ArenaPulse.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ArenaPulse.Tests;

public sealed class AuthServiceTests : IAsyncLifetime
{
    private const string Password = "correct-horse-battery";

    private static readonly JwtOptions Jwt = new()
    {
        Issuer = "ArenaPulse.Api",
        Audience = "ArenaPulse.Web",
        Key = "unit-test-signing-key-0123456789-abcdef",
        ExpiresInMinutes = 60,
    };

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private ArenaPulseDbContext _db = null!;
    private AuthService _auth = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ArenaPulseDbContext>().UseSqlite(_connection).Options;
        _db = new ArenaPulseDbContext(options);
        await _db.Database.EnsureCreatedAsync();
        await DatabaseSeeder.SeedAsync(_db, CancellationToken.None);
        _auth = new AuthService(_db, Jwt);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private Task<AuthResult> RegisterAsync(
        string email = "pilot@example.com", string username = "Pilot_01", string password = Password) =>
        _auth.RegisterAsync(new RegisterRequest(email, username, password), CancellationToken.None);

    private Task<AuthResult> LoginAsync(string email, string password) =>
        _auth.LoginAsync(new LoginRequest(email, password), CancellationToken.None);

    [Fact]
    public async Task Register_CreatesUserProfileAndEquippedStarters()
    {
        var result = await RegisterAsync(email: "  Pilot@Example.COM ", username: "  Pilot_01 ");

        Assert.Equal(AuthStatus.Success, result.Status);
        _db.ChangeTracker.Clear();

        var user = await _db.Users
            .Include(u => u.PlayerProfile!)
            .ThenInclude(p => p.PlayerUnlockables)
            .ThenInclude(pu => pu.Unlockable)
            .SingleAsync();

        Assert.Equal("pilot@example.com", user.Email);
        Assert.Equal("Pilot_01", user.Username);
        Assert.NotEqual(Password, user.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify(Password, user.PasswordHash));

        var profile = user.PlayerProfile!;
        Assert.Equal(0, profile.CoinBalance);
        Assert.Equal(0, profile.TotalRuns);
        Assert.Equal(0, profile.TotalKills);
        Assert.Equal(0, profile.BestSurvivalSeconds);

        var starter = Assert.Single(profile.PlayerUnlockables);
        Assert.Equal("weapon_pulse_blaster", starter.Unlockable.Code);
        Assert.True(starter.IsEquipped);
    }

    [Fact]
    public async Task Register_ReturnsJwtThatPassesApiValidation()
    {
        var response = (await RegisterAsync()).Response!;

        var validation = await new JsonWebTokenHandler()
            .ValidateTokenAsync(response.Token, Jwt.CreateValidationParameters());

        Assert.True(validation.IsValid, validation.Exception?.Message);
        var identity = validation.ClaimsIdentity;
        Assert.Equal(response.UserId.ToString(), identity.FindFirst(JwtRegisteredClaimNames.Sub)?.Value);
        Assert.Equal("pilot@example.com", identity.FindFirst(JwtRegisteredClaimNames.Email)?.Value);
        Assert.Equal("Pilot_01", identity.FindFirst(ClaimTypes.Name)?.Value);
        Assert.Equal("Pilot_01", identity.Name);
        Assert.True(response.ExpiresAtUtc > DateTime.UtcNow);
    }

    [Theory]
    [InlineData("PILOT@example.com", "someone_else", "email")]
    [InlineData("other@example.com", "pILOT_01", "username")]
    public async Task Register_DuplicateIgnoringCase_ReturnsConflict(string email, string username, string field)
    {
        await RegisterAsync();

        var result = await RegisterAsync(email, username);

        Assert.Equal(AuthStatus.Conflict, result.Status);
        Assert.Equal(field, Assert.Single(result.Errors).Key);
        Assert.Equal(1, await _db.Users.CountAsync());
        Assert.Equal(1, await _db.PlayerProfiles.CountAsync());
    }

    [Theory]
    [InlineData("", "Pilot_01", Password, "email")]
    [InlineData("not-an-email", "Pilot_01", Password, "email")]
    [InlineData("pilot@example.com", "ab", Password, "username")]
    [InlineData("pilot@example.com", "bad name!", Password, "username")]
    [InlineData("pilot@example.com", "Pilot_01", "short", "password")]
    public async Task Register_InvalidInput_ReturnsFieldError(string email, string username, string password, string field)
    {
        var result = await RegisterAsync(email, username, password);

        Assert.Equal(AuthStatus.ValidationFailed, result.Status);
        Assert.Equal(field, Assert.Single(result.Errors).Key);
        Assert.Equal(0, await _db.Users.CountAsync());
    }

    [Fact]
    public async Task Register_OverlongValues_AreRejected()
    {
        var result = await RegisterAsync(
            email: new string('a', 250) + "@example.com",
            username: new string('u', 51),
            password: new string('p', 73));

        Assert.Equal(AuthStatus.ValidationFailed, result.Status);
        Assert.Equal(["email", "password", "username"], result.Errors.Keys.Order());
    }

    [Fact]
    public async Task Register_NullFields_ReturnsValidationErrors()
    {
        var result = await RegisterAsync(null!, null!, null!);

        Assert.Equal(AuthStatus.ValidationFailed, result.Status);
        Assert.Equal(3, result.Errors.Count);
    }

    [Fact]
    public async Task Login_ValidCredentials_Succeeds()
    {
        var registered = (await RegisterAsync()).Response!;

        var result = await LoginAsync(" PILOT@example.com ", Password);

        Assert.Equal(AuthStatus.Success, result.Status);
        Assert.Equal(registered.UserId, result.Response!.UserId);
        Assert.NotEmpty(result.Response.Token);
    }

    [Theory]
    [InlineData("pilot@example.com", "wrong-password")]
    [InlineData("nobody@example.com", Password)]
    public async Task Login_BadCredentials_ReturnsUnauthorized(string email, string password)
    {
        await RegisterAsync();

        var result = await LoginAsync(email, password);

        Assert.Equal(AuthStatus.InvalidCredentials, result.Status);
        Assert.Null(result.Response);
    }

    [Fact]
    public async Task Login_MissingFields_ReturnsValidationErrors()
    {
        var result = await LoginAsync("", "");

        Assert.Equal(AuthStatus.ValidationFailed, result.Status);
        Assert.Equal(["email", "password"], result.Errors.Keys.Order());
    }
}
