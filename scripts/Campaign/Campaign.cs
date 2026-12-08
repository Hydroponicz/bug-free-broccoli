using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace GravedustGulch;

/// <summary>
/// The train journey: resources, where the train is, the crew, train upgrades and which towns
/// you've cleared. Saved to user://campaign.cfg after every change.
///
/// Flow: Hub (train screen) → travel along a track (costs coal) → "Stop the train" at a town =
/// a run there with one crew member → survive to bring the haul (coal, salvage, silver) back,
/// die and it's lost → back to the Hub.
/// </summary>
public static class Campaign
{
    private const string FilePath = "user://campaign.cfg";

    public const int StartCoal = 20, StartSilver = 30, StartSalvage = 10;

    // ---- Saved state ----
    public static int Coal, Silver, Salvage;
    public static string TownId = "gravedust";
    public static string RiderId = "drifter";
    public static readonly List<string> Hired = new();
    public static readonly Dictionary<string, int> Cleared = new();   // town id -> times survived
    public static readonly Dictionary<string, int> CarLevels = new();
    public static int Stops, Wins, Losses, Day = 1;
    /// <summary>Starting gun picked at the train's gun rack (a WeaponFactories key); "" = the rider's own.</summary>
    public static string Loadout = "";

    // ---- The run in progress (not saved: a run is all or nothing) ----
    /// <summary>The town being fought in, or null for a quick run / no run.</summary>
    public static TownDef RunTown { get; private set; }
    public static bool InRun => RunTown != null;
    public static Haul LastHaul { get; private set; }

    public record Haul(bool Survived, int Coal, int Salvage, int Silver, string Town, bool FirstClear, int CoalLostToFullTender);

    public static TownDef Town => TownDef.Find(TownId) ?? TownDef.All[0];
    public static CharacterDef Rider => CharacterDef.Find(RiderId) ?? CharacterDef.Drifter;

    /// <summary>Guns the rider may start a stop with: every ordinary gun plus their own signature gun.</summary>
    public static IEnumerable<UpgradeDatabase.WeaponEntry> LoadoutChoices =>
        UpgradeDatabase.WeaponFactories.Where(w => !w.Signature || w.Key == Rider.StartWeapon);

    /// <summary>The gun the next stop starts with (the loadout if it's allowed for this rider, else their own).</summary>
    public static UpgradeDatabase.WeaponEntry StartWeapon =>
        LoadoutChoices.FirstOrDefault(w => w.Key == Loadout)
        ?? UpgradeDatabase.FindWeapon(Rider.StartWeapon)
        ?? UpgradeDatabase.WeaponFactories[0];
    public static bool HasSave => FileAccess.FileExists(FilePath);

    // ---------------------------------------------------------------- numbers from train cars
    public static int Car(string id) => CarLevels.TryGetValue(id, out int l) ? l : TrainCarDef.Find(id)?.StartLevel ?? 0;
    public static float LocoCostMult(int level) => 1f - 0.12f * (level - 1);
    public static int CoalCapacity(int level) => 30 + 20 * (level - 1);
    public static int CrewCapacity(int level) => 2 + level;
    public static int CoalCap => CoalCapacity(Car("tender"));
    public static int CrewCap => CrewCapacity(Car("bunk"));

    /// <summary>Hired crew who are NOT riding out (their train passives apply).</summary>
    public static IEnumerable<CharacterDef> OnTrain =>
        Hired.Where(id => id != RiderId).Select(CharacterDef.Find).Where(c => c != null);

    public static float TravelMult => LocoCostMult(Car("locomotive")) * OnTrain.Aggregate(1f, (m, c) => m * c.TrainTravelCostMult);
    public static int TravelCost(int baseCoal) => Mathf.Max(1, Mathf.CeilToInt(baseCoal * TravelMult));
    public static float CoalMult => OnTrain.Aggregate(1f, (m, c) => m * c.TrainCoalMult);
    public static float SalvageMult => OnTrain.Aggregate(1f, (m, c) => m * c.TrainSalvageMult);
    public static float SilverMult => (1f + 0.15f * Car("saloon")) * OnTrain.Aggregate(1f, (m, c) => m * c.TrainSilverMult);

    // ---------------------------------------------------------------- save / load
    /// <param name="save">False = just set up a fresh journey in memory (the title screen before anyone boards).</param>
    public static void NewGame(bool save = true)
    {
        Coal = StartCoal; Silver = StartSilver; Salvage = StartSalvage;
        TownId = "gravedust"; RiderId = "drifter";
        Hired.Clear(); Hired.Add("drifter"); Hired.Add("cole");
        Cleared.Clear(); CarLevels.Clear();
        foreach (var c in TrainCarDef.All) CarLevels[c.Id] = c.StartLevel;
        Stops = Wins = Losses = 0; Day = 1;
        Loadout = "";
        RunTown = null;
        LastHaul = null;
        if (save) Save();
    }

