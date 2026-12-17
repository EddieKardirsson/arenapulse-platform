using System.Globalization;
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

        // The body is optional: without one the run is a standard run.
        group.MapPost("/start", async (
            StartRunRequest? request, ClaimsPrincipal user, IRunService runs, CancellationToken ct) =>
        {
            if (!user.TryGetUserId(out var userId))
                return Results.Unauthorized();

            var result = await runs.StartRunAsync(userId, request?.Mode, ct);

            return result.Status == RunStatus.Success
                ? Results.Created((string?)null, result.Value)
                : ToProblem(result);
        })
        .WithName("StartRun")
        .Produces<RunStartResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem()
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
        app.MapGet("/api/leaderboard", async (
            int? limit, string? mode, string? date, LeaderboardService leaderboard, CancellationToken ct) =>
        {
            var errors = new Dictionary<string, string[]>();

            mode ??= RunModes.Standard;
            if (!RunModes.IsValid(mode))
                errors["mode"] = [RunModes.InvalidMessage];

            DateOnly? day = null;
            if (date is not null)
            {
                if (DateOnly.TryParseExact(
                        date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                    day = parsed;
                else
                    errors["date"] = ["Must be a date in yyyy-MM-dd format."];
            }

            return errors.Count > 0
                ? Results.ValidationProblem(errors)
                : Results.Ok(await leaderboard.GetLeaderboardAsync(
                    limit ?? LeaderboardService.DefaultLimit, mode, day, ct));
        })
        .WithName("GetLeaderboard")
        .WithTags("Leaderboard")
        .Produces<LeaderboardResponse>()
        .ProducesValidationProblem();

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
