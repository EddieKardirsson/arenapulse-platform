using System.Security.Claims;
using ArenaPulse.Api.Common;
using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Services;

namespace ArenaPulse.Api.Endpoints;

public static class RunEndpoints
{
    public static IEndpointRouteBuilder MapRunEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/runs").RequireAuthorization().WithTags("Runs");

        group.MapPost("/start", async (ClaimsPrincipal user, IRunService runs, CancellationToken ct) =>
        {
            if (!user.TryGetUserId(out var userId))
                return Results.Unauthorized();

            var result = await runs.StartRunAsync(userId, ct);

            return result.Status == RunStatus.Success
                ? Results.Created((string?)null, result.Value)
                : ToProblem(result);
        })
        .WithName("StartRun")
        .Produces<RunStartResponse>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/complete", async (
            RunResultPayloadDto request, ClaimsPrincipal user, IRunService runs, CancellationToken ct) =>
        {
            if (!user.TryGetUserId(out var userId))
                return Results.Unauthorized();

            var result = await runs.CompleteRunAsync(userId, request, ct);

            return result.Status == RunStatus.Success
                ? Results.Ok(result.Value)
                : ToProblem(result);
        })
        .WithName("CompleteRun")
        .Produces<RunCompleteResponse>()
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status409Conflict);

        // Public read: usernames and scores only, so the board works before login.
        app.MapGet("/api/leaderboard", async (int? limit, LeaderboardService leaderboard, CancellationToken ct) =>
            Results.Ok(await leaderboard.GetLeaderboardAsync(limit ?? LeaderboardService.DefaultLimit, ct)))
        .WithName("GetLeaderboard")
        .WithTags("Leaderboard")
        .Produces<LeaderboardResponse>()
        .Produces(StatusCodes.Status400BadRequest);

        return app;
    }

    private static IResult ToProblem<T>(RunResult<T> result)
        where T : class => result.Status switch
    {
        // A valid token for an account that no longer exists: end the session.
        RunStatus.PlayerNotFound => Results.Unauthorized(),
        RunStatus.AlreadyCompleted => Results.Problem(title: result.Error, statusCode: StatusCodes.Status409Conflict),
        RunStatus.ValidationFailed => Results.ValidationProblem(result.Errors),
        _ => Results.Problem(title: result.Error, statusCode: StatusCodes.Status400BadRequest),
    };
}
