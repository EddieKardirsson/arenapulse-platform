using ArenaPulse.Api.Data.Entities;
using ArenaPulse.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ArenaPulse.Api.Data;

public static class DatabaseSeeder
{
    private static readonly Unlockable[] Catalog =
    [
        Item("weapon_pulse_blaster", "Pulse Blaster", "Weapon", 0, true, "Reliable starter blaster firing steady energy pulses."),
        Item("weapon_arc_lance", "Arc Lance", "Weapon", 250, false, "Piercing lance that arcs lightning between enemies."),
        Item("weapon_nova_orb", "Nova Orb", "Weapon", 500, false, "Orbiting orbs that detonate in a nova on impact."),
        Item("perk_magnet_core", "Magnet Core", "Perk", 150, false, "Increases pickup range for coins and experience."),
        Item("perk_overclock_coil", "Overclock Coil", "Perk", 300, false, "Boosts weapon fire rate at the cost of heat buildup."),
    ];

    public static async Task SeedAsync(ArenaPulseDbContext db, CancellationToken ct)
    {
        var existingCodes = await db.Unlockables
            .Select(u => u.Code)
            .ToListAsync(ct);

        foreach (var item in Catalog.Where(i => !existingCodes.Contains(i.Code)))
        {
            db.Unlockables.Add(Item(item.Code, item.Name, item.Category, item.CoinCost, item.IsDefaultUnlocked, item.Description));
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (!await db.DailySeeds.AnyAsync(d => d.ChallengeDate == today, ct))
        {
            db.DailySeeds.Add(new DailySeed
            {
                ChallengeDate = today,
                SeedValue = DailyChallengeService.SeedFor(today),
                CreatedAt = DateTime.UtcNow,
            });
        }

        await db.SaveChangesAsync(ct);
    }

    private static Unlockable Item(string code, string name, string category, int cost, bool isDefault, string description) => new()
    {
        Code = code,
        Name = name,
        Category = category,
        CoinCost = cost,
        IsDefaultUnlocked = isDefault,
        Description = description,
    };
}
