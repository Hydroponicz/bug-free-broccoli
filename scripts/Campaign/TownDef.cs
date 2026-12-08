using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace GravedustGulch;

public enum TownKind { Frontier, Mining, CoalDepot, Boomtown, Ghost, Fort }

/// <summary>
/// A stop on the railroad. Towns sit on the world map (MapPos is 0..1 across the map) and are joined
/// by <see cref="Tracks"/>. Stopping at a town is a run: survive RunMinutes at its Danger level and
/// bring the haul back to the train. Add towns to All and tracks to Tracks (ids are lowercase).
/// </summary>
public class TownDef
{
    public string Id;
    public string Name;
    public string Blurb = "";
    public TownKind Kind;
    public Vector2 MapPos;
    /// <summary>1-5. Zombie health and spawn pressure.</summary>
    public int Danger = 1;
    public float RunMinutes = 10f;
    /// <summary>Reward for surviving (scaled by Kind, Danger and train bonuses).</summary>
    public int Coal = 10, Salvage = 5;

    public float HpMult => 1f + (Danger - 1) * 0.35f;
    public float SpawnMult => 1f + (Danger - 1) * 0.2f;
    public float RunSeconds => RunMinutes * 60f;

    public string KindText => Kind switch
    {
        TownKind.Mining => "Mining town: extra salvage",
        TownKind.CoalDepot => "Coal depot: extra coal",
        TownKind.Boomtown => "Boomtown: zombies drop more silver",
        TownKind.Ghost => "Ghost town: quiet... too quiet",
        TownKind.Fort => "Army fort: the end of the line",
        _ => "Frontier town",
    };

    public static readonly TownDef[] All =
    {
        new() { Id = "gravedust", Name = "Gravedust Gulch", Kind = TownKind.Frontier, MapPos = new(0.12f, 0.55f), Danger = 1, RunMinutes = 8, Coal = 10, Salvage = 6,
                Blurb = "Home. The cemetery's emptied out and nobody's resting easy." },
        new() { Id = "coffincreek", Name = "Coffin Creek", Kind = TownKind.Frontier, MapPos = new(0.28f, 0.32f), Danger = 1, RunMinutes = 8, Coal = 12, Salvage = 8,
                Blurb = "A burned-out mission and a river full of floating pine boxes." },
        new() { Id = "drybones", Name = "Dry Bones", Kind = TownKind.Ghost, MapPos = new(0.30f, 0.78f), Danger = 2, RunMinutes = 6, Coal = 8, Salvage = 14,
                Blurb = "Abandoned years before the dead rose. Good pickings for scavengers." },
        new() { Id = "silverhollow", Name = "Silver Hollow", Kind = TownKind.Mining, MapPos = new(0.47f, 0.22f), Danger = 2, RunMinutes = 10, Coal = 12, Salvage = 20,
                Blurb = "The mine went deep. Something down there came up." },
        new() { Id = "brimstone", Name = "Brimstone", Kind = TownKind.CoalDepot, MapPos = new(0.50f, 0.58f), Danger = 3, RunMinutes = 10, Coal = 30, Salvage = 10,
                Blurb = "Coal yards, a water tower, and a saloon with no doors left." },
        new() { Id = "lonesome", Name = "Lonesome Pass", Kind = TownKind.Frontier, MapPos = new(0.66f, 0.38f), Danger = 3, RunMinutes = 12, Coal = 18, Salvage = 16,
                Blurb = "A one-street town in a canyon. Only one way in and out." },
        new() { Id = "deadmans", Name = "Dead Man's Junction", Kind = TownKind.Boomtown, MapPos = new(0.70f, 0.74f), Danger = 4, RunMinutes = 12, Coal = 22, Salvage = 18,
                Blurb = "Where three lines meet. The bank vault's still full, if you can reach it." },
        new() { Id = "widowspeak", Name = "Widow's Peak", Kind = TownKind.Mining, MapPos = new(0.84f, 0.20f), Danger = 4, RunMinutes = 14, Coal = 20, Salvage = 30,
                Blurb = "Snow on the peaks and graves in every yard." },
        new() { Id = "perdition", Name = "Fort Perdition", Kind = TownKind.Fort, MapPos = new(0.90f, 0.55f), Danger = 5, RunMinutes = 15, Coal = 40, Salvage = 40,
                Blurb = "The last army post on the line. Nobody's answered the telegraph in weeks." },
    };

    /// <summary>Railroad: (from, to, coal cost before train bonuses).</summary>
    public static readonly (string A, string B, int Coal)[] Tracks =
    {
        ("gravedust", "coffincreek", 6), ("gravedust", "drybones", 6),
        ("coffincreek", "silverhollow", 8), ("coffincreek", "brimstone", 9), ("drybones", "brimstone", 8),
        ("silverhollow", "lonesome", 9), ("brimstone", "lonesome", 8), ("brimstone", "deadmans", 9),
        ("lonesome", "widowspeak", 10), ("lonesome", "perdition", 12), ("deadmans", "perdition", 11),
        ("widowspeak", "perdition", 10),
    };

    public static TownDef Find(string id) =>
        Array.Find(All, t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Towns one track away, with the base coal cost.</summary>
    public static IEnumerable<(TownDef Town, int Coal)> Neighbours(string id) =>
        Tracks.Where(t => t.A == id || t.B == id).Select(t => (Find(t.A == id ? t.B : t.A), t.Coal));
}
