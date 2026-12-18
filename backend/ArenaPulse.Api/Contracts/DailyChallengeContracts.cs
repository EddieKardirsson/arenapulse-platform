namespace ArenaPulse.Api.Contracts;

public record DailyChallengeResponse(
    Guid DailySeedId,
    DateOnly Date,
    int Seed,
    DateTime NextResetAtUtc
);
