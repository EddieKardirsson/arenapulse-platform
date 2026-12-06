namespace ArenaPulse.Api.Data.Entities;

public class DailySeed
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateOnly ChallengeDate { get; set; }
    public int SeedValue { get; set; }
    public string? ModifierName { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<GameRun> GameRuns { get; set; } = [];
}
