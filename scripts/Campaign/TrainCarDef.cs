using System;

namespace GravedustGulch;

/// <summary>
/// A car on the player's train. Each level costs silver + salvage and improves something.
/// Level 0 = not built yet. Add new cars to <see cref="All"/> (debug: "upgrade &lt;id&gt; &lt;level&gt;").
/// Their effects are read in Campaign (travel, capacity, haul) and Campaign.ApplyRunBonuses (the rider).
/// </summary>
public class TrainCarDef
{
    public string Id;
    public string Name;
    public string Description = "";
    public int StartLevel;
    public int MaxLevel = 3;
    /// <summary>Cost of reaching level L (index L-1).</summary>
    public (int Silver, int Salvage)[] Costs = Array.Empty<(int, int)>();
    /// <summary>What a level gives, for the UI.</summary>
    public Func<int, string> LevelText = _ => "";

    public static readonly TrainCarDef Locomotive = new()
    {
        Id = "locomotive", Name = "Locomotive", StartLevel = 1, MaxLevel = 4,
        Description = "Your iron horse. A better boiler burns less coal per track.",
        Costs = new[] { (0, 0), (60, 25), (120, 50), (200, 90) },
        LevelText = l => $"Travel costs {Math.Round((1 - Campaign.LocoCostMult(l)) * 100)}% less coal",
    };

    public static readonly TrainCarDef Tender = new()
    {
        Id = "tender", Name = "Coal Tender", StartLevel = 1, MaxLevel = 4,
        Description = "Hauls the coal. Bigger tender, more coal on board.",
        Costs = new[] { (0, 0), (40, 20), (90, 40), (160, 70) },
        LevelText = l => $"Holds {Campaign.CoalCapacity(l)} coal",
    };

    public static readonly TrainCarDef Bunk = new()
    {
        Id = "bunk", Name = "Bunk Car", StartLevel = 1, MaxLevel = 4,
        Description = "Where the crew sleeps. More bunks, more hires.",
        Costs = new[] { (0, 0), (50, 25), (100, 50), (180, 80) },
        LevelText = l => $"Room for {Campaign.CrewCapacity(l)} crew",
    };

    public static readonly TrainCarDef Armory = new()
    {
        Id = "armory", Name = "Armory Car", StartLevel = 0, MaxLevel = 3,
        Description = "Gun racks and a grinding wheel. Every rider hits harder.",
        Costs = new[] { (70, 30), (130, 60), (220, 100) },
        LevelText = l => $"+{l * 8}% damage on every stop",
    };

    public static readonly TrainCarDef Infirmary = new()
    {
        Id = "infirmary", Name = "Infirmary Car", StartLevel = 0, MaxLevel = 3,
        Description = "Cots, bandages and a jug of something strong.",
        Costs = new[] { (60, 30), (120, 55), (200, 90) },
        LevelText = l => $"+{l * 15} max health on every stop",
    };

    public static readonly TrainCarDef SaloonCar = new()
    {
        Id = "saloon", Name = "Saloon Car", StartLevel = 0, MaxLevel = 3,
        Description = "A piano, a bar and a card table. Word gets around: towns pay better.",
        Costs = new[] { (80, 20), (150, 45), (250, 80) },
        LevelText = l => $"+{l * 15}% silver from stops",
    };

    /// <summary>Every car, front to back. Add new ones here.</summary>
    public static TrainCarDef[] All => new[] { Locomotive, Tender, Bunk, Armory, Infirmary, SaloonCar };

    public static TrainCarDef Find(string id) =>
        Array.Find(All, c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase));
}
