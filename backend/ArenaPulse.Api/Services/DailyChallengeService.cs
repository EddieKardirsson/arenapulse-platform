using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Data;
using ArenaPulse.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArenaPulse.Api.Services;

public sealed class DailyChallengeService(ArenaPulseDbContext db, TimeProvider time)
{
    /// <summary>The current UTC date, which is the challenge day for every player.</summary>
    public DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    /// <summary>
    /// The date as <c>yyyyMMdd</c>. Stable across processes and fits Unity's <c>System.Random(int)</c>.
    /// </summary>
    public static int SeedFor(DateOnly date) => date.Year * 10000 + date.Month * 100 + date.Day;

    public async Task<DailyChallengeResponse> GetTodayAsync(CancellationToken ct)
    {
        var seed = await GetOrCreateTodayAsync(ct);
        var nextReset = seed.ChallengeDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        return new DailyChallengeResponse(seed.Id, seed.ChallengeDate, seed.SeedValue, nextReset);
    }

    public async Task<DailySeed> GetOrCreateTodayAsync(CancellationToken ct)
    {
        var today = Today;
        var existing = await FindAsync(today, ct);
        if (existing is not null)
            return existing;

        var seed = new DailySeed
        {
            ChallengeDate = today,
            SeedValue = SeedFor(today),
            CreatedAt = time.GetUtcNow().UtcDateTime,
        };
        db.DailySeeds.Add(seed);

        try
        {
            await db.SaveChangesAsync(ct);
            return seed;
        }
        catch (DbUpdateException)
        {
            // Another request may have inserted today's row first; the unique date index rejects ours.
            db.Entry(seed).State = EntityState.Detached;

            var winner = await FindAsync(today, ct);
            if (winner is null)
                throw;

            return winner;
        }
    }

    /// <summary>The seed row for a date, without creating one.</summary>
    public Task<DailySeed?> FindAsync(DateOnly date, CancellationToken ct) =>
        db.DailySeeds.AsNoTracking().SingleOrDefaultAsync(d => d.ChallengeDate == date, ct);
}
