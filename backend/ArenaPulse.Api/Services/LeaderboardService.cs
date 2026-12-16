using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace ArenaPulse.Api.Services;

public sealed class LeaderboardService(ArenaPulseDbContext db)
{
    public const int DefaultLimit = 10;
    private const int MaxLimit = 50;
    private const string StandardMode = "standard";

    /// <summary>
    /// The global board ranks runs, not players, so one player can hold several places.
    /// </summary>
    public async Task<LeaderboardResponse> GetLeaderboardAsync(int limit, CancellationToken ct)
    {
        var take = Math.Clamp(limit, 1, MaxLimit);

        var entries = await db.GameRuns
            .AsNoTracking()
            .Where(r => r.IsValidated && r.Mode == StandardMode && r.CompletedAt != null)
            .OrderByDescending(r => r.Score)
            .ThenByDescending(r => r.SurvivalSeconds)
            .ThenBy(r => r.CompletedAt)
            .ThenBy(r => r.Id)
            .Take(take)
            .Select(r => new LeaderboardEntryDto(
                0, // Rank is the position in the ordered result, assigned below.
                r.Id,
                r.UserId,
                r.User.Username,
                r.Score,
                r.Kills,
                r.SurvivalSeconds,
                r.Victory,
                r.CompletedAt!.Value))
            .ToListAsync(ct);

        return new LeaderboardResponse(entries.Select((entry, index) => entry with { Rank = index + 1 }).ToList());
    }
}
