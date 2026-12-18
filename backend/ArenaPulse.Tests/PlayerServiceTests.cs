using System.Security.Claims;
using ArenaPulse.Api.Common;
using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Data;
using ArenaPulse.Api.Data.Entities;
using ArenaPulse.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ArenaPulse.Tests;

public sealed class PlayerServiceTests : IAsyncLifetime
{
    private const string Blaster = "weapon_pulse_blaster";
    private const string Lance = "weapon_arc_lance";
    private const string Magnet = "perk_magnet_core";
    private const string Coil = "perk_overclock_coil";
    private const string ThirdPerk = "perk_test_third";

    private static readonly JwtOptions Jwt = new()
    {
        Issuer = "ArenaPulse.Api",
        Audience = "ArenaPulse.Web",
        Key = "unit-test-signing-key-0123456789-abcdef",
        ExpiresInMinutes = 60,
    };

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private ArenaPulseDbContext _db = null!;
    private PlayerService _players = null!;
    private Guid _userId;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ArenaPulseDbContext>().UseSqlite(_connection).Options;
        _db = new ArenaPulseDbContext(options);
        await _db.Database.EnsureCreatedAsync();
        await DatabaseSeeder.SeedAsync(_db, CancellationToken.None);

        var registered = await new AuthService(_db, Jwt).RegisterAsync(
            new RegisterRequest("pilot@example.com", "Pilot_01", "correct-horse-battery"), CancellationToken.None);
        _userId = registered.Response!.UserId;
        _db.ChangeTracker.Clear();

        _players = new PlayerService(_db);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private Task<int> SetCoinsAsync(int coins) =>
        _db.PlayerProfiles.ExecuteUpdateAsync(s => s.SetProperty(p => p.CoinBalance, coins));

    private async Task<ProfileResponse> ProfileAsync() =>
        (await _players.GetProfileAsync(_userId, CancellationToken.None)).Value!;

    private async Task<ArmoryResponse> ArmoryAsync() =>
        (await _players.GetArmoryAsync(_userId, CancellationToken.None)).Value!;

    private Task<PlayerResult<ArmoryResponse>> UnlockAsync(string code) =>
        _players.UnlockItemAsync(_userId, new UnlockItemRequest(code), CancellationToken.None);

    private Task<PlayerResult<ArmoryResponse>> EquipAsync(string code, bool equip = true) =>
        _players.EquipItemAsync(_userId, new EquipItemRequest(code, equip), CancellationToken.None);

    private static ArmoryItemDto Item(ArmoryResponse armory, string code) =>
        armory.Items.Single(i => i.Code == code);

    [Fact]
    public async Task GetProfile_ReturnsStarterLoadout()
    {
        var profile = await ProfileAsync();

        Assert.Equal(_userId, profile.UserId);
        Assert.Equal("Pilot_01", profile.Username);
        Assert.Equal("pilot@example.com", profile.Email);
        Assert.Equal(0, profile.CoinBalance);
        Assert.Equal(0, profile.TotalRuns);
        Assert.Equal(Blaster, profile.EquippedWeaponCode);
        Assert.Empty(profile.EquippedPerkCodes);
    }

    [Fact]
    public async Task GetArmory_ListsWeaponsThenPerksByCost_WithStarterEquipped()
    {
        var armory = await ArmoryAsync();

        Assert.Equal(
            [Blaster, Lance, "weapon_nova_orb", Magnet, Coil],
            armory.Items.Select(i => i.Code));

        var starter = Item(armory, Blaster);
        Assert.True(starter.IsUnlocked);
        Assert.True(starter.IsEquipped);
        Assert.NotNull(starter.UnlockedAt);

        Assert.All(armory.Items.Where(i => i.Code != Blaster), i =>
        {
            Assert.False(i.IsUnlocked);
            Assert.False(i.IsEquipped);
            Assert.Null(i.UnlockedAt);
        });
    }

