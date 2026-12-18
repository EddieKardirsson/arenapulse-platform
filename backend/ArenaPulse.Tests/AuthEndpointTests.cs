using System.Net;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ArenaPulse.Tests;

/// <summary>Register and login over HTTP: status codes, JSON shapes and the token they issue.</summary>
public sealed class AuthEndpointTests : IAsyncLifetime
{
    private TestApiHost _host = null!;

    public async Task InitializeAsync() => _host = await TestApiHost.StartAsync();

    public Task DisposeAsync() => _host.DisposeAsync().AsTask();

    private Task<HttpResponseMessage> RegisterAsync(
        string email = "pilot@example.com", string username = "Pilot_01", string password = TestApiHost.Password) =>
        _host.Anonymous.PostAsync("/api/auth/register", TestApiHost.Json(new { email, username, password }));

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _host.Anonymous.PostAsync("/api/auth/login", TestApiHost.Json(new { email, password }));

    private static string[] ErrorFields(JsonElement problem) =>
        problem.GetProperty("errors").EnumerateObject().Select(e => e.Name).Order().ToArray();

    [Fact]
    public async Task Register_ReturnsTheNewSession()
    {
        var response = await RegisterAsync(" Pilot@Example.COM ", " Pilot_01 ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await TestApiHost.ReadAsync(response);
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("token").GetString()));
        Assert.NotEqual(Guid.Empty, json.GetProperty("userId").GetGuid());
        Assert.Equal("pilot@example.com", json.GetProperty("email").GetString());
        Assert.Equal("Pilot_01", json.GetProperty("username").GetString());
        Assert.True(json.GetProperty("expiresAtUtc").GetDateTime() > DateTime.UtcNow);
        Assert.False(json.TryGetProperty("passwordHash", out _));
        Assert.False(json.TryGetProperty("password", out _));
    }

    [Fact]
    public async Task Register_IssuesAJwtWithTheConfiguredClaimsAndLifetime()
    {
        var json = await TestApiHost.ReadAsync(await RegisterAsync());

        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(json.GetProperty("token").GetString());

        Assert.Equal(TestApiHost.Jwt.Issuer, jwt.Issuer);
        Assert.Equal(TestApiHost.Jwt.Audience, Assert.Single(jwt.Audiences));
        Assert.Equal(json.GetProperty("userId").GetString(), jwt.Subject);
        Assert.Equal("HS256", jwt.Alg);
        Assert.Equal(jwt.IssuedAt, jwt.ValidFrom);
        Assert.Equal(TimeSpan.FromMinutes(TestApiHost.Jwt.ExpiresInMinutes), jwt.ValidTo - jwt.IssuedAt);
        Assert.InRange(
            (json.GetProperty("expiresAtUtc").GetDateTime().ToUniversalTime() - jwt.ValidTo).TotalSeconds, -1, 1);
    }

    [Fact]
    public async Task Register_ThenTheToken_OpensAStarterProfile()
    {
        var json = await TestApiHost.ReadAsync(await RegisterAsync());
        using var client = _host.CreateClient(json.GetProperty("token").GetString());

        var profile = await client.GetAsync("/api/profile");

        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        var body = await TestApiHost.ReadAsync(profile);
        Assert.Equal("Pilot_01", body.GetProperty("username").GetString());
        Assert.Equal(0, body.GetProperty("coinBalance").GetInt32());
        Assert.Equal("weapon_pulse_blaster", body.GetProperty("equippedWeaponCode").GetString());
        Assert.Equal(0, body.GetProperty("equippedPerkCodes").GetArrayLength());
    }

    [Theory]
    [InlineData("PILOT@EXAMPLE.COM", "someone_else", "email")]
    [InlineData("other@example.com", "pilot_01", "username")]
    public async Task Register_Duplicate_Returns409NamingTheField(string email, string username, string field)
    {
        await RegisterAsync();

        var response = await RegisterAsync(email, username);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await TestApiHost.ReadAsync(response);
        Assert.Equal("Account already exists.", problem.GetProperty("title").GetString());
        Assert.Equal(409, problem.GetProperty("status").GetInt32());
        Assert.Equal([field], ErrorFields(problem));
    }

    [Fact]
    public async Task Register_DuplicateEmailAndUsername_ReportsBoth()
    {
        await RegisterAsync();

        var response = await RegisterAsync("PILOT@example.com", "PILOT_01");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(["email", "username"], ErrorFields(await TestApiHost.ReadAsync(response)));
    }

    [Theory]
    [InlineData("""{"email":"not-an-email","username":"ab","password":"short"}""", "email,password,username")]
    [InlineData("{}", "email,password,username")]
    [InlineData("""{"email":"a@b.co","username":"Pilot_01"}""", "password")]
    [InlineData("""{"email":"a@b.co","username":"Pilot_01","password":null}""", "password")]
    public async Task Register_InvalidInput_Returns400NamingTheFields(string body, string fields)
    {
        var response = await _host.Anonymous.PostAsync("/api/auth/register", TestApiHost.Json(body));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(fields.Split(','), ErrorFields(await TestApiHost.ReadAsync(response)));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    public async Task Register_UnreadableBody_Returns400(string body)
    {
        var response = await _host.Anonymous.PostAsync("/api/auth/register", TestApiHost.Json(body));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("pilot@example.com")]
    [InlineData("  PILOT@Example.com ")]
    public async Task Login_ReturnsASessionForTheSameAccount(string email)
    {
        var registered = await TestApiHost.ReadAsync(await RegisterAsync());

        var response = await LoginAsync(email, TestApiHost.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await TestApiHost.ReadAsync(response);
        Assert.Equal(registered.GetProperty("userId").GetGuid(), json.GetProperty("userId").GetGuid());
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("token").GetString()));
    }

    [Fact]
    public async Task Login_WrongPasswordAndUnknownEmail_AreAnsweredAlike()
    {
        await RegisterAsync();

        var wrongPassword = await LoginAsync("pilot@example.com", "wrong-password");
        var unknownEmail = await LoginAsync("nobody@example.com", TestApiHost.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        var first = await TestApiHost.ReadAsync(wrongPassword);
        var second = await TestApiHost.ReadAsync(unknownEmail);
        Assert.Equal("Invalid email or password.", first.GetProperty("title").GetString());
        Assert.Equal(first.GetProperty("title").GetString(), second.GetProperty("title").GetString());
        Assert.False(first.TryGetProperty("token", out _));
    }

    [Theory]
    [InlineData("""{"email":"","password":""}""", "email,password")]
    [InlineData("{}", "email,password")]
    [InlineData("""{"email":"pilot@example.com"}""", "password")]
    public async Task Login_MissingFields_Returns400NamingTheFields(string body, string fields)
    {
        var response = await _host.Anonymous.PostAsync("/api/auth/login", TestApiHost.Json(body));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(fields.Split(','), ErrorFields(await TestApiHost.ReadAsync(response)));
    }

    [Fact]
    public async Task Login_UnreadableBody_Returns400()
    {
        var response = await _host.Anonymous.PostAsync("/api/auth/login", TestApiHost.Json("not json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
