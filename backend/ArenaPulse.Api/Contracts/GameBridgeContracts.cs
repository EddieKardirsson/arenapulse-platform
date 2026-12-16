namespace ArenaPulse.Api.Contracts;

public record InitPayloadDto(
    Guid RunSessionId,
    Guid PlayerId,
    string DisplayName,
    string EquippedWeaponCode,
    IReadOnlyList<string> EquippedPerkCodes,
    IReadOnlyList<string> UnlockedItemCodes,
    int TargetDurationSeconds
);

public record RunResultPayloadDto(
    Guid RunSessionId,
    bool Survived,
    int DurationSeconds,
    int EnemiesDefeated,
    int CoinsEarned,
    int Score,
    int FinalLevel,
    string WeaponUsedCode,
    DateTimeOffset CompletedAtUtc
);

public record RunStartResponse(Guid RunSessionId);

public record RunCompleteResponse(
    Guid RunId,
    int CoinsAwarded,
    int NewCoinBalance,
    bool IsNewBestScore
);