    [Fact]
    public async Task UnknownUser_ReturnsPlayerNotFound()
    {
        var stranger = Guid.NewGuid();
        var ct = CancellationToken.None;

        Assert.Equal(PlayerStatus.PlayerNotFound, (await _players.GetProfileAsync(stranger, ct)).Status);
        Assert.Equal(PlayerStatus.PlayerNotFound, (await _players.GetArmoryAsync(stranger, ct)).Status);
        Assert.Equal(
            PlayerStatus.PlayerNotFound,
            (await _players.UnlockItemAsync(stranger, new UnlockItemRequest(Lance), ct)).Status);
        Assert.Equal(
            PlayerStatus.PlayerNotFound,
            (await _players.EquipItemAsync(stranger, new EquipItemRequest(Blaster, true), ct)).Status);
    }

    [Theory]
    [InlineData(300, 50)]
    [InlineData(250, 0)]
    public async Task Unlock_DeductsCostAndAddsUnequippedItem(int coins, int remaining)
    {
        await SetCoinsAsync(coins);
        var before = (await ProfileAsync()).UpdatedAt;

        var result = await UnlockAsync(Lance);

        Assert.Equal(PlayerStatus.Success, result.Status);
        Assert.Equal(remaining, result.Value!.CoinBalance);
        var lance = Item(result.Value, Lance);
        Assert.True(lance.IsUnlocked);
        Assert.False(lance.IsEquipped);
        Assert.NotNull(lance.UnlockedAt);
        Assert.True((await ProfileAsync()).UpdatedAt > before);
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(0)]
    public async Task Unlock_AlreadyOwned_ReturnsConflictWithoutCharging(int coins)
    {
        await SetCoinsAsync(coins);

        var result = await UnlockAsync(Blaster);

        Assert.Equal(PlayerStatus.AlreadyOwned, result.Status);
        Assert.Equal(coins, (await ArmoryAsync()).CoinBalance);
        Assert.Equal(1, await _db.PlayerUnlockables.CountAsync());
    }

    [Fact]
    public async Task Unlock_InsufficientCoins_ChangesNothing()
    {
        await SetCoinsAsync(249);
        var before = (await ProfileAsync()).UpdatedAt;

        var result = await UnlockAsync(Lance);

        Assert.Equal(PlayerStatus.Rejected, result.Status);
        Assert.Equal("Insufficient coins", result.Error);
        var profile = await ProfileAsync();
        Assert.Equal(249, profile.CoinBalance);
        Assert.Equal(before, profile.UpdatedAt);
        Assert.False(Item(await ArmoryAsync(), Lance).IsUnlocked);
    }

    [Theory]
    [InlineData("weapon_nope")]
    [InlineData("")]
    [InlineData(null)]
    public async Task UnknownCode_ReturnsItemNotFound(string? code)
    {
        Assert.Equal(PlayerStatus.ItemNotFound, (await UnlockAsync(code!)).Status);
        Assert.Equal(PlayerStatus.ItemNotFound, (await EquipAsync(code!)).Status);
    }

    [Fact]
    public async Task Equip_Weapon_ReplacesTheEquippedOne()
    {
        await SetCoinsAsync(250);
        await UnlockAsync(Lance);

        var result = await EquipAsync(Lance);

        Assert.Equal(PlayerStatus.Success, result.Status);
        Assert.True(Item(result.Value!, Lance).IsEquipped);
        Assert.False(Item(result.Value!, Blaster).IsEquipped);
        Assert.Equal(Lance, (await ProfileAsync()).EquippedWeaponCode);
    }

    [Fact]
    public async Task Equip_UnequippingWeapon_IsRejected()
    {
        var result = await EquipAsync(Blaster, equip: false);

        Assert.Equal(PlayerStatus.Rejected, result.Status);
        Assert.Equal("A primary weapon must remain equipped", result.Error);
        Assert.Equal(Blaster, (await ProfileAsync()).EquippedWeaponCode);
    }

