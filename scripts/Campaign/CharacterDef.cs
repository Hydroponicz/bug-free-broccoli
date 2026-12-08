using System;
using Godot;

namespace GravedustGulch;

/// <summary>
/// A crew member you can hire for the train. One rides out on each stop (their RunBonus applies to
/// them); everyone left on the train gives their TrainBonus to whoever rides out.
/// Add new characters to <see cref="All"/> with a short lowercase Id (debug: "hire &lt;id&gt;").
/// </summary>
public class CharacterDef
{
    public string Id;
    public string Name;
    public string Title;              // e.g. "Gunslinger"
    public string Bio = "";
    /// <summary>Silver to hire. 0 = with you from the start.</summary>
    public int HireCost;
    /// <summary>Town where they can be hired (once you've cleared it). Null = from the start.</summary>
    public string RecruitTown;
    /// <summary>Key from UpgradeDatabase.WeaponFactories they start runs with.</summary>
    public string StartWeapon = "revolver";

    public string RunText = "";
    public Action<Player> RunBonus = _ => { };

    public string TrainText = "";
    /// <summary>Applied to the rider when this character stays on the train.</summary>
    public Action<Player> TrainBonus = _ => { };
    /// <summary>Haul / travel multipliers while this character stays on the train.</summary>
    public float TrainCoalMult = 1f, TrainSilverMult = 1f, TrainSalvageMult = 1f, TrainTravelCostMult = 1f;

    // Look
    public Color Coat = Art.Leather, Shirt = Art.ShirtRed, Pants = Art.Denim, HatColor = Art.Leather, Skin = Art.Skin;

    public static readonly CharacterDef Drifter = new()
    {
        Id = "drifter", Name = "The Drifter", Title = "Gunslinger",
        Bio = "Rode into Gravedust Gulch the night the dead got up. Never left.",
        RunText = "Balanced. Starts with the Peacemaker.",
        TrainText = "Keeps watch: +10 max health for the rider.",
        TrainBonus = p => p.AddMaxHealth(10),
    };

    public static readonly CharacterDef Cole = new()
    {
        Id = "cole", Name = "Old Cole", Title = "Engineer",
        Bio = "Has shovelled coal since before the railroad had a name. Bad knees, worse aim.",
        HireCost = 0,
        RunText = "Slow and shaky: -10% move speed, -10% damage. Starts with the Peacemaker.",
        RunBonus = p => { p.Stats.MoveSpeed *= 0.9f; p.Stats.DamageMult -= 0.1f; },
        TrainText = "Stokes the boiler: travel costs 25% less coal.",
        TrainTravelCostMult = 0.75f,
        Coat = new Color(0.2f, 0.2f, 0.24f), Shirt = new Color(0.35f, 0.33f, 0.3f), HatColor = new Color(0.15f, 0.15f, 0.18f),
    };

    public static readonly CharacterDef Mercy = new()
    {
        Id = "mercy", Name = "Sister Mercy", Title = "Preacher",
        Bio = "Walked out of the burning mission with a lantern and a grudge.",
        HireCost = 60, RecruitTown = "coffincreek", StartWeapon = "lantern",
        RunText = "Starts with the Preacher's Lantern. +0.5 health regen.",
        RunBonus = p => p.Stats.Regen += 0.5f,
        TrainText = "Prays for you: +0.5 health regen for the rider.",
        TrainBonus = p => p.Stats.Regen += 0.5f,
        Coat = new Color(0.1f, 0.1f, 0.12f), Shirt = new Color(0.9f, 0.9f, 0.85f), Pants = new Color(0.1f, 0.1f, 0.12f), HatColor = new Color(0.1f, 0.1f, 0.12f),
    };

    public static readonly CharacterDef Dolly = new()
    {
        Id = "dolly", Name = "Dynamite Dolly", Title = "Blaster",
        Bio = "Blew the roof off the Silver Hollow mine. On purpose. Twice.",
        HireCost = 90, RecruitTown = "silverhollow", StartWeapon = "dynamite",
        RunText = "Starts with Dynamite. +15% area.",
        RunBonus = p => p.Stats.AreaMult += 0.15f,
        TrainText = "Knows where to dig: +20% salvage from stops.",
        TrainSalvageMult = 1.2f,
        Coat = new Color(0.55f, 0.35f, 0.2f), Shirt = new Color(0.8f, 0.65f, 0.3f), HatColor = new Color(0.75f, 0.55f, 0.15f),
    };

