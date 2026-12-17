using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Services;

namespace ArenaPulse.Api.Endpoints;

public static class DailyChallengeEndpoints
{
    public static IEndpointRouteBuilder MapDailyChallengeEndpoints(this IEndpointRouteBuilder app)
    {
        // Public read: the same seed for everyone, visible before login.
        app.MapGet("/api/daily-challenge", async (DailyChallengeService challenges, CancellationToken ct) =>
            Results.Ok(await challenges.GetTodayAsync(ct)))
        .WithName("GetDailyChallenge")
        .WithTags("DailyChallenge")
        .Produces<DailyChallengeResponse>();

        return app;
    }
}