    [Fact]
    public async Task Equip_Perks_AreCappedAtTwo()
    {
        // The seeded catalog has only two perks, so the cap needs a third one.
        _db.Unlockables.Add(new Unlockable
        {
            Code = ThirdPerk, Name = "Test Perk", Category = "Perk", Description = "Test only.", CoinCost = 10,
        });
        await _db.SaveChangesAsync();
        await SetCoinsAsync(1000);
        foreach (var code in new[] { Magnet, Coil, ThirdPerk })
            await UnlockAsync(code);

        await EquipAsync(Magnet);
        await EquipAsync(Coil);
        var rejected = await EquipAsync(ThirdPerk);

        Assert.Equal(PlayerStatus.Rejected, rejected.Status);
        Assert.Equal("Maximum of 2 perks can be equipped", rejected.Error);
        Assert.Equal([Magnet, Coil], (await ProfileAsync()).EquippedPerkCodes);

        // Re-equipping an equipped perk is not a third slot.
        Assert.Equal(PlayerStatus.Success, (await EquipAsync(Coil)).Status);

        Assert.Equal(PlayerStatus.Success, (await EquipAsync(Magnet, equip: false)).Status);
        Assert.Equal(PlayerStatus.Success, (await EquipAsync(ThirdPerk)).Status);
        var profile = await ProfileAsync();
        Assert.Equal([Coil, ThirdPerk], profile.EquippedPerkCodes);
        Assert.Equal(Blaster, profile.EquippedWeaponCode);
    }

    [Theory]
    [InlineData(Lance)]
    [InlineData(Magnet)]
    public async Task Equip_UnownedItem_IsRejected(string code)
    {
        var result = await EquipAsync(code);

        Assert.Equal(PlayerStatus.Rejected, result.Status);
        Assert.Equal("Item not unlocked", result.Error);
        var profile = await ProfileAsync();
        Assert.Equal(Blaster, profile.EquippedWeaponCode);
        Assert.Empty(profile.EquippedPerkCodes);
    }

    [Fact]
    public async Task Unlock_Perk_ChargesItsCostWithoutEquippingIt()
    {
        await SetCoinsAsync(150);

        var result = await UnlockAsync(Magnet);

        Assert.Equal(PlayerStatus.Success, result.Status);
        Assert.Equal(0, result.Value!.CoinBalance);
        Assert.True(Item(result.Value, Magnet).IsUnlocked);
        Assert.False(Item(result.Value, Magnet).IsEquipped);
        var profile = await ProfileAsync();
        Assert.Empty(profile.EquippedPerkCodes);
        Assert.Equal(Blaster, profile.EquippedWeaponCode);
    }

    [Fact]
    public async Task Unlock_AtExactlyTheCost_LeavesZeroCoins()
    {
        await SetCoinsAsync(500);

        var result = await UnlockAsync("weapon_nova_orb");

        Assert.Equal(PlayerStatus.Success, result.Status);
        Assert.Equal(0, result.Value!.CoinBalance);
        Assert.True(Item(result.Value, "weapon_nova_orb").IsUnlocked);
    }

    [Fact]
    public async Task Unlock_OneCoinShort_ChangesNothing()
    {
        await SetCoinsAsync(499);

        var result = await UnlockAsync("weapon_nova_orb");

        Assert.Equal(PlayerStatus.Rejected, result.Status);
        Assert.Equal(499, (await ArmoryAsync()).CoinBalance);
        Assert.Equal(1, await _db.PlayerUnlockables.CountAsync());
    }

    [Fact]
    public async Task Unlock_Weapon_DoesNotChangeTheEquippedLoadout()
    {
        await SetCoinsAsync(250);

        await UnlockAsync(Lance);

        Assert.Equal(Blaster, (await ProfileAsync()).EquippedWeaponCode);
    }

