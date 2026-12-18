using System.Net;
using System.Text.Json;

namespace ArenaPulse.Tests;

/// <summary>Armory routes over HTTP: how service outcomes become status codes and JSON.</summary>
public sealed class ArmoryEndpointTests : IAsyncLifetime
{
    private const string Blaster = "weapon_pulse_blaster";
    private const string Lance = "weapon_arc_lance";
    private const string Magnet = "perk_magnet_core";

    private TestApiHost _host = null!;
    private TestUser _pilot = null!;

    public async Task InitializeAsync()
    {
        _host = await TestApiHost.StartAsync();
        _pilot = await _host.RegisterAsync();
    }

    public Task DisposeAsync() => _host.DisposeAsync().AsTask();

    private Task<HttpResponseMessage> UnlockAsync(string code) =>
        _pilot.Client.PostAsync("/api/armory/unlock", TestApiHost.Json(new { code }));

    private Task<HttpResponseMessage> EquipAsync(string code, bool equip = true) =>
        _pilot.Client.PutAsync("/api/armory/equip", TestApiHost.Json(new { code, equip }));

    private static JsonElement Item(JsonElement armory, string code) =>
        armory.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("code").GetString() == code);

    private async Task<JsonElement> ProfileAsync() =>
        await TestApiHost.ReadAsync(await _pilot.Client.GetAsync("/api/profile"));

    private static async Task<string?> TitleAsync(HttpResponseMessage response) =>
        (await TestApiHost.ReadAsync(response)).GetProperty("title").GetString();

    [Fact]
    public async Task GetArmory_ListsTheCatalogWithTheStarterEquipped()
    {
        var response = await _pilot.Client.GetAsync("/api/armory");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var armory = await TestApiHost.ReadAsync(response);
        Assert.Equal(0, armory.GetProperty("coinBalance").GetInt32());
        Assert.Equal(5, armory.GetProperty("items").GetArrayLength());
        var starter = Item(armory, Blaster);
        Assert.True(starter.GetProperty("isUnlocked").GetBoolean());
        Assert.True(starter.GetProperty("isEquipped").GetBoolean());
        Assert.True(starter.GetProperty("isDefaultUnlocked").GetBoolean());
        Assert.False(Item(armory, Lance).GetProperty("isUnlocked").GetBoolean());
        Assert.Equal(250, Item(armory, Lance).GetProperty("coinCost").GetInt32());
    }

    [Fact]
    public async Task Unlock_ChargesTheCostAndReturnsTheArmory()
    {
        await _host.SetCoinsAsync(_pilot.UserId, 300);

        var response = await UnlockAsync(Lance);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var armory = await TestApiHost.ReadAsync(response);
        Assert.Equal(50, armory.GetProperty("coinBalance").GetInt32());
        Assert.True(Item(armory, Lance).GetProperty("isUnlocked").GetBoolean());
        Assert.False(Item(armory, Lance).GetProperty("isEquipped").GetBoolean());
        Assert.Equal(50, (await ProfileAsync()).GetProperty("coinBalance").GetInt32());
    }

    [Fact]
    public async Task Unlock_AlreadyOwned_Returns409WithoutCharging()
    {
        await _host.SetCoinsAsync(_pilot.UserId, 300);
        await UnlockAsync(Lance);

        var again = await UnlockAsync(Lance);
        var starter = await UnlockAsync(Blaster);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("Item already unlocked", await TitleAsync(again));
        Assert.Equal(HttpStatusCode.Conflict, starter.StatusCode);
        Assert.Equal(50, (await ProfileAsync()).GetProperty("coinBalance").GetInt32());
    }

    [Fact]
    public async Task Unlock_WithTooFewCoins_Returns400AndChangesNothing()
    {
        await _host.SetCoinsAsync(_pilot.UserId, 249);

        var response = await UnlockAsync(Lance);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Insufficient coins", await TitleAsync(response));
        Assert.Equal(249, (await ProfileAsync()).GetProperty("coinBalance").GetInt32());
        var armory = await TestApiHost.ReadAsync(await _pilot.Client.GetAsync("/api/armory"));
        Assert.False(Item(armory, Lance).GetProperty("isUnlocked").GetBoolean());
    }

    [Theory]
    [InlineData("""{"code":"weapon_nope"}""")]
    [InlineData("""{"code":""}""")]
    [InlineData("""{"code":null}""")]
    [InlineData("{}")]
    public async Task UnlockAndEquip_UnknownItem_Return404(string body)
    {
        var unlock = await _pilot.Client.PostAsync("/api/armory/unlock", TestApiHost.Json(body));
        var equip = await _pilot.Client.PutAsync("/api/armory/equip", TestApiHost.Json(body));

        Assert.Equal(HttpStatusCode.NotFound, unlock.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, equip.StatusCode);
        Assert.Equal("Item not found", await TitleAsync(unlock));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    public async Task UnlockAndEquip_UnreadableBody_Return400(string body)
    {
        var unlock = await _pilot.Client.PostAsync("/api/armory/unlock", TestApiHost.Json(body));
        var equip = await _pilot.Client.PutAsync("/api/armory/equip", TestApiHost.Json(body));

        Assert.Equal(HttpStatusCode.BadRequest, unlock.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, equip.StatusCode);
    }

    [Fact]
    public async Task Equip_AnUnlockedWeapon_ReplacesTheLoadoutWeapon()
    {
        await _host.SetCoinsAsync(_pilot.UserId, 250);
        await UnlockAsync(Lance);

        var response = await EquipAsync(Lance);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var armory = await TestApiHost.ReadAsync(response);
        Assert.True(Item(armory, Lance).GetProperty("isEquipped").GetBoolean());
        Assert.False(Item(armory, Blaster).GetProperty("isEquipped").GetBoolean());
        Assert.Equal(Lance, (await ProfileAsync()).GetProperty("equippedWeaponCode").GetString());
    }

    [Fact]
    public async Task Equip_APerk_AppearsInTheProfileUntilUnequipped()
    {
        await _host.SetCoinsAsync(_pilot.UserId, 150);
        await UnlockAsync(Magnet);

        Assert.Equal(HttpStatusCode.OK, (await EquipAsync(Magnet)).StatusCode);
        var equipped = (await ProfileAsync()).GetProperty("equippedPerkCodes");
        Assert.Equal([Magnet], equipped.EnumerateArray().Select(c => c.GetString()));

        Assert.Equal(HttpStatusCode.OK, (await EquipAsync(Magnet, equip: false)).StatusCode);
        Assert.Equal(0, (await ProfileAsync()).GetProperty("equippedPerkCodes").GetArrayLength());
    }

    [Theory]
    [InlineData(Lance)]
    [InlineData(Magnet)]
    public async Task Equip_AnItemThatIsNotUnlocked_Returns400(string code)
    {
        var response = await EquipAsync(code);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Item not unlocked", await TitleAsync(response));
        Assert.Equal(Blaster, (await ProfileAsync()).GetProperty("equippedWeaponCode").GetString());
    }

    [Fact]
    public async Task Equip_UnequippingTheWeapon_Returns400()
    {
        var response = await EquipAsync(Blaster, equip: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("A primary weapon must remain equipped", await TitleAsync(response));
        Assert.Equal(Blaster, (await ProfileAsync()).GetProperty("equippedWeaponCode").GetString());
    }
}
