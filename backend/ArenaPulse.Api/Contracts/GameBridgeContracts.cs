namespace ArenaPulse.Api.Contracts;

public record MetaUpgradeLevelsDto(
    int MaxHpLevel,
    int MoveSpeedLevel,
    int DamageLevel,
    int PickupRadiusLevel,
    int XpGainLevel
);

public record InitPayloadDto(
    Guid RunSessionId,
    Guid PlayerId,
    string DisplayName,
    string EquippedWeaponId,
    string EquippedCharacterId,
    IReadOnlyList<string> UnlockedItemIds,
    MetaUpgradeLevelsDto MetaUpgrades,
    int TargetDurationSeconds
);

public record RunResultPayloadDto(
    Guid RunSessionId,
    bool Survived,
    int DurationSeconds,
    int EnemiesDefeated,
    int GoldEarned,
    int XpEarned,
    int Score,
    int FinalLevel,
    string WeaponUsedId,
    DateTimeOffset CompletedAtUtc
);