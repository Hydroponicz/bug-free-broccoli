using System;
using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

public class UpgradeOption
{
    public string Title;
    public string Description;
    public string Tag; // "NEW WEAPON", "WEAPON", "PERK"
    public Action Apply;
}

/// <summary>
/// Builds the three level-up choices. Add new weapons to WeaponFactories and new
/// passives to Passives; everything else (UI, rolling, max levels) is automatic.
/// </summary>
public static class UpgradeDatabase
{
    public const int MaxWeapons = 4;
    public const int MaxPassives = 5;

    /// <param name="Key">Short lowercase id used by the debug console (e.g. "give revolver").</param>
    /// <summary>Preview builds the weapon's look under a node for the Almanac (null = a plain crate).
    /// Signature = a crew member's own gun: never offered in level-ups or by the trader unless you already carry it.</summary>
    public record WeaponEntry(string Key, Type Type, string Name, string Description, Func<Weapon> Create, Action<Node3D> Preview = null, bool Signature = false);

    public static readonly WeaponEntry[] WeaponFactories =
    {
        new("revolver", typeof(Revolver), "Peacemaker", "Fires at the nearest zombie in front of you.", () => new Revolver(), Revolver.BuildGun),
        new("scattergun", typeof(Scattergun), "Scattergun", "Blasts a cone of buckshot at zombies in front of you. Big knockback.", () => new Scattergun(), Scattergun.BuildGun),
        new("dynamite", typeof(Dynamite), "Dynamite", "Lobs explosive sticks into the horde.", () => new Dynamite(), Dynamite.BuildPreview),
        new("lantern", typeof(HolyLantern), "Preacher's Lantern", "Holy light burns zombies around you.", () => new HolyLantern(), HolyLantern.BuildPreview),
        new("gatling", typeof(Gatling), "Gatling Gun", "Spins up, then hoses lead at the nearest zombie in front of you. Tiny Tubbs's gun: only he can lift it.", () => new Gatling(), Gatling.BuildGun, Signature: true),
    };

    public record Passive(string Id, string Title, string Text, int MaxLevel, Action<Player> Apply);

    public static readonly Passive[] Passives =
    {
        new("duster", "Thick Duster", "+20 max health", 5, p => p.AddMaxHealth(20)),
        new("spurs", "Silver Spurs", "+8% move speed", 5, p => p.Stats.MoveSpeed *= 1.08f),
        new("steady", "Steady Hand", "+10% damage", 5, p => p.Stats.DamageMult += 0.10f),
        new("quickdraw", "Quick Draw", "-8% weapon cooldown", 5, p => p.Stats.CooldownMult *= 0.92f),
        new("powder", "Black Powder", "+12% area of effect", 5, p => p.Stats.AreaMult += 0.12f),
        new("bandolier", "Bandolier", "+1 projectile", 2, p => p.Stats.ProjectileBonus += 1),
        new("pan", "Prospector's Pan", "+30% pickup range", 5, p => p.Stats.PickupRadius *= 1.3f),
        new("snakeoil", "Snake Oil", "+0.5 health regen / sec", 5, p => p.Stats.Regen += 0.5f),
        new("tinstar", "Tin Star", "+1 armor", 5, p => p.Stats.Armor += 1f),
        new("almanac", "Farmer's Almanac", "+10% experience", 5, p => p.Stats.XpMult += 0.10f),
    };

    public static WeaponEntry FindWeapon(string key) =>
        Array.Find(WeaponFactories, w => string.Equals(w.Key, key, StringComparison.OrdinalIgnoreCase));

    public static Passive FindPassive(string id) =>
        Array.Find(Passives, p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Give one level of a perk. Returns false if it's already maxed.</summary>
    public static bool ApplyPassive(Player player, Passive passive)
    {
        player.PassiveLevels.TryGetValue(passive.Id, out int lvl);
        if (lvl >= passive.MaxLevel) return false;
        player.PassiveLevels[passive.Id] = lvl + 1;
        passive.Apply(player);
        return true;
    }

    /// <summary>Give a weapon (or level it up if already owned). Ignores the weapon-slot limit.</summary>
    public static Weapon GiveWeapon(Player player, WeaponEntry entry, EnemyManager enemies, Node3D world)
    {
        var owned = player.Weapons.Find(w => w.GetType() == entry.Type);
        if (owned != null) { owned.LevelUp(); return owned; }
        var weapon = entry.Create();
        player.AddWeapon(weapon, enemies, world);
        return weapon;
    }

    public static List<UpgradeOption> Roll(Player player, EnemyManager enemies, Node3D world, RandomNumberGenerator rng, int count = 3)
    {
        var pool = new List<UpgradeOption>();

        // Weapon upgrades & new weapons
        foreach (var entry in WeaponFactories)
        {
            var owned = player.Weapons.Find(w => w.GetType() == entry.Type);
            if (owned != null)
            {
                if (owned.IsMaxed) continue;
                pool.Add(new UpgradeOption
                {
                    Tag = "WEAPON",
                    Title = $"{owned.DisplayName}  Lv {owned.Level + 1}",
                    Description = owned.NextLevelText(),
                    Apply = owned.LevelUp,
                });
            }
            else if (player.Weapons.Count < MaxWeapons && !entry.Signature)
            {
                var e = entry;
                pool.Add(new UpgradeOption
                {
                    Tag = "NEW WEAPON",
                    Title = e.Name,
                    Description = e.Description,
                    Apply = () => player.AddWeapon(e.Create(), enemies, world),
                });
            }
        }

        // Passives
        int ownedPassives = player.PassiveLevels.Count;
        foreach (var passive in Passives)
        {
            player.PassiveLevels.TryGetValue(passive.Id, out int lvl);
            if (lvl >= passive.MaxLevel) continue;
            if (lvl == 0 && ownedPassives >= MaxPassives) continue;
            var pass = passive;
            pool.Add(new UpgradeOption
            {
                Tag = "PERK",
                Title = lvl == 0 ? pass.Title : $"{pass.Title}  Lv {lvl + 1}",
                Description = pass.Text,
                Apply = () => ApplyPassive(player, pass),
            });
        }

        // Shuffle and take N
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = rng.RandiRange(0, i);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }
        var result = pool.GetRange(0, Math.Min(count, pool.Count));

        if (result.Count == 0)
        {
            result.Add(new UpgradeOption
            {
                Tag = "SUPPLIES",
                Title = "Beef Jerky",
                Description = "Restore 30 health",
                Apply = () => player.Heal(30),
            });
        }
        return result;
    }
}
