namespace ArenaPulse.Api.Data.Entities;

public class GameRun
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid? DailySeedId { get; set; }
    /// <summary>"standard" or "daily".</summary>
    public string Mode { get; set; } = "standard";
    public int SeedUsed { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public int SurvivalSeconds { get; set; }
    public int Score { get; set; }
    public int Kills { get; set; }
    public int CoinsEarned { get; set; }
    public bool Victory { get; set; }
    public bool IsValidated { get; set; }

    public User User { get; set; } = null!;
    public DailySeed? DailySeed { get; set; }
}