    public static bool Load()
    {
        var cfg = new ConfigFile();
        if (cfg.Load(FilePath) != Error.Ok) return false;
        const string s = "campaign";
        Coal = (int)cfg.GetValue(s, "coal", StartCoal);
        Silver = (int)cfg.GetValue(s, "silver", StartSilver);
        Salvage = (int)cfg.GetValue(s, "salvage", StartSalvage);
        TownId = (string)cfg.GetValue(s, "town", "gravedust");
        RiderId = (string)cfg.GetValue(s, "rider", "drifter");
        Stops = (int)cfg.GetValue(s, "stops", 0);
        Wins = (int)cfg.GetValue(s, "wins", 0);
        Losses = (int)cfg.GetValue(s, "losses", 0);
        Day = (int)cfg.GetValue(s, "day", 1);
        Loadout = (string)cfg.GetValue(s, "loadout", "");
        Hired.Clear();
        Hired.AddRange(((string)cfg.GetValue(s, "hired", "drifter,cole")).Split(',', StringSplitOptions.RemoveEmptyEntries).Where(id => CharacterDef.Find(id) != null));
        if (Hired.Count == 0) Hired.Add("drifter");
        ReadPairs((string)cfg.GetValue(s, "cleared", ""), Cleared);
        CarLevels.Clear();
        foreach (var c in TrainCarDef.All) CarLevels[c.Id] = c.StartLevel;
        ReadPairs((string)cfg.GetValue(s, "cars", ""), CarLevels);
        if (TownDef.Find(TownId) == null) TownId = "gravedust";
        if (!Hired.Contains(RiderId)) RiderId = Hired[0];
        return true;
    }

    public static void Save()
    {
        var cfg = new ConfigFile();
        const string s = "campaign";
        cfg.SetValue(s, "coal", Coal);
        cfg.SetValue(s, "silver", Silver);
        cfg.SetValue(s, "salvage", Salvage);
        cfg.SetValue(s, "town", TownId);
        cfg.SetValue(s, "rider", RiderId);
        cfg.SetValue(s, "hired", string.Join(",", Hired));
        cfg.SetValue(s, "cleared", string.Join(",", Cleared.Select(kv => $"{kv.Key}:{kv.Value}")));
        cfg.SetValue(s, "cars", string.Join(",", CarLevels.Select(kv => $"{kv.Key}:{kv.Value}")));
        cfg.SetValue(s, "stops", Stops);
        cfg.SetValue(s, "wins", Wins);
        cfg.SetValue(s, "losses", Losses);
        cfg.SetValue(s, "day", Day);
        cfg.SetValue(s, "loadout", Loadout);
        cfg.Save(FilePath);
    }

    private static void ReadPairs(string text, Dictionary<string, int> into)
    {
        if (into != CarLevels) into.Clear();
        foreach (var pair in text.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = pair.Split(':');
            if (kv.Length == 2 && int.TryParse(kv[1], out int n)) into[kv[0]] = n;
        }
    }

    /// <summary>Load the save, or set up a fresh journey in memory without saving (for showing the train).</summary>
    public static void LoadOrFresh()
    {
        if (!Load()) NewGame(save: false);
    }

    /// <summary>The last stop's result, once (then forgotten).</summary>
    public static Haul TakeLastHaul()
    {
        var h = LastHaul;
        LastHaul = null;
        return h;
    }

    /// <summary>Load the save, or start a new journey if there isn't one.</summary>
    public static void LoadOrNew()
    {
        if (!Load()) NewGame();
    }

    // ---------------------------------------------------------------- actions (return an error, or null)
    public static string Travel(string toId)
    {
        var link = TownDef.Neighbours(TownId).FirstOrDefault(n => n.Town?.Id == toId);
        if (link.Town == null) return "No track runs there from here.";
        int cost = TravelCost(link.Coal);
        if (Coal < cost) return $"Not enough coal: need {cost}, have {Coal}. Stop here and fight for more.";
        Coal -= cost;
        TownId = toId;
        Day++;
        Save();
        return null;
    }

    public static bool CanHire(CharacterDef c, out string why)
    {
        why = null;
        if (Hired.Contains(c.Id)) { why = "Already on the crew."; return false; }
        if (c.RecruitTown != null && !Cleared.ContainsKey(c.RecruitTown)) { why = $"Clear {TownDef.Find(c.RecruitTown)?.Name} to meet them."; return false; }
        if (Hired.Count >= CrewCap) { why = "No free bunks. Upgrade the Bunk Car."; return false; }
        if (Silver < c.HireCost) { why = $"Need ${c.HireCost} silver."; return false; }
        return true;
    }

