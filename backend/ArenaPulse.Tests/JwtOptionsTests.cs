using ArenaPulse.Api.Common;
using Microsoft.IdentityModel.Tokens;

namespace ArenaPulse.Tests;

public sealed class JwtOptionsTests
{
    private static JwtOptions Options(
        string key = "unit-test-signing-key-0123456789-abcdef",
        string issuer = "ArenaPulse.Api",
        string audience = "ArenaPulse.Web",
        int minutes = 60) =>
        new() { Key = key, Issuer = issuer, Audience = audience, ExpiresInMinutes = minutes };

    [Fact]
    public void EnsureValid_AcceptsACompleteConfiguration() => Options().EnsureValid();

    [Fact]
    public void EnsureValid_CountsKeyBytes_NotCharacters()
    {
        // 16 characters, 32 bytes.
        Options(key: new string('é', 16)).EnsureValid();

        // 31 characters, 31 bytes.
        Assert.Throws<InvalidOperationException>(() => Options(key: new string('k', 31)).EnsureValid());
        Options(key: new string('k', 32)).EnsureValid();
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    public void EnsureValid_RejectsAMissingOrShortKey(string key) =>
        Assert.Throws<InvalidOperationException>(() => Options(key: key).EnsureValid());

    [Theory]
    [InlineData("", "ArenaPulse.Web")]
    [InlineData("  ", "ArenaPulse.Web")]
    [InlineData("ArenaPulse.Api", "")]
    [InlineData("ArenaPulse.Api", "  ")]
    public void EnsureValid_RejectsAMissingIssuerOrAudience(string issuer, string audience) =>
        Assert.Throws<InvalidOperationException>(() => Options(issuer: issuer, audience: audience).EnsureValid());

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void EnsureValid_RejectsANonPositiveLifetime(int minutes) =>
        Assert.Throws<InvalidOperationException>(() => Options(minutes: minutes).EnsureValid());

    [Fact]
    public void EnsureValid_AcceptsTheShortestLifetime() => Options(minutes: 1).EnsureValid();

    [Fact]
    public void ValidationParameters_CheckEveryPartOfTheToken()
    {
        var options = Options();

        var parameters = options.CreateValidationParameters();

        Assert.True(parameters.ValidateIssuer);
        Assert.True(parameters.ValidateAudience);
        Assert.True(parameters.ValidateIssuerSigningKey);
        Assert.True(parameters.ValidateLifetime);
        Assert.Equal(options.Issuer, parameters.ValidIssuer);
        Assert.Equal(options.Audience, parameters.ValidAudience);
        Assert.Equal([SecurityAlgorithms.HmacSha256], parameters.ValidAlgorithms);
        Assert.True(parameters.ClockSkew <= TimeSpan.FromMinutes(5));
    }
}