    [Fact]
    public async Task Equip_Perks_CanBeEquippedAndUnequippedWithoutTouchingTheWeapon()
    {
        await SetCoinsAsync(450);
        await UnlockAsync(Magnet);
        await UnlockAsync(Coil);

        await EquipAsync(Magnet);
        Assert.Equal([Magnet], (await ProfileAsync()).EquippedPerkCodes);

        await EquipAsync(Coil);
        Assert.Equal([Magnet, Coil], (await ProfileAsync()).EquippedPerkCodes);

        Assert.Equal(PlayerStatus.Success, (await EquipAsync(Magnet, equip: false)).Status);
        Assert.Equal([Coil], (await ProfileAsync()).EquippedPerkCodes);

        // Unequipping a perk that is owned but not equipped is harmless.
        Assert.Equal(PlayerStatus.Success, (await EquipAsync(Magnet, equip: false)).Status);
        Assert.Equal(PlayerStatus.Success, (await EquipAsync(Coil, equip: false)).Status);

        var profile = await ProfileAsync();
        Assert.Empty(profile.EquippedPerkCodes);
        Assert.Equal(Blaster, profile.EquippedWeaponCode);
    }

    [Fact]
    public async Task Equip_Weapon_CanSwitchBackToTheStarter_AndIsIdempotent()
    {
        await SetCoinsAsync(250);
        await UnlockAsync(Lance);
        await EquipAsync(Lance);

        var back = await EquipAsync(Blaster);
        var again = await EquipAsync(Blaster);

        Assert.Equal(PlayerStatus.Success, back.Status);
        Assert.Equal(PlayerStatus.Success, again.Status);
        var equipped = again.Value!.Items.Where(i => i.IsEquipped).Select(i => i.Code);
        Assert.Equal([Blaster], equipped);
        Assert.True(Item(again.Value, Lance).IsUnlocked);
    }

    [Fact]
    public async Task Equip_UnequippingAPerkThatIsNotOwned_IsRejected()
    {
        var result = await EquipAsync(Magnet, equip: false);

        Assert.Equal(PlayerStatus.Rejected, result.Status);
        Assert.Equal("Item not unlocked", result.Error);
    }

    [Fact]
    public async Task Players_DoNotAffectEachOthersCoinsOrLoadouts()
    {
        await SetCoinsAsync(250);
        var other = (await new AuthService(_db, Jwt).RegisterAsync(
            new RegisterRequest("other@example.com", "Other_02", "correct-horse-battery"),
            CancellationToken.None)).Response!.UserId;
        _db.ChangeTracker.Clear();

        await UnlockAsync(Lance);
        await EquipAsync(Lance);
        var theirs = (await _players.GetArmoryAsync(other, CancellationToken.None)).Value!;
        var theirTry = await _players.UnlockItemAsync(other, new UnlockItemRequest(Lance), CancellationToken.None);

        Assert.False(Item(theirs, Lance).IsUnlocked);
        Assert.True(Item(theirs, Blaster).IsEquipped);
        Assert.Equal(0, theirs.CoinBalance);
        Assert.Equal(PlayerStatus.Rejected, theirTry.Status);
        var mine = await ProfileAsync();
        Assert.Equal(Lance, mine.EquippedWeaponCode);
        Assert.Equal(0, mine.CoinBalance);
    }

    [Theory]
    [InlineData(JwtRegisteredClaimNames.Sub)]
    [InlineData(ClaimTypes.NameIdentifier)]
    public void TryGetUserId_ReadsEitherClaim(string claimType)
    {
        var id = Guid.NewGuid();
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(claimType, id.ToString())]));

        Assert.True(principal.TryGetUserId(out var userId));
        Assert.Equal(id, userId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void TryGetUserId_MissingOrInvalid_ReturnsFalse(string? sub)
    {
        Claim[] claims = sub is null ? [] : [new Claim(JwtRegisteredClaimNames.Sub, sub)];

        Assert.False(new ClaimsPrincipal(new ClaimsIdentity(claims)).TryGetUserId(out _));
    }
}
