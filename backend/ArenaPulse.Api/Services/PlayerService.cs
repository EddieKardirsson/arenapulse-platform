using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Data;
using ArenaPulse.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArenaPulse.Api.Services;

public enum PlayerStatus
{
    Success,
    PlayerNotFound,
    ItemNotFound,
    AlreadyOwned,
    Rejected,
}

public sealed record PlayerResult<T>(PlayerStatus Status, T? Value, string? Error)
    where T : class
{
    public static PlayerResult<T> Success(T value) => new(PlayerStatus.Success, value, null);
    public static PlayerResult<T> Fail(PlayerStatus status, string error) => new(status, null, error);
}

public sealed class PlayerService(ArenaPulseDbContext db)
{
    private const string WeaponCategory = "Weapon";
    private const string PerkCategory = "Perk";
    private const int MaxEquippedPerks = 2;

    private const string PlayerNotFoundMessage = "Player not found";
    private const string ItemNotFoundMessage = "Item not found";

    public async Task<PlayerResult<ProfileResponse>> GetProfileAsync(Guid userId, CancellationToken ct)
    {
        var profile = await db.PlayerProfiles
            .AsNoTracking()
            .Include(p => p.User)
            .Include(p => p.PlayerUnlockables.Where(pu => pu.IsEquipped))
            .ThenInclude(pu => pu.Unlockable)
            .SingleOrDefaultAsync(p => p.UserId == userId, ct);

        if (profile is null)
            return PlayerResult<ProfileResponse>.Fail(PlayerStatus.PlayerNotFound, PlayerNotFoundMessage);

        var equipped = profile.PlayerUnlockables.Select(pu => pu.Unlockable).ToList();

        return PlayerResult<ProfileResponse>.Success(new ProfileResponse(
            profile.UserId,
            profile.User.Username,
            profile.User.Email,
            profile.CoinBalance,
            profile.TotalRuns,
            profile.TotalKills,
            profile.BestSurvivalSeconds,
            profile.UpdatedAt,
            equipped.FirstOrDefault(u => u.Category == WeaponCategory)?.Code ?? string.Empty,
            equipped.Where(u => u.Category == PerkCategory).Select(u => u.Code).Order().ToList()));
    }

    public async Task<PlayerResult<ArmoryResponse>> GetArmoryAsync(Guid userId, CancellationToken ct)
    {
        var profile = await db.PlayerProfiles
            .AsNoTracking()
            .SingleOrDefaultAsync(p => p.UserId == userId, ct);

        if (profile is null)
            return PlayerResult<ArmoryResponse>.Fail(PlayerStatus.PlayerNotFound, PlayerNotFoundMessage);

        var catalog = await db.Unlockables
            .AsNoTracking()
            .OrderByDescending(u => u.Category)
            .ThenBy(u => u.CoinCost)
            .ThenBy(u => u.Code)
            .ToListAsync(ct);

        var owned = await db.PlayerUnlockables
            .AsNoTracking()
            .Where(pu => pu.PlayerProfileId == profile.Id)
            .ToDictionaryAsync(pu => pu.UnlockableId, ct);

        var items = catalog.Select(item =>
        {
            var unlock = owned.GetValueOrDefault(item.Id);
            return new ArmoryItemDto(
                item.Id,
                item.Code,
                item.Name,
                item.Category,
                item.Description,
                item.CoinCost,
                item.IsDefaultUnlocked,
                IsUnlocked: unlock is not null,
                IsEquipped: unlock?.IsEquipped ?? false,
                unlock?.UnlockedAt);
        }).ToList();

        return PlayerResult<ArmoryResponse>.Success(new ArmoryResponse(profile.CoinBalance, items));
    }

    public async Task<PlayerResult<ArmoryResponse>> UnlockItemAsync(
        Guid userId, UnlockItemRequest request, CancellationToken ct)
    {
        var (profileId, item, failure) = await FindTargetAsync(userId, request.Code, ct);
        if (failure is not null)
            return failure;

        // Leaving this scope without committing rolls everything back.
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            await LockProfileAsync(profileId, ct);

            if (await OwnsAsync(profileId, item!.Id, ct))
                return PlayerResult<ArmoryResponse>.Fail(PlayerStatus.AlreadyOwned, "Item already unlocked");

            // Check and deduct in one statement, so the balance can never be spent twice.
            var cost = item.CoinCost;
            var charged = await db.PlayerProfiles
                .Where(p => p.Id == profileId && p.CoinBalance >= cost)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.CoinBalance, p => p.CoinBalance - cost), ct);

            if (charged == 0)
                return PlayerResult<ArmoryResponse>.Fail(PlayerStatus.Rejected, "Insufficient coins");

            db.PlayerUnlockables.Add(new PlayerUnlockable
            {
                PlayerProfileId = profileId,
                UnlockableId = item.Id,
                IsEquipped = false,
                UnlockedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        return await GetArmoryAsync(userId, ct);
    }

    public async Task<PlayerResult<ArmoryResponse>> EquipItemAsync(
        Guid userId, EquipItemRequest request, CancellationToken ct)
    {
        var (profileId, item, failure) = await FindTargetAsync(userId, request.Code, ct);
        if (failure is not null)
            return failure;

        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            // The lock keeps parallel requests from both passing the slot checks below.
            await LockProfileAsync(profileId, ct);

            var itemId = item!.Id;
            if (!await OwnsAsync(profileId, itemId, ct))
                return PlayerResult<ArmoryResponse>.Fail(PlayerStatus.Rejected, "Item not unlocked");

            var owned = db.PlayerUnlockables.Where(pu => pu.PlayerProfileId == profileId);

            if (item.Category == WeaponCategory)
            {
                if (!request.Equip)
                    return PlayerResult<ArmoryResponse>.Fail(
                        PlayerStatus.Rejected, "A primary weapon must remain equipped");

                // Equips the requested weapon and unequips every other one.
                await owned
                    .Where(pu => pu.Unlockable.Category == WeaponCategory)
                    .ExecuteUpdateAsync(s => s.SetProperty(pu => pu.IsEquipped, pu => pu.UnlockableId == itemId), ct);
            }
            else
            {
                if (request.Equip)
                {
                    var otherEquippedPerks = await owned.CountAsync(
                        pu => pu.IsEquipped && pu.UnlockableId != itemId && pu.Unlockable.Category == PerkCategory,
                        ct);

                    if (otherEquippedPerks >= MaxEquippedPerks)
                        return PlayerResult<ArmoryResponse>.Fail(
                            PlayerStatus.Rejected, $"Maximum of {MaxEquippedPerks} perks can be equipped");
                }

                var equip = request.Equip;
                await owned
                    .Where(pu => pu.UnlockableId == itemId)
                    .ExecuteUpdateAsync(s => s.SetProperty(pu => pu.IsEquipped, equip), ct);
            }

            await transaction.CommitAsync(ct);
        }

        return await GetArmoryAsync(userId, ct);
    }

    private async Task<(Guid ProfileId, Unlockable? Item, PlayerResult<ArmoryResponse>? Failure)> FindTargetAsync(
        Guid userId, string? code, CancellationToken ct)
    {
        var profileId = await db.PlayerProfiles
            .Where(p => p.UserId == userId)
            .Select(p => (Guid?)p.Id)
            .SingleOrDefaultAsync(ct);

        if (profileId is null)
            return (default, null, PlayerResult<ArmoryResponse>.Fail(PlayerStatus.PlayerNotFound, PlayerNotFoundMessage));

        var item = await db.Unlockables.AsNoTracking().SingleOrDefaultAsync(u => u.Code == code, ct);

        return item is null
            ? (default, null, PlayerResult<ArmoryResponse>.Fail(PlayerStatus.ItemNotFound, ItemNotFoundMessage))
            : (profileId.Value, item, null);
    }

    /// <summary>
    /// Writing the profile row first takes its row lock until the transaction ends, which serialises
    /// loadout changes per player. It also stamps <see cref="PlayerProfile.UpdatedAt"/>.
    /// </summary>
    private Task<int> LockProfileAsync(Guid profileId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        return db.PlayerProfiles
            .Where(p => p.Id == profileId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.UpdatedAt, now), ct);
    }

    private Task<bool> OwnsAsync(Guid profileId, Guid unlockableId, CancellationToken ct) =>
        db.PlayerUnlockables.AnyAsync(
            pu => pu.PlayerProfileId == profileId && pu.UnlockableId == unlockableId, ct);
}
