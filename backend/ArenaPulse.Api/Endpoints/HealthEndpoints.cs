using ArenaPulse.Api.Data;

namespace ArenaPulse.Api.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/health", async (ArenaPulseDbContext dbContext, CancellationToken cancellationToken) =>
        {
            var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);

            if (!canConnect)
            {
                return Results.Problem(
                    title: "Database connection failed",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            return Results.Ok(new
            {
                status = "healthy",
                database = "connected",
                timestamp = DateTimeOffset.UtcNow
            });
        })
        .WithName("HealthCheck")
        .WithTags("Health");

        return app;
    }
}