using ArenaPulse.Api.Common;
using ArenaPulse.Api.Data;
using ArenaPulse.Api.Endpoints;
using Microsoft.EntityFrameworkCore;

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

        builder.Services.AddAuthorization();
        builder.Services.AddOpenApi();

        var app = builder.Build();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.UseHttpsRedirection();
        }

        app.UseCors("FrontendPolicy");
        app.UseAuthorization();

        app.MapGet("/", () => "Hello, World! ArenaPulse.Api is running!");
        app.MapHealthEndpoints();

        app.Run();
    }
}