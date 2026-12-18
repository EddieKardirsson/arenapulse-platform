using ArenaPulse.Api.Contracts;
using ArenaPulse.Api.Data;
using ArenaPulse.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArenaPulse.Api.Services;

public enum RunStatus
{
    Success,
    PlayerNotFound,
    SessionNotFound,
    AlreadyCompleted,
    WeaponNotAllowed,
    ValidationFailed,
}

/// <summary>Outcome of a run operation. <see cref="Errors"/> is keyed by camelCase request field.</summary>
public sealed record RunResult<T>(RunStatus Status, T? Value, string? Error, Dictionary<string, string[]> Errors)
    where T : class
{
    public static RunResult<T> Success(T value) => new(RunStatus.Success, value, null, []);
    public static RunResult<T> Fail(RunStatus status, string error) => new(status, null, error, []);
    public static RunResult<T> Invalid(Dictionary<string, string[]> errors) =>
        new(RunStatus.ValidationFailed, null, null, errors);
}

public interface IRunService
{
    Task<RunResult<RunStartResponse>> StartRunAsync(Guid userId, string? mode, CancellationToken ct);

    Task<RunResult<RunCompleteResponse>> CompleteRunAsync(
        Guid userId, RunResultPayloadDto request, CancellationToken ct);
}

public sealed class RunService(ArenaPulseDbContext db, DailyChallengeService challenges) : IRunService
{
    private const string WeaponCategory = "Weapon";

    // The 180 s run plus 5 s of clock tolerance. Boss-kill victories finish earlier, so there is
    // no minimum duration for a win.
    private const int MaxDurationSeconds = 185;
    private const int MaxEnemiesDefeated = 5000;
    private const int MaxCoinsEarned = 5000;
    private const int MaxScore = 500_000;
    private const int MaxLevel = 100;

    private const string PlayerNotFoundMessage = "Player not found";
    private const string SessionNotFoundMessage = "Unknown run session";
    private const string AlreadyCompletedMessage = "Run already completed";

    public async Task<RunResult<RunStartResponse>> StartRunAsync(Guid userId, string? mode, CancellationToken ct)
    {
        mode ??= RunModes.Standard;
        if (!RunModes.IsValid(mode))
            return RunResult<RunStartResponse>.Invalid(new() { ["mode"] = [RunModes.InvalidMessage] });

        if (!await db.PlayerProfiles.AnyAsync(p => p.UserId == userId, ct))
            return RunResult<RunStartResponse>.Fail(RunStatus.PlayerNotFound, PlayerNotFoundMessage);

        // The server picks the seed; completion never changes it, so a run that crosses midnight
        // still counts for the day it started on.
        var seed = mode == RunModes.Daily ? await challenges.GetOrCreateTodayAsync(ct) : null;

        var run = new GameRun
        {
            UserId = userId,
            StartedAt = DateTime.UtcNow,
            Mode = mode,
            DailySeedId = seed?.Id,
            SeedUsed = seed?.SeedValue ?? 0,
        };
        db.GameRuns.Add(run);
        await db.SaveChangesAsync(ct);

        return RunResult<RunStartResponse>.Success(
            new RunStartResponse(run.Id, run.Mode, seed?.SeedValue, seed?.Id));
    }

    public async Task<RunResult<RunCompleteResponse>> CompleteRunAsync(
        Guid userId, RunResultPayloadDto request, CancellationToken ct)
    {
        var profileId = await db.PlayerProfiles
            .Where(p => p.UserId == userId)
            .Select(p => (Guid?)p.Id)
            .SingleOrDefaultAsync(ct);

        if (profileId is null)
            return Fail(RunStatus.PlayerNotFound, PlayerNotFoundMessage);

        var sessionId = request.RunSessionId;
        var run = await db.GameRuns
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == sessionId && r.UserId == userId, ct);

        // Another player's session is reported exactly like a missing one.
        if (run is null)
            return Fail(RunStatus.SessionNotFound, SessionNotFoundMessage);

        if (run.CompletedAt is not null || run.IsValidated)
            return Fail(RunStatus.AlreadyCompleted, AlreadyCompletedMessage);

        var errors = Validate(request);
        if (errors.Count > 0)
            return RunResult<RunCompleteResponse>.Invalid(errors);

        if (!await CanUseWeaponAsync(profileId.Value, request.WeaponUsedCode, ct))
            return Fail(RunStatus.WeaponNotAllowed, "Weapon is not unlocked");

        // Leaving this scope without committing rolls everything back.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var now = DateTime.UtcNow;
        var coins = request.CoinsEarned;
        var kills = request.EnemiesDefeated;
        var duration = request.DurationSeconds;
        var score = request.Score;
        var survived = request.Survived;

        // Writing the profile first takes its row lock until commit, so completions of one player
        // run one at a time and each sees the previous one's score and balance.
        var profile = db.PlayerProfiles.Where(p => p.Id == profileId);
        await profile.ExecuteUpdateAsync(
            s => s
                .SetProperty(p => p.CoinBalance, p => p.CoinBalance + coins)
                .SetProperty(p => p.TotalRuns, p => p.TotalRuns + 1)
                .SetProperty(p => p.TotalKills, p => p.TotalKills + kills)
                .SetProperty(
                    p => p.BestSurvivalSeconds,
                    p => p.BestSurvivalSeconds < duration ? duration : p.BestSurvivalSeconds)
                .SetProperty(p => p.UpdatedAt, now),
            ct);

        // Only one request can move a run out of the pending state.
        var claimed = await db.GameRuns
            .Where(r => r.Id == sessionId && r.CompletedAt == null)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(r => r.Victory, survived)
                    .SetProperty(r => r.SurvivalSeconds, duration)
                    .SetProperty(r => r.Kills, kills)
                    .SetProperty(r => r.CoinsEarned, coins)
                    .SetProperty(r => r.Score, score)
                    .SetProperty(r => r.CompletedAt, now)
                    .SetProperty(r => r.IsValidated, true),
                ct);

        if (claimed == 0)
            return Fail(RunStatus.AlreadyCompleted, AlreadyCompletedMessage);

        var previousBest = await db.GameRuns
            .Where(r => r.UserId == userId && r.Mode == run.Mode && r.IsValidated && r.Id != sessionId)
            .MaxAsync(r => (int?)r.Score, ct) ?? 0;

        var balance = await profile.Select(p => p.CoinBalance).SingleAsync(ct);

        await transaction.CommitAsync(ct);

        return RunResult<RunCompleteResponse>.Success(
            new RunCompleteResponse(sessionId, coins, balance, score > previousBest));
    }

    private static RunResult<RunCompleteResponse> Fail(RunStatus status, string error) =>
        RunResult<RunCompleteResponse>.Fail(status, error);

    private static Dictionary<string, string[]> Validate(RunResultPayloadDto request)
    {
        var errors = new Dictionary<string, string[]>();

        void Check(string field, int value, int min, int max)
        {
            if (value < min || value > max)
                errors[field] = [$"Must be between {min} and {max}."];
        }

        Check("durationSeconds", request.DurationSeconds, 1, MaxDurationSeconds);
        Check("enemiesDefeated", request.EnemiesDefeated, 0, MaxEnemiesDefeated);
        Check("coinsEarned", request.CoinsEarned, 0, MaxCoinsEarned);
        Check("score", request.Score, 0, MaxScore);
        Check("finalLevel", request.FinalLevel, 1, MaxLevel);

        return errors;
    }

    /// <summary>Starter weapons are open to everyone; any other must be owned by the player.</summary>
    private Task<bool> CanUseWeaponAsync(Guid profileId, string? code, CancellationToken ct) =>
        db.Unlockables.AnyAsync(
            u => u.Code == code
                && u.Category == WeaponCategory
                && (u.IsDefaultUnlocked || u.PlayerUnlockables.Any(pu => pu.PlayerProfileId == profileId)),
            ct);
}
