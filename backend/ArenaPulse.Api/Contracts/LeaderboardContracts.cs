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

public record LeaderboardResponse(IReadOnlyList<LeaderboardEntryDto> Entries);