    public static string Hire(string id)
    {
        var c = CharacterDef.Find(id);
        if (c == null) return "Nobody by that name.";
        if (!CanHire(c, out var why)) return why;
        Silver -= c.HireCost;
        Hired.Add(c.Id);
        Save();
        return null;
    }

    public static string Dismiss(string id)
    {
        if (!Hired.Contains(id)) return "Not on the crew.";
        if (Hired.Count <= 1) return "Someone has to drive the train.";
        Hired.Remove(id);
        if (RiderId == id) RiderId = Hired[0];
        Save();
        return null;
    }

    public static string SetRider(string id)
    {
        if (!Hired.Contains(id)) return "Hire them first.";
        RiderId = id;
        Save();
        return null;
    }

    /// <summary>Pick the starting gun ("" or the rider's own gun = use the rider's own).</summary>
    public static string SetLoadout(string key)
    {
        key ??= "";
        if (key != "" && LoadoutChoices.All(w => w.Key != key)) return "That gun isn't on the rack for this rider.";
        Loadout = key == Rider.StartWeapon ? "" : key;
        Save();
        return null;
    }

    public static (int Silver, int Salvage)? UpgradeCost(TrainCarDef car)
    {
        int l = Car(car.Id);
        if (l >= car.MaxLevel) return null;
        return car.Costs[Mathf.Clamp(l, 0, car.Costs.Length - 1)];
    }

    public static string Upgrade(string id)
    {
        var car = TrainCarDef.Find(id);
        if (car == null) return "No such car.";
        var cost = UpgradeCost(car);
        if (cost == null) return "Already fully upgraded.";
        if (Silver < cost.Value.Silver || Salvage < cost.Value.Salvage) return $"Need ${cost.Value.Silver} silver and {cost.Value.Salvage} salvage.";
        Silver -= cost.Value.Silver;
        Salvage -= cost.Value.Salvage;
        CarLevels[id] = Car(id) + 1;
        Coal = Mathf.Min(Coal, CoalCap);
        Save();
        return null;
    }

    // ---------------------------------------------------------------- runs
    /// <summary>Stop the train at the current town: the next run is fought there.</summary>
    public static void BeginStop()
    {
        RunTown = Town;
        LastHaul = null;
    }

    /// <summary>Forget the run without a haul (quit to title, quick runs).</summary>
    public static void CancelRun() => RunTown = null;

    /// <summary>Rider's own bonus + crew left on the train + train cars. Called at the start of a stop.</summary>
    public static void ApplyRunBonuses(Player p)
    {
        Rider.RunBonus(p);
        foreach (var c in OnTrain) c.TrainBonus(p);
        p.Stats.DamageMult += 0.08f * Car("armory");
        if (Car("infirmary") > 0) p.AddMaxHealth(15 * Car("infirmary"));
        p.Heal(p.Stats.MaxHealth);
    }

    /// <summary>End of a stop: bank the haul if they survived, lose it if not. Saves.</summary>
    public static Haul FinishRun(bool survived, Player p)
    {
        var town = RunTown ?? Town;
        RunTown = null;
        Stops++;
        if (!survived)
        {
            Losses++;
            Save();
            return LastHaul = new Haul(false, 0, 0, 0, town.Name, false, 0);
        }
        Wins++;
        bool first = !Cleared.ContainsKey(town.Id);
        Cleared[town.Id] = (Cleared.TryGetValue(town.Id, out int n) ? n : 0) + 1;
        float repeat = first ? 1f : 0.6f; // towns you've cleared before have less left to take
        float kindCoal = town.Kind == TownKind.CoalDepot ? 1.5f : 1f;
        float kindSalvage = town.Kind is TownKind.Mining or TownKind.Ghost ? 1.5f : 1f;

        int coal = Mathf.RoundToInt((town.Coal * kindCoal * repeat + p.RunCoal) * CoalMult);
        int salvage = Mathf.RoundToInt((town.Salvage * kindSalvage * repeat + p.RunSalvage) * SalvageMult);
        int silver = Mathf.RoundToInt(p.Money * SilverMult);
        int room = CoalCap - Coal;
        int lost = Mathf.Max(0, coal - room);
        Coal += coal - lost;
        Salvage += salvage;
        Silver += silver;
        Save();
        return LastHaul = new Haul(true, coal - lost, salvage, silver, town.Name, first, lost);
    }

    public static string Summary() =>
        $"Day {Day} at {Town.Name}. Coal {Coal}/{CoalCap}, silver ${Silver}, salvage {Salvage}. " +
        $"Crew {Hired.Count}/{CrewCap}, rider {Rider.Name}. Stops {Stops} ({Wins} survived, {Losses} lost).";
}
