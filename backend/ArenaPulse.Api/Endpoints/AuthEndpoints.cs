using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Services;

namespace ArenaPulse.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/register", async (RegisterRequest request, AuthService auth, CancellationToken ct) =>
        {
            var result = await auth.RegisterAsync(request, ct);

            return result.Status switch
            {
                AuthStatus.Success => Results.Created((string?)null, result.Response),
                AuthStatus.Conflict => Results.ValidationProblem(
                    result.Errors,
                    title: "Account already exists.",
                    statusCode: StatusCodes.Status409Conflict),
                _ => Results.ValidationProblem(result.Errors),
            };
        })
        .WithName("Register")
        .Produces<AuthResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem()
        .ProducesValidationProblem(StatusCodes.Status409Conflict);

        group.MapPost("/login", async (LoginRequest request, AuthService auth, CancellationToken ct) =>
        {
            var result = await auth.LoginAsync(request, ct);

            return result.Status switch
            {
                AuthStatus.Success => Results.Ok(result.Response),
                AuthStatus.InvalidCredentials => Results.Problem(
                    title: "Invalid email or password.",
                    statusCode: StatusCodes.Status401Unauthorized),
                _ => Results.ValidationProblem(result.Errors),
            };
        })
        .WithName("Login")
        .Produces<AuthResponse>()
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status401Unauthorized);

        return app;
    }
}
