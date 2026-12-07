using System.Security.Claims;
using ArenaPulse.Api.Common;
using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Services;

namespace ArenaPulse.Api.Endpoints;

public static class PlayerEndpoints
{
    public static IEndpointRouteBuilder MapPlayerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api").RequireAuthorization();

        group.MapGet("/profile", async (ClaimsPrincipal user, PlayerService players, CancellationToken ct) =>
            user.TryGetUserId(out var userId)
                ? ToHttpResult(await players.GetProfileAsync(userId, ct))
                : Results.Unauthorized())
        .WithName("GetProfile")
        .WithTags("Player")
        .Produces<ProfileResponse>()
        .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/armory", async (ClaimsPrincipal user, PlayerService players, CancellationToken ct) =>
            user.TryGetUserId(out var userId)
                ? ToHttpResult(await players.GetArmoryAsync(userId, ct))
                : Results.Unauthorized())
        .WithName("GetArmory")
        .WithTags("Armory")
        .Produces<ArmoryResponse>()
        .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/armory/unlock", async (
            UnlockItemRequest request, ClaimsPrincipal user, PlayerService players, CancellationToken ct) =>
            user.TryGetUserId(out var userId)
                ? ToHttpResult(await players.UnlockItemAsync(userId, request, ct))
                : Results.Unauthorized())
        .WithName("UnlockItem")
        .WithTags("Armory")
        .Produces<ArmoryResponse>()
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/armory/equip", async (
            EquipItemRequest request, ClaimsPrincipal user, PlayerService players, CancellationToken ct) =>
            user.TryGetUserId(out var userId)
                ? ToHttpResult(await players.EquipItemAsync(userId, request, ct))
                : Results.Unauthorized())
        .WithName("EquipItem")
        .WithTags("Armory")
        .Produces<ArmoryResponse>()
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static IResult ToHttpResult<T>(PlayerResult<T> result)
        where T : class => result.Status switch
    {
        PlayerStatus.Success => Results.Ok(result.Value),
        // A valid token for an account that no longer exists: end the session.
        PlayerStatus.PlayerNotFound => Results.Unauthorized(),
        PlayerStatus.ItemNotFound => Results.Problem(title: result.Error, statusCode: StatusCodes.Status404NotFound),
        PlayerStatus.AlreadyOwned => Results.Problem(title: result.Error, statusCode: StatusCodes.Status409Conflict),
        _ => Results.Problem(title: result.Error, statusCode: StatusCodes.Status400BadRequest),
    };
}
