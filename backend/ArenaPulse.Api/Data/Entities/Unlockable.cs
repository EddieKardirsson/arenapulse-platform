namespace ArenaPulse.Api.Data.Entities;

public class Unlockable
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    /// <summary>"Weapon" or "Perk".</summary>
    public string Category { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int CoinCost { get; set; }
    public bool IsDefaultUnlocked { get; set; }

    public ICollection<PlayerUnlockable> PlayerUnlockables { get; set; } = [];
}
