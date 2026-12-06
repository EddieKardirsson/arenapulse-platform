namespace ArenaPulse.Api.Data.Entities;

public class PlayerUnlockable
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerProfileId { get; set; }
    public Guid UnlockableId { get; set; }
    public bool IsEquipped { get; set; }
    public DateTime UnlockedAt { get; set; } = DateTime.UtcNow;

    public PlayerProfile PlayerProfile { get; set; } = null!;
    public Unlockable Unlockable { get; set; } = null!;
}
