using ArenaPulse.Api.Common;
using ArenaPulse.Api.Data;
using ArenaPulse.Api.Endpoints;
using ArenaPulse.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace ArenaPulse.Api;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        var rawConnectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        var normalizedConnectionString = ConnectionStringHelper.Normalize(rawConnectionString);

        builder.Services.AddDbContext<ArenaPulseDbContext>(options =>
            options.UseNpgsql(normalizedConnectionString));

        var allowedOrigins = (builder.Configuration["ALLOWED_ORIGINS"] ?? "http://localhost:3000")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        builder.Services.AddCors(options =>
        {
            options.AddPolicy("FrontendPolicy", policy =>
            {
                policy.WithOrigins(allowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod();
            });
        });

        var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        jwtOptions.EnsureValid();

        builder.Services.AddSingleton(jwtOptions);
        builder.Services.AddScoped<AuthService>();
        builder.Services.AddScoped<PlayerService>();
        builder.Services.AddScoped<IRunService, RunService>();
        builder.Services.AddScoped<LeaderboardService>();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddScoped<DailyChallengeService>();

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = jwtOptions.CreateValidationParameters();
            });

        builder.Services.AddAuthorization();
        builder.Services.AddOpenApi();

        var app = builder.Build();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.UseHttpsRedirection();
        }

        SeedDatabaseAsync(app).GetAwaiter().GetResult();

        app.UseCors("FrontendPolicy");
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapGet("/", () => "Hello, World! ArenaPulse.Api is running!");
        app.MapHealthEndpoints();
        app.MapAuthEndpoints();
        app.MapPlayerEndpoints();
        app.MapRunEndpoints();
        app.MapDailyChallengeEndpoints();

        app.Run();
    }

    private static async Task SeedDatabaseAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

        try
        {
            var db = scope.ServiceProvider.GetRequiredService<ArenaPulseDbContext>();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));

            if (!await db.Database.CanConnectAsync(cts.Token))
            {
                logger.LogWarning("Database seeding skipped: cannot connect to database.");
                return;
            }

            var creator = db.GetService<IRelationalDatabaseCreator>();
            if (!await creator.HasTablesAsync(cts.Token))
            {
                logger.LogWarning("Database seeding skipped: schema not created yet (apply migrations).");
                return;
            }

            await DatabaseSeeder.SeedAsync(db, cts.Token);
            logger.LogInformation("Database seeding completed.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Database seeding skipped due to an error.");
        }
    }
}