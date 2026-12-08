namespace ArenaPulse.Api.Contracts;

public record ProfileResponse(
    Guid UserId,
    string Username,
    string Email,
    int CoinBalance,
    int TotalRuns,
    int TotalKills,
    int BestSurvivalSeconds,
    DateTime UpdatedAt,
    string EquippedWeaponCode,
    IReadOnlyList<string> EquippedPerkCodes);

public record ArmoryItemDto(
    Guid Id,
    string Code,
    string Name,
    string Category,
    string Description,
    int CoinCost,
    bool IsDefaultUnlocked,
    bool IsUnlocked,
    bool IsEquipped,
    DateTime? UnlockedAt);

public record ArmoryResponse(int CoinBalance, IReadOnlyList<ArmoryItemDto> Items);

public record UnlockItemRequest(string Code);

public record EquipItemRequest(string Code, bool Equip);
