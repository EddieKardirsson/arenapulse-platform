namespace ArenaPulse.Api.Data.Entities;

public class PlayerProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public int CoinBalance { get; set; }
    public int TotalRuns { get; set; }
    public int TotalKills { get; set; }
    public int BestSurvivalSeconds { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public User User { get; set; } = null!;
    public ICollection<PlayerUnlockable> PlayerUnlockables { get; set; } = [];
}
