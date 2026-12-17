namespace ArenaPulse.Api.Contracts;

public record LeaderboardEntryDto(
    int Rank,
    Guid RunId,
    Guid UserId,
    string DisplayName,
    int Score,
    int Kills,
    int SurvivalSeconds,
    bool Victory,
    DateTime CompletedAt
);

/// <summary><see cref="Date"/> and <see cref="Seed"/> are set on daily boards only.</summary>
public record LeaderboardResponse(
    string Mode,
    DateOnly? Date,
    int? Seed,
    IReadOnlyList<LeaderboardEntryDto> Entries
);
