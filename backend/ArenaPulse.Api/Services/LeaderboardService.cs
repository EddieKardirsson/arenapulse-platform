using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace ArenaPulse.Api.Services;

public sealed class LeaderboardService(ArenaPulseDbContext db, DailyChallengeService challenges)
{
    public const int DefaultLimit = 10;
    private const int MaxLimit = 50;

    /// <summary>
    /// The board ranks runs, not players, so one player can hold several places. A daily board covers
    /// the runs started on <paramref name="date"/> (today in UTC when omitted); standard ignores it.
    /// </summary>
    public async Task<LeaderboardResponse> GetLeaderboardAsync(
        int limit, string mode, DateOnly? date, CancellationToken ct)
    {
        var take = Math.Clamp(limit, 1, MaxLimit);

        var runs = db.GameRuns
            .AsNoTracking()
            .Where(r => r.IsValidated && r.Mode == mode && r.CompletedAt != null);

        DateOnly? day = null;
        int? seedValue = null;
        if (mode == RunModes.Daily)
        {
            day = date ?? challenges.Today;
            var seed = await challenges.FindAsync(day.Value, ct);
            if (seed is null)
                return new LeaderboardResponse(mode, day, null, []);

            seedValue = seed.SeedValue;
            var seedId = seed.Id;
            runs = runs.Where(r => r.DailySeedId == seedId);
        }

        var entries = await runs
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

        return new LeaderboardResponse(
            mode, day, seedValue, entries.Select((entry, index) => entry with { Rank = index + 1 }).ToList());
    }
}
