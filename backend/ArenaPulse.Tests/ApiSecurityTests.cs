using System.Net;

namespace ArenaPulse.Tests;

/// <summary>Which routes need a token, and which tokens the API turns away.</summary>
public sealed class ApiSecurityTests : IAsyncLifetime
{
    private static readonly (string Method, string Path, string? Body)[] ProtectedRoutes =
    [
        ("GET", "/api/profile", null),
        ("GET", "/api/armory", null),
        ("POST", "/api/armory/unlock", """{"code":"weapon_arc_lance"}"""),
        ("PUT", "/api/armory/equip", """{"code":"weapon_pulse_blaster","equip":true}"""),
        ("POST", "/api/runs/start", "{}"),
        ("POST", "/api/runs/complete", $$"""{"runSessionId":"{{Guid.NewGuid()}}","weaponUsedCode":"weapon_pulse_blaster"}"""),
    ];

    private TestApiHost _host = null!;
    private TestUser _pilot = null!;

    public async Task InitializeAsync()
    {
        _host = await TestApiHost.StartAsync();
        _pilot = await _host.RegisterAsync();
    }

    public Task DisposeAsync() => _host.DisposeAsync().AsTask();

    private async Task<HttpResponseMessage> SendAsync(string method, string path, string? body, string? authorization)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (body is not null)
            request.Content = TestApiHost.Json(body);
        if (authorization is not null)
            request.Headers.TryAddWithoutValidation("Authorization", authorization);

        return await _host.Anonymous.SendAsync(request);
    }

    private string Bearer(TokenFlaw flaw) => $"Bearer {TestApiHost.CreateToken(_pilot.UserId, flaw)}";

    private async Task AssertEveryProtectedRouteReturnsAsync(HttpStatusCode expected, string? authorization)
    {
        foreach (var (method, path, body) in ProtectedRoutes)
        {
            using var response = await SendAsync(method, path, body, authorization);
            Assert.True(
                response.StatusCode == expected,
                $"{method} {path} returned {(int)response.StatusCode}, expected {(int)expected}.");
        }
    }

    [Fact]
    public async Task ProtectedRoutes_WithoutAToken_Return401() =>
        await AssertEveryProtectedRouteReturnsAsync(HttpStatusCode.Unauthorized, null);

    [Theory]
    [InlineData("Bearer")]
    [InlineData("Bearer not-a-jwt")]
    [InlineData("Bearer a.b.c")]
    [InlineData("Basic dXNlcjpwYXNz")]
    [InlineData("Token abc")]
    public async Task ProtectedRoutes_WithAMalformedCredential_Return401(string authorization) =>
        await AssertEveryProtectedRouteReturnsAsync(HttpStatusCode.Unauthorized, authorization);

    [Theory]
    [InlineData(TokenFlaw.Expired)]
    [InlineData(TokenFlaw.WrongKey)]
    [InlineData(TokenFlaw.WrongIssuer)]
    [InlineData(TokenFlaw.WrongAudience)]
    [InlineData(TokenFlaw.WrongAlgorithm)]
    [InlineData(TokenFlaw.Unsigned)]
    [InlineData(TokenFlaw.NoSubject)]
    public async Task ProtectedRoutes_WithAFlawedToken_Return401(TokenFlaw flaw) =>
        await AssertEveryProtectedRouteReturnsAsync(HttpStatusCode.Unauthorized, Bearer(flaw));

    [Fact]
    public async Task ProtectedRoutes_WithATamperedToken_Return401() =>
        await AssertEveryProtectedRouteReturnsAsync(
            HttpStatusCode.Unauthorized, $"Bearer {TestApiHost.Tamper(TestApiHost.CreateToken(_pilot.UserId))}");

    [Fact]
    public async Task ProtectedRoutes_ForAnAccountThatNoLongerExists_Return401() =>
        await AssertEveryProtectedRouteReturnsAsync(
            HttpStatusCode.Unauthorized, $"Bearer {TestApiHost.CreateToken(Guid.NewGuid())}");

    [Fact]
    public async Task ProtectedRoutes_WithAValidToken_AreNotRefused()
    {
        foreach (var (method, path, body) in ProtectedRoutes)
        {
            using var response = await SendAsync(method, path, body, Bearer(TokenFlaw.None));
            Assert.True(
                response.StatusCode != HttpStatusCode.Unauthorized,
                $"{method} {path} refused a valid token.");
        }

        var profile = await _pilot.Client.GetAsync("/api/profile");
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        Assert.Equal(_pilot.UserId, (await TestApiHost.ReadAsync(profile)).GetProperty("userId").GetGuid());
    }

    [Fact]
    public async Task ExpiredToken_IsAnsweredWithABearerChallenge()
    {
        using var response = await SendAsync("GET", "/api/profile", null, Bearer(TokenFlaw.Expired));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var challenge = Assert.Single(response.Headers.WwwAuthenticate);
        Assert.Equal("Bearer", challenge.Scheme);
        Assert.Contains("invalid_token", challenge.Parameter);
    }

    [Theory]
    [InlineData("/api/daily-challenge")]
    [InlineData("/api/leaderboard")]
    [InlineData("/api/leaderboard?mode=daily")]
    public async Task PublicRoutes_NeedNoToken(string path)
    {
        using var response = await SendAsync("GET", path, null, null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("Bearer not-a-jwt")]
    [InlineData("Basic dXNlcjpwYXNz")]
    public async Task PublicRoutes_IgnoreABadCredential(string authorization)
    {
        foreach (var path in new[] { "/api/daily-challenge", "/api/leaderboard" })
        {
            using var response = await SendAsync("GET", path, null, authorization);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"GET {path} returned {(int)response.StatusCode}.");
        }
    }

    [Theory]
    [InlineData("/api/auth/register", """{"email":"new@example.com","username":"New_01","password":"correct-horse-battery"}""", HttpStatusCode.Created)]
    [InlineData("/api/auth/login", """{"email":"pilot@example.com","password":"correct-horse-battery"}""", HttpStatusCode.OK)]
    public async Task AuthRoutes_NeedNoToken(string path, string body, HttpStatusCode expected)
    {
        using var response = await SendAsync("POST", path, body, null);

        Assert.Equal(expected, response.StatusCode);
    }
}
