namespace ArenaPulse.Api.Contracts;

public record InitPayloadDto(
    Guid RunSessionId,
    Guid PlayerId,
    string DisplayName,
    string EquippedWeaponCode,
    IReadOnlyList<string> EquippedPerkCodes,
    IReadOnlyList<string> UnlockedItemCodes,
    int TargetDurationSeconds,
    string Mode = "standard",
    int? Seed = null,
    Guid? DailySeedId = null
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

/// <summary>Optional body of <c>POST /api/runs/start</c>; an omitted mode means "standard".</summary>
public record StartRunRequest(string? Mode);

public record RunStartResponse(
    Guid RunSessionId,
    string Mode,
    int? Seed,
    Guid? DailySeedId
);

public record RunCompleteResponse(
    Guid RunId,
    int CoinsAwarded,
    int NewCoinBalance,
    bool IsNewBestScore
);