    public static readonly CharacterDef Bill = new()
    {
        Id = "bill", Name = "Buckshot Bill", Title = "Bruiser",
        Bio = "Used to run the saloon in Brimstone. Still settles every argument the same way.",
        HireCost = 90, RecruitTown = "brimstone", StartWeapon = "scattergun",
        RunText = "Starts with the Scattergun. +1 armor, +20 max health, -8% move speed.",
        RunBonus = p => { p.Stats.Armor += 1f; p.AddMaxHealth(20); p.Stats.MoveSpeed *= 0.92f; },
        TrainText = "Reinforces the cars: +1 armor for the rider.",
        TrainBonus = p => p.Stats.Armor += 1f,
        Coat = new Color(0.45f, 0.12f, 0.1f), Shirt = new Color(0.85f, 0.8f, 0.7f), HatColor = new Color(0.25f, 0.2f, 0.15f),
    };

    public static readonly CharacterDef Sal = new()
    {
        Id = "sal", Name = "Silver-Tongue Sal", Title = "Gambler",
        Bio = "Won the deed to a gold mine at cards. The mine was full of zombies. Typical.",
        HireCost = 120, RecruitTown = "deadmans", StartWeapon = "revolver",
        RunText = "Starts with the Peacemaker. +40% pickup range, zombies drop silver more often.",
        RunBonus = p => { p.Stats.PickupRadius *= 1.4f; p.LuckySilver = true; },
        TrainText = "Haggles at every stop: +25% silver from stops.",
        TrainSilverMult = 1.25f,
        Coat = new Color(0.2f, 0.12f, 0.3f), Shirt = new Color(0.9f, 0.85f, 0.75f), HatColor = new Color(0.12f, 0.1f, 0.12f),
    };

    public static readonly CharacterDef Hattie = new()
    {
        Id = "hattie", Name = "Hawkeye Hattie", Title = "Sharpshooter",
        Bio = "Can shoot the eye out of a buzzard at a hundred paces. Has.",
        HireCost = 150, RecruitTown = "lonesome", StartWeapon = "revolver",
        RunText = "Starts with the Peacemaker. +1 projectile, +10% damage, -15 max health.",
        RunBonus = p => { p.Stats.ProjectileBonus += 1; p.Stats.DamageMult += 0.1f; p.AddMaxHealth(-15); },
        TrainText = "Scouts ahead: +10% experience for the rider.",
        TrainBonus = p => p.Stats.XpMult += 0.1f,
        Coat = new Color(0.55f, 0.5f, 0.35f), Shirt = new Color(0.3f, 0.45f, 0.35f), HatColor = new Color(0.6f, 0.52f, 0.36f),
    };

    public static readonly CharacterDef Hank = new()
    {
        Id = "hank", Name = "Hank the Hoarder", Title = "Scavenger",
        Bio = "Picks the bones of every ghost town on the line. Smells like it.",
        HireCost = 70, RecruitTown = "drybones", StartWeapon = "revolver",
        RunText = "Starts with the Peacemaker. +60% pickup range, +10% move speed, -10% damage.",
        RunBonus = p => { p.Stats.PickupRadius *= 1.6f; p.Stats.MoveSpeed *= 1.1f; p.Stats.DamageMult -= 0.1f; },
        TrainText = "Scrounges the tracks: +20% coal from stops.",
        TrainCoalMult = 1.2f,
        Coat = new Color(0.35f, 0.32f, 0.22f), Shirt = new Color(0.5f, 0.45f, 0.35f), HatColor = new Color(0.3f, 0.25f, 0.2f),
    };

    /// <summary>Every character. Add new ones here.</summary>
    public static CharacterDef[] All => new[] { Drifter, Cole, Mercy, Dolly, Bill, Sal, Hattie, Hank };

    public static CharacterDef Find(string id) =>
        Array.Find(All, c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase));
}
