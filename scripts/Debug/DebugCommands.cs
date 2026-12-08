using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Every debug console command lives here.
///
/// RULE FOR THIS PROJECT: whenever a feature is added or changed (weapon, perk, zombie, pickup,
/// event, system, setting...), add or update commands here, add a quick action if it's handy,
/// and update docs/DEBUG.md. Weapons, perks, zombie types and player stats are read from their
/// registries automatically (UpgradeDatabase, EnemyDef.All, PlayerStats), so adding one of
/// those makes it show up in give/perk/spawn/set and in Tab-completion with no extra work.
/// </summary>
public static class DebugCommands
{
    /// <summary>Buttons on the right side of the console: (label, command it runs).</summary>
    public static readonly (string Label, string Command)[] QuickActions =
    {
        ("God mode", "god"),
        ("X-ray", "xray"),
        ("X-ray + HP", "xray labels"),
        ("Heal full", "heal"),
        ("+1 Level", "level 1"),
        ("+5 Levels", "level 5"),
        ("All weapons", "give all"),
        ("Max weapons", "maxweapons"),
        ("All perks", "perk all"),
        ("Magnet gold", "magnet"),
        ("+$100", "money 100"),
        ("Trader here", "trader here"),
        ("Open shop", "shop"),
        ("Spawn horde", "horde"),
        ("Spawn boss", "spawn undertaker"),
        ("10 Miners", "spawn miner 10"),
        ("Kill all", "killall"),
        ("Bars always/hit", "healthbars cycle"),
        ("Clear corpses", "corpses clear"),
        ("Drop gold x20", "drop nugget 20"),
        ("Spawning on/off", "spawning"),
        ("Go to saloon", "goto saloon"),
        ("Skip +1 min", "skip 60"),
        ("Slow-mo x0.2", "timescale 0.2"),
        ("Speed x1", "timescale 1"),
        ("Speed x3", "timescale 3"),
        ("Stats overlay", "overlay"),
        ("Camera: shoulder/classic", "camera toggle"),
        ("Fire cone off", "firecone off"),
        ("Fire cone 50", "firecone 50"),
        ("Almanac", "almanac"),
        ("Walk the train", "train"),
        ("Talk to Pete", "hub use stoker"),
        ("Train ledger", "train ledger"),
        ("Title screen", "train title"),
        ("Ride as Tiny", "rider tiny"),
        ("+100 resources", "res all 100"),
        ("Hire everyone", "hire all"),
        ("Max the train", "upgrade all max"),
        ("Mute sound", "sound mute"),
        ("Options", "options"),
        ("Restart run", "restart"),
    };

    private static string Ok(string s) => $"[color={DebugConsole.COk}]{s}[/color]";
    private static string Err(string s) => $"[color={DebugConsole.CErr}]{s}[/color]";
    private static string Dim(string s) => $"[color={DebugConsole.CDim}]{s}[/color]";

    private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    private static int I(string s) => int.Parse(s, CultureInfo.InvariantCulture);
    private static string Arg(string[] a, int i, string fallback = null) => i < a.Length ? a[i] : fallback;
    private static bool? OnOff(string s) => s?.ToLowerInvariant() switch
    {
        "on" or "1" or "true" or "yes" => true,
        "off" or "0" or "false" or "no" => false,
        _ => null,
    };

    private static IEnumerable<string> WeaponKeys => UpgradeDatabase.WeaponFactories.Select(w => w.Key);
    private static IEnumerable<string> PerkIds => UpgradeDatabase.Passives.Select(p => p.Id);
    private static IEnumerable<string> EnemyKeys => EnemyDef.All.Select(e => e.Key);
    private static IEnumerable<FieldInfo> StatFields =>
        typeof(PlayerStats).GetFields(BindingFlags.Public | BindingFlags.Instance);

    public static void Register(DebugConsole c, Main m)
    {
        // ------------------------------------------------------------ General
        c.Add(new DebugCommand
        {
            Name = "help", Category = "General", Usage = "[command]",
            Description = "List all commands, or explain one command.",
            Suggest = i => i == 0 ? c.Commands.Keys : null,
            Run = a =>
            {
                if (a.Length > 0)
                {
                    if (!c.Commands.TryGetValue(a[0], out var one)) return Err($"No command '{a[0]}'.");
                    return $"[color={DebugConsole.CCmd}]{one.Name}[/color] [color={DebugConsole.CArg}]{DebugConsole.Escape(one.Usage)}[/color]\n  {one.Description}";
                }
                var lines = new List<string> { Dim("<required>  [optional]   Chain commands with ;   e.g.  god; give all; spawn miner 20") };
                foreach (var group in c.Ordered.GroupBy(x => x.Category))
                {
                    lines.Add($"[b][color={DebugConsole.CCmd}]== {group.Key} ==[/color][/b]");
                    foreach (var cmd in group)
                        lines.Add($"  [color={DebugConsole.CCmd}]{cmd.Name}[/color] [color={DebugConsole.CArg}]{DebugConsole.Escape(cmd.Usage)}[/color]  {Dim("- " + cmd.Description)}");
                }
                return string.Join("\n", lines);
            },
        });
        c.Add(new DebugCommand
        {
            Name = "version", Category = "General", Description = "Show the game, Godot and .NET versions.",
            Run = _ => Ok($"Gravedust Gulch v{GameVersion.Current}  |  Godot {Engine.GetVersionInfo()["string"]}  |  .NET {System.Environment.Version}" +
                          $"  |  {(OS.IsDebugBuild() ? "debug" : "release")} build"),
        });
        c.Add(new DebugCommand { Name = "clear", Category = "General", Description = "Clear the console output.", Run = _ => { c.Clear(); return null; } });
        c.Add(new DebugCommand
        {
            Name = "overlay", Category = "General", Usage = "[on|off]",
            Description = "Show FPS, timings, zombie count, player position etc. (also F3).",
            Suggest = i => i == 0 ? new[] { "on", "off" } : null,
            Run = a => { c.SetOverlay(OnOff(Arg(a, 0)) ?? !DebugConsole.OverlayVisible); return Ok($"Overlay {(DebugConsole.OverlayVisible ? "on" : "off")}"); },
        });
        c.Add(new DebugCommand
        {
            Name = "list", Category = "General", Usage = "<weapons|perks|zombies|stats|wares|crew|towns|cars>",
            Description = "List the ids you can use with give / perk / spawn / set / restock.",
            Suggest = i => i == 0 ? new[] { "weapons", "perks", "zombies", "stats", "wares", "crew", "towns", "cars" } : null,
            Run = a => Arg(a, 0, "")?.ToLowerInvariant() switch
            {
                "weapons" => string.Join("\n", UpgradeDatabase.WeaponFactories.Select(w => $"  {w.Key,-12} {w.Name} - {w.Description}")),
                "perks" => string.Join("\n", UpgradeDatabase.Passives.Select(p => $"  {p.Id,-12} {p.Title} ({p.Text}, max {p.MaxLevel})")),
                "zombies" => string.Join("\n", EnemyDef.All.Select(e => $"  {e.Key,-12} {e.Name}  hp {e.MaxHp}  speed {e.Speed}  dmg {e.Damage}")),
                "crew" => string.Join("\n", CharacterDef.All.Select(ch => $"  {ch.Id,-8} {ch.Name} ({ch.Title}) - ${ch.HireCost}{(ch.RecruitTown != null ? $", after clearing {ch.RecruitTown}" : "")}{(Campaign.Hired.Contains(ch.Id) ? "  [hired]" : "")}")),
                "towns" => string.Join("\n", TownDef.All.Select(t => $"  {t.Id,-13} {t.Name} - danger {t.Danger}, {t.RunMinutes:0} min, {t.Kind}{(Campaign.Cleared.ContainsKey(t.Id) ? "  [cleared]" : "")}{(t.Id == Campaign.TownId ? "  <- train" : "")}")),
                "cars" => string.Join("\n", TrainCarDef.All.Select(cd => $"  {cd.Id,-11} {cd.Name} - Lv {Campaign.Car(cd.Id)}/{cd.MaxLevel}")),
                "wares" => string.Join("\n", TraderStock.Catalogue.Select(w => $"  {w.Id,-14} {w.Name} - ${w.BasePrice} base (visit {w.MinVisit}+) - {w.Description}")),
                "stats" => string.Join("\n", StatFields.Select(f => $"  {f.Name.ToLowerInvariant(),-16} = {f.GetValue(m.Player.Stats)}")),
                _ => Err("Use: list weapons | perks | zombies | stats | wares"),
            },
        });

        // ------------------------------------------------------------ Player
        c.Add(new DebugCommand
        {
            Name = "god", Category = "Player", Usage = "[on|off]", Description = "Invincibility toggle.",
            Suggest = i => i == 0 ? new[] { "on", "off" } : null,
            Run = a => { m.Player.GodMode = OnOff(Arg(a, 0)) ?? !m.Player.GodMode; return Ok($"God mode {(m.Player.GodMode ? "ON" : "off")}"); },
        });
        c.Add(new DebugCommand
        {
            Name = "heal", Category = "Player", Usage = "[amount]", Description = "Heal (full if no amount).",
            Run = a => { m.Player.Heal(a.Length > 0 ? F(a[0]) : m.Player.Stats.MaxHealth); return Ok($"HP {m.Player.Health:0}/{m.Player.Stats.MaxHealth:0}"); },
        });
        c.Add(new DebugCommand
        {
            Name = "damage", Category = "Player", Usage = "<amount>", Description = "Hurt yourself (tests armor, hit flash, death).",
            Run = a => { bool g = m.Player.GodMode; m.Player.GodMode = false; m.Player.TakeDamage(F(a[0])); m.Player.GodMode = g; return Ok($"HP {m.Player.Health:0}"); },
        });
        c.Add(new DebugCommand { Name = "die", Category = "Player", Description = "Die right now (tests game over).", Run = _ => { m.Player.Kill(); return Ok("You died."); } });
        c.Add(new DebugCommand
        {
            Name = "level", Category = "Player", Usage = "[count] [skip]",
            Description = "Gain levels (default 1). Add 'skip' to level up without picking rewards.",
            Suggest = i => i == 1 ? new[] { "skip" } : null,
            Run = a =>
            {
                int n = a.Length > 0 ? I(a[0]) : 1;
                var p = m.Player;
                for (int i = 0; i < n; i++) p.AddXp((p.XpToNext - p.Xp) / p.Stats.XpMult + 0.01f);
                if (Arg(a, 1) == "skip") p.PendingLevelUps = 0;
                return Ok($"Now level {p.Level}" + (p.PendingLevelUps > 0 ? $" ({p.PendingLevelUps} reward picks waiting - close console to choose)" : ""));
            },
        });
        c.Add(new DebugCommand
        {
            Name = "xp", Category = "Player", Usage = "<amount>", Description = "Add experience (affected by XP multiplier).",
            Run = a => { m.Player.AddXp(F(a[0])); return Ok($"Level {m.Player.Level}, xp {m.Player.Xp:0}/{m.Player.XpToNext:0}"); },
        });
        c.Add(new DebugCommand
        {
            Name = "set", Category = "Player", Usage = "<stat> <value>",
            Description = "Set any player stat, e.g. 'set movespeed 15'. See 'list stats'.",
            Suggest = i => i == 0 ? StatFields.Select(f => f.Name.ToLowerInvariant()) : null,
            Run = a =>
            {
                var field = StatFields.FirstOrDefault(f => f.Name.Equals(Arg(a, 0, ""), StringComparison.OrdinalIgnoreCase));
                if (field == null) return Err("Unknown stat. Try 'list stats'.");
                object value = field.FieldType == typeof(int) ? I(a[1]) : F(a[1]);
                field.SetValue(m.Player.Stats, value);
                if (field.Name == nameof(PlayerStats.MaxHealth)) m.Player.Heal(0); // clamp
                return Ok($"{field.Name} = {value}");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "tp", Category = "Player", Usage = "<x> <z>", Description = $"Teleport (arena is -{Arena.HalfSize} to {Arena.HalfSize}). 'tp 0 0' = town.",
            Run = a =>
            {
                m.Player.GlobalPosition = new Vector3(F(a[0]), 1f, F(a[1]));
                m.Player.Rig?.SnapToTarget();
                return Ok($"Teleported to {a[0]}, {a[1]}");
            },
        });

        // ------------------------------------------------------------ Weapons & perks
        c.Add(new DebugCommand
        {
            Name = "give", Category = "Weapons & Perks", Usage = "<weapon|all>",
            Description = "Give a weapon (or +1 level if you already have it). Ignores the slot limit.",
            Suggest = i => i == 0 ? WeaponKeys.Append("all") : null,
            Run = a =>
            {
                var key = Arg(a, 0, "");
                var entries = key == "all"
                    ? UpgradeDatabase.WeaponFactories.Where(w => m.Player.Weapons.All(o => o.GetType() != w.Type)).ToArray()
                    : new[] { UpgradeDatabase.FindWeapon(key) };
                if (entries.Length > 0 && entries[0] == null) return Err($"No weapon '{key}'. Try 'list weapons'.");
                foreach (var e in entries) UpgradeDatabase.GiveWeapon(m.Player, e, m.Enemies, m.World);
                return Ok(entries.Length == 0 ? "You already have every weapon." : $"Gave: {string.Join(", ", entries.Select(e => e.Name))}");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "quickdraw", Category = "Weapons & Perks", Usage = "[on|off]",
            Description = "Peacemaker draw / aim / fire / fan-the-hammer / holster-spin animation. 'off' = gun stays in hand (old style). Tip: 'timescale 0.2' to watch it in slow motion.",
            Suggest = i => i == 0 ? new[] { "on", "off" } : null,
            Run = a => { Revolver.Animated = OnOff(Arg(a, 0)) ?? !Revolver.Animated; return Ok($"Peacemaker animation {(Revolver.Animated ? "on" : "OFF")}"); },
        });
        c.Add(new DebugCommand
        {
            Name = "weaponlevel", Category = "Weapons & Perks", Usage = "<weapon> <level>",
            Description = "Raise a weapon to a level (gives it if missing).",
            Suggest = i => i == 0 ? WeaponKeys : null,
            Run = a =>
            {
                var entry = UpgradeDatabase.FindWeapon(Arg(a, 0, ""));
                if (entry == null) return Err("Unknown weapon. Try 'list weapons'.");
                int target = I(a[1]);
                var w = m.Player.Weapons.Find(x => x.GetType() == entry.Type) ?? UpgradeDatabase.GiveWeapon(m.Player, entry, m.Enemies, m.World);
                while (w.Level < target && !w.IsMaxed) w.LevelUp();
                return Ok($"{w.DisplayName} is level {w.Level}/{w.MaxLevel}" + (target < w.Level ? Dim(" (levels can't go down)") : ""));
            },
        });
        c.Add(new DebugCommand
        {
            Name = "maxweapons", Category = "Weapons & Perks", Description = "Max out every weapon you own.",
            Run = _ => { foreach (var w in m.Player.Weapons) while (!w.IsMaxed) w.LevelUp(); return Ok("All owned weapons maxed."); },
        });
        c.Add(new DebugCommand
        {
            Name = "perk", Category = "Weapons & Perks", Usage = "<perk|all> [levels]",
            Description = "Give perk levels (default 1). 'perk all 5' maxes everything.",
            Suggest = i => i == 0 ? PerkIds.Append("all") : null,
            Run = a =>
            {
                int n = a.Length > 1 ? I(a[1]) : 1;
                var key = Arg(a, 0, "");
                var perks = key == "all" ? UpgradeDatabase.Passives : new[] { UpgradeDatabase.FindPassive(key) };
                if (perks[0] == null) return Err($"No perk '{key}'. Try 'list perks'.");
                int given = 0;
                foreach (var p in perks)
                    for (int i = 0; i < n; i++)
                        if (UpgradeDatabase.ApplyPassive(m.Player, p)) given++;
                return Ok($"Applied {given} perk level(s).");
            },
        });

        // ------------------------------------------------------------ Zombies
        c.Add(new DebugCommand
        {
            Name = "spawn", Category = "Zombies", Usage = "<type> [count]",
            Description = "Spawn zombies around you, scaled to the current time.",
            Suggest = i => i == 0 ? EnemyKeys : null,
            Run = a =>
            {
                var def = EnemyDef.Find(Arg(a, 0, ""));
                if (def == null) return Err($"No zombie '{Arg(a, 0, "")}'. Types: {string.Join(", ", EnemyKeys)}");
                int n = Mathf.Clamp(a.Length > 1 ? I(a[1]) : 1, 1, 500);
                for (int i = 0; i < n; i++) m.Spawner.SpawnOne(def, m.RunTime / 60f, def.IsBoss ? 18f : 14f);
                return Ok($"Spawned {n} x {def.Name}");
            },
        });
        c.Add(new DebugCommand { Name = "horde", Category = "Zombies", Description = "Trigger the ring-of-zombies event now.", Run = _ => { m.Spawner.SpawnHorde(m.RunTime / 60f); return Ok("The dead are rising!"); } });
        c.Add(new DebugCommand { Name = "killall", Category = "Zombies", Description = "Kill every zombie (drops loot, counts as kills).", Run = _ => Ok($"Killed {m.Enemies.KillAll()} zombies.") });
        c.Add(new DebugCommand
        {
            Name = "spawning", Category = "Zombies", Usage = "[on|off]", Description = "Turn automatic spawning on/off (great for testing in peace).",
            Suggest = i => i == 0 ? new[] { "on", "off" } : null,
            Run = a => { m.Spawner.Enabled = OnOff(Arg(a, 0)) ?? !m.Spawner.Enabled; return Ok($"Spawning {(m.Spawner.Enabled ? "on" : "OFF")}"); },
        });
        c.Add(new DebugCommand
        {
            Name = "maxzombies", Category = "Zombies", Usage = "<count>", Description = $"Zombie cap for automatic spawning (performance testing).",
            Run = a => { m.Spawner.MaxEnemies = I(a[0]); return Ok($"Max zombies = {m.Spawner.MaxEnemies}"); },
        });

        c.Add(new DebugCommand
        {
            Name = "xray", Category = "Zombies", Usage = "[on|off|labels]",
            Description = "See every zombie (and Doc's wagon) through walls, colour-coded by type. 'labels' adds name + HP.",
            Suggest = i => i == 0 ? new[] { "on", "off", "labels" } : null,
            Run = a =>
            {
                var arg = Arg(a, 0)?.ToLowerInvariant();
                if (arg == "labels") { XRay.Enabled = true; XRay.Labels = !XRay.Labels; }
                else { XRay.Enabled = OnOff(arg) ?? !XRay.Enabled; if (!XRay.Enabled) XRay.Labels = false; }
                m.Enemies.RefreshXray();
                m.Traders.Current?.SetXray(XRay.Enabled);
                string legend = string.Join("  ", EnemyDef.All.Select(d => $"[color=#{d.XrayColor.ToHtml(false)}]{d.Name}[/color]")) + "  [color=#4de6ff]Trader[/color]";
                return Ok($"X-ray {(XRay.Enabled ? "ON" : "off")}{(XRay.Labels ? " with labels" : "")}") + (XRay.Enabled ? "\n  " + legend : "");
            },
        });

        c.Add(new DebugCommand
        {
            Name = "paths", Category = "Zombies", Usage = "[on|off|info]",
            Description = "Zombie pathfinding (flow field around buildings/through doors). 'off' = old walk-straight behaviour, for comparison.",
            Suggest = i => i == 0 ? new[] { "on", "off", "info" } : null,
            Run = a =>
            {
                var f = m.Enemies.Flow;
                if (f == null) return Err("No flow field.");
                if (Arg(a, 0) == "info")
                    return Ok($"Flow field {(f.Enabled ? "on" : "OFF")}: {f.Size}x{f.Size} cells, {f.BlockedCount} blocked, " +
                              $"recomputed {f.ComputeCount} times, last took {f.LastComputeMs:0.00} ms. Walking distance from you to (0,0): {f.DistanceAt(Vector3.Zero):0.0} m");
                f.Enabled = OnOff(Arg(a, 0)) ?? !f.Enabled;
                return Ok($"Pathfinding {(f.Enabled ? "on" : "OFF")}");
            },
        });

        // ------------------------------------------------------------ Trader & money
        c.Add(new DebugCommand
        {
            Name = "money", Category = "Trader & Money", Usage = "<amount>",
            Description = "Add silver dollars (negative to remove).",
            Suggest = i => i == 0 ? new[] { "50", "100", "500" } : null,
            Run = a => { m.Player.AddMoney(I(a[0])); return Ok($"Purse: ${m.Player.Money}"); },
        });
        c.Add(new DebugCommand
        {
            Name = "trader", Category = "Trader & Money", Usage = "[now|here|leave|status|resetprices]",
            Description = "'now' = wagon drives in, 'here' = appears parked next to you, 'leave' = sends it off, 'status' = info incl. purchases and markups, 'resetprices' = forget everything bought this run.",
            Suggest = i => i == 0 ? new[] { "now", "here", "leave", "status", "resetprices" } : null,
            Run = a =>
            {
                var t = m.Traders.Current;
                switch (Arg(a, 0, "status").ToLowerInvariant())
                {
                    case "now": m.Traders.SpawnTrader(); return Ok("Doc's wagon is on its way.");
                    case "here": m.Traders.SpawnTrader(immediate: true); return Ok("Doc is parked nearby. Walk up and press E (or use 'shop').");
                    case "resetprices":
                        m.Traders.Ledger.Reset();
                        if (t != null) t.Rerolls = 0;
                        return Ok("Doc forgets everything you bought: base prices, limits and rerolls reset (new rolls use them).");
                    case "leave":
                        if (t == null) return Err("No trader on the map.");
                        m.Traders.SendAway(); return Ok("Doc rides off.");
                    default:
                        var next = m.Traders.NextVisitTime;
                        string schedule = $"Visits at {string.Join(", ", TraderManager.VisitTimes.Select(s => $"{(int)s / 60}:{(int)s % 60:00}"))}. " +
                                          (next.HasValue ? $"Next at {(int)next.Value / 60}:{(int)next.Value % 60:00}." : "No more visits this run.");
                        var ledger = m.Traders.Ledger;
                        string bought = ledger.TotalThisRun == 0 ? "  Bought this run: nothing" :
                            "  Bought this run: " + string.Join(", ", ledger.RunCounts.Select(kv => $"{kv.Key} x{kv.Value}"));
                        if (t == null) return Ok("No trader on the map. ") + schedule + "\n" + bought;
                        var stock = string.Join("\n", t.Stock.Select(s => $"    {s.Name} - ${s.Price}{(s.Sold ? " (SOLD)" : "")}"));
                        return Ok($"Visit {t.Visit}, {t.State}, leaves in {Mathf.CeilToInt(t.TimeLeft)}s, at ({t.GlobalPosition.X:0}, {t.GlobalPosition.Z:0}). ") +
                               schedule + $"\n  Rerolls used {t.Rerolls}/{TraderStock.MaxRerolls}\n" + bought + "\n  Stock:\n" + stock;
                }
            },
        });
        c.Add(new DebugCommand
        {
            Name = "shop", Category = "Trader & Money",
            Description = "Open Doc's shop right now, wherever you are (brings him in if needed).",
            Run = _ =>
            {
                if (m.StateName != "Playing") return Err("Start a run first (and close any menus).");
                var t = m.Traders.Current;
                if (t == null || t.State != Trader.Phase.Parked) t = m.Traders.SpawnTrader(immediate: true);
                m.OpenShop(t);
                return Ok("Shop opened. Close the console to browse.");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "restock", Category = "Trader & Money", Usage = "[item]",
            Description = "Re-roll Doc's stock for free, or put one specific item on the shelf. See 'list wares'.",
            Suggest = i => i == 0 ? TraderStock.Catalogue.Select(w => w.Id) : null,
            Run = a =>
            {
                var t = m.Traders.Current;
                if (t == null) return Err("No trader on the map. Try 'trader here'.");
                if (a.Length == 0) { t.Stock = TraderStock.Roll(t.Visit, m.Player, new RandomNumberGenerator(), t.Ledger); t.Rerolls = 0; return Ok("Stock re-rolled (and rerolls refilled)."); }
                var ware = TraderStock.Find(a[0]);
                if (ware == null) return Err("Unknown item. Try 'list wares'.");
                t.Stock.Add(TraderStock.MakeItem(ware, t.Visit, t.Ledger)); // debug: ignores the per-visit limit
                return Ok($"Added {ware.Name} to the shelf.");
            },
        });

        // ------------------------------------------------------------ Train & map (campaign)
        void SaveAndRefresh()
        {
            Campaign.Save();
            m.DebugRefreshTrain();
        }
        c.Add(new DebugCommand
        {
            Name = "train", Category = "Train & Map", Usage = "[open|title|ledger|info|reset]",
            Description = "The train journey. 'open' = walk around the train (abandons a stop), 'title' = back to the title screen, 'ledger' = the map/cars/crew panel with tabs, 'info' = resources, crew, map position, 'reset' = wipe the save and start a new journey.",
            Suggest = i => i == 0 ? new[] { "open", "title", "ledger", "info", "reset" } : null,
            Run = a =>
            {
                switch (Arg(a, 0, "open").ToLowerInvariant())
                {
                    case "info":
                        Campaign.LoadOrNew();
                        return Ok(Campaign.Summary()) + "\n" + Dim($"  On the train: {string.Join(", ", Campaign.OnTrain.Select(x => x.Name))}\n" +
                            $"  Travel x{Campaign.TravelMult:0.00} coal, haul: coal x{Campaign.CoalMult:0.00}, salvage x{Campaign.SalvageMult:0.00}, silver x{Campaign.SilverMult:0.00}\n" +
                            $"  Cleared: {(Campaign.Cleared.Count == 0 ? "none" : string.Join(", ", Campaign.Cleared.Select(kv => $"{kv.Key} x{kv.Value}")))}" +
                            (Campaign.InRun ? $"\n  On a stop at {Campaign.RunTown.Name}: picked up {m.Player.RunCoal} coal, {m.Player.RunSalvage} salvage, ${m.Player.Money}" : ""));
                    case "reset":
                        Campaign.NewGame();
                        SaveAndRefresh();
                        return Ok("New journey started (save wiped).");
                    case "title":
                        m.DebugTitle();
                        return Ok("Back to the title screen.");
                    case "ledger":
                        m.DebugOpenPanel("map", true);
                        return Ok("Opened the train ledger (close the console).");
                    default:
                        m.DebugOpenHub();
                        return Ok("All aboard! Walk with WASD, E to use things (close the console).");
                }
            },
        });
        c.Add(new DebugCommand
        {
            Name = "hub", Category = "Train & Map", Usage = "<use|goto|panel|steam|speed> [what]",
            Description = "The walkable train. 'use <key>' = talk to / use something (stoker, a crew id, gunrack, wanted, workbench, coal, logbook, armsbench, medicine, bar, piano), " +
                          "'goto <car>' = step into a car, 'panel <map|train|crew>' = open that panel, 'steam' = full steam ahead, 'speed <m/s>' = how fast the desert rolls by (default 14).",
            Suggest = i => i == 0 ? new[] { "use", "goto", "panel", "steam", "speed" }
                : i == 1 ? (m.Train?.DebugKeys ?? Enumerable.Empty<string>()).Concat(TrainCarDef.All.Select(x => x.Id)).Concat(new[] { "map", "train", "crew" }).Distinct()
                : null,
            Run = a =>
            {
                string sub = Arg(a, 0, "").ToLowerInvariant();
                if (sub == "panel") { m.DebugOpenPanel(Arg(a, 1, "map").ToLowerInvariant(), false); return Ok($"Opened the {Arg(a, 1, "map")} panel."); }
                if (m.Train == null) { m.DebugOpenHub(); return Err("Not on the train: boarding now. Run the command again once you're aboard."); }
                if (!m.OnTrain) m.DebugOpenHub();
                switch (sub)
                {
                    case "use":
                        var key = Arg(a, 1, "stoker");
                        return m.Train.DebugUse(key) ? Ok($"Using '{key}' (close the console to see it).")
                            : Err($"Nothing called '{key}' on the train. Try: {string.Join(", ", m.Train.DebugKeys)}");
                    case "goto":
                        var car = Arg(a, 1, "bunk");
                        return m.Train.DebugGoTo(car) ? Ok($"You're in the {TrainCarDef.Find(car)?.Name ?? car}.")
                            : Err($"No '{car}' on this train. Built: {string.Join(", ", m.Train.Layout.Cars.Select(x => x.Id))}");
                    case "steam":
                        m.Train.FullSteam(6f);
                        return Ok("Full steam ahead!");
                    case "speed":
                        float v = F(Arg(a, 1, "14"));
                        m.Train.Scenery.TargetSpeed = v;
                        return Ok($"The desert rolls by at {v:0} m/s.");
                    default:
                        return Err("use, goto, panel, steam or speed");
                }
            },
        });
        c.Add(new DebugCommand
        {
            Name = "loadout", Category = "Train & Map", Usage = "[weapon|clear]",
            Description = "The gun the rider starts stops with (the gun rack on the train). No argument = show the choices. Signature guns (gatling) only work for their owner.",
            Suggest = i => i == 0 ? WeaponKeys.Append("clear") : null,
            Run = a =>
            {
                Campaign.LoadOrNew();
                if (a.Length == 0)
                    return Ok($"{Campaign.Rider.Name} starts with: {Campaign.StartWeapon.Name}") + "\n" +
                           Dim("  Choices: " + string.Join(", ", Campaign.LoadoutChoices.Select(w => w.Key)));
                var err = Campaign.SetLoadout(a[0] == "clear" ? "" : a[0].ToLowerInvariant());
                if (err != null) return Err(err);
                SaveAndRefresh();
                return Ok($"{Campaign.Rider.Name} will start with the {Campaign.StartWeapon.Name}.");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "res", Category = "Train & Map", Usage = "<coal|silver|salvage|all> <amount>",
            Description = "Add (or with a negative number, remove) train resources. Coal ignores the tender limit.",
            Suggest = i => i == 0 ? new[] { "coal", "silver", "salvage", "all" } : i == 1 ? new[] { "50", "100", "1000" } : null,
            Run = a =>
            {
                Campaign.LoadOrNew();
                int n = I(a[1]);
                string what = a[0].ToLowerInvariant();
                if (what is "coal" or "all") Campaign.Coal = Mathf.Max(0, Campaign.Coal + n);
                if (what is "silver" or "all") Campaign.Silver = Mathf.Max(0, Campaign.Silver + n);
                if (what is "salvage" or "all") Campaign.Salvage = Mathf.Max(0, Campaign.Salvage + n);
                if (what is not ("coal" or "silver" or "salvage" or "all")) return Err("coal, silver, salvage or all");
                SaveAndRefresh();
                return Ok($"Coal {Campaign.Coal}, silver ${Campaign.Silver}, salvage {Campaign.Salvage}");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "hire", Category = "Train & Map", Usage = "<character|all>",
            Description = "Hire a character for free, ignoring locks and bunk space. See 'list crew'.",
            Suggest = i => i == 0 ? CharacterDef.All.Select(x => x.Id).Append("all") : null,
            Run = a =>
            {
                Campaign.LoadOrNew();
                var ids = a[0] == "all" ? CharacterDef.All.Select(x => x.Id) : new[] { CharacterDef.Find(a[0])?.Id };
                if (ids.Any(x => x == null)) return Err("Unknown character. Try 'list crew'.");
                foreach (var id in ids) if (!Campaign.Hired.Contains(id)) Campaign.Hired.Add(id);
                SaveAndRefresh();
                return Ok($"Crew: {string.Join(", ", Campaign.Hired)}");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "rider", Category = "Train & Map", Usage = "<character>",
            Description = "Choose who rides out on the next stop (hires them if needed). Takes effect on the next stop.",
            Suggest = i => i == 0 ? CharacterDef.All.Select(x => x.Id) : null,
            Run = a =>
            {
                Campaign.LoadOrNew();
                var ch = CharacterDef.Find(a[0]);
                if (ch == null) return Err("Unknown character.");
                if (!Campaign.Hired.Contains(ch.Id)) Campaign.Hired.Add(ch.Id);
                Campaign.RiderId = ch.Id;
                SaveAndRefresh();
                return Ok($"{ch.Name} rides out next.");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "upgrade", Category = "Train & Map", Usage = "<car|all> <level|max>",
            Description = "Set a train car's level for free. See 'list cars'.",
            Suggest = i => i == 0 ? TrainCarDef.All.Select(x => x.Id).Append("all") : i == 1 ? new[] { "0", "1", "2", "3", "max" } : null,
            Run = a =>
            {
                Campaign.LoadOrNew();
                var cars = a[0] == "all" ? TrainCarDef.All : new[] { TrainCarDef.Find(a[0]) };
                if (cars.Any(x => x == null)) return Err("Unknown car. Try 'list cars'.");
                foreach (var car in cars)
                    Campaign.CarLevels[car.Id] = Arg(a, 1, "max") == "max" ? car.MaxLevel : Mathf.Clamp(I(a[1]), 0, car.MaxLevel);
                SaveAndRefresh();
                return Ok(string.Join(", ", cars.Select(x => $"{x.Name} Lv {Campaign.Car(x.Id)}")));
            },
        });
        c.Add(new DebugCommand
        {
            Name = "travel", Category = "Train & Map", Usage = "<town>",
            Description = "Move the train to any town for free (no track or coal needed). See 'list towns'.",
            Suggest = i => i == 0 ? TownDef.All.Select(x => x.Id) : null,
            Run = a =>
            {
                Campaign.LoadOrNew();
                var t = TownDef.Find(a[0]);
                if (t == null) return Err("Unknown town. Try 'list towns'.");
                Campaign.TownId = t.Id;
                SaveAndRefresh();
                return Ok($"The train is at {t.Name}.");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "cleartown", Category = "Train & Map", Usage = "<town|all>",
            Description = "Mark towns as cleared (unlocks the characters you meet there).",
            Suggest = i => i == 0 ? TownDef.All.Select(x => x.Id).Append("all") : null,
            Run = a =>
            {
                Campaign.LoadOrNew();
                var towns = a[0] == "all" ? TownDef.All : new[] { TownDef.Find(a[0]) };
                if (towns.Any(x => x == null)) return Err("Unknown town.");
                foreach (var t in towns) Campaign.Cleared[t.Id] = Mathf.Max(1, Campaign.Cleared.TryGetValue(t.Id, out int n) ? n : 0);
                SaveAndRefresh();
                return Ok($"Cleared: {string.Join(", ", towns.Select(x => x.Name))}");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "stop", Category = "Train & Map", Description = "Stop the train at its current town and start that fight now.",
            Run = _ => { m.DebugStop(); return Ok($"Stopping at {Campaign.Town.Name}..."); },
        });
        c.Add(new DebugCommand
        {
            Name = "haul", Category = "Train & Map", Usage = "[coal] [salvage]",
            Description = "On a stop: show what you've picked up, or add coal / salvage to it (banked only if you survive).",
            Run = a =>
            {
                if (!Campaign.InRun) return Err("Not on a train stop. Use 'stop' first.");
                if (a.Length > 0) m.Player.RunCoal += I(a[0]);
                if (a.Length > 1) m.Player.RunSalvage += I(a[1]);
                return Ok($"{Campaign.RunTown.Name}: {m.Player.RunCoal} coal, {m.Player.RunSalvage} salvage, ${m.Player.Money} silver picked up. 'win' to bring it home.");
            },
        });

        // ------------------------------------------------------------ Run & world
        c.Add(new DebugCommand
        {
            Name = "time", Category = "Run & World", Usage = "<seconds|mm:ss>",
            Description = "Jump the run clock (difficulty, sky, boss timer follow). e.g. 'time 12:00'.",
            Run = a =>
            {
                float sec = a[0].Contains(':') ? I(a[0].Split(':')[0]) * 60 + I(a[0].Split(':')[1]) : F(a[0]);
                m.DebugSetRunTime(sec);
                return Ok($"Run time set to {(int)m.RunTime / 60:00}:{(int)m.RunTime % 60:00}");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "skip", Category = "Run & World", Usage = "<seconds>", Description = "Move the run clock forward.",
            Run = a => { m.DebugSetRunTime(m.RunTime + F(a[0])); return Ok($"Run time {(int)m.RunTime / 60:00}:{(int)m.RunTime % 60:00}"); },
        });
        c.Add(new DebugCommand
        {
            Name = "timescale", Category = "Run & World", Usage = "<multiplier>", Description = "Game speed. 0.25 = slow motion, 3 = fast forward.",
            Suggest = i => i == 0 ? new[] { "0.25", "0.5", "1", "2", "3", "5" } : null,
            Run = a => { Engine.TimeScale = Mathf.Clamp(F(a[0]), 0.05f, 10f); return Ok($"Time scale x{Engine.TimeScale}"); },
        });
        c.Add(new DebugCommand
        {
            Name = "goto", Category = "Run & World", Usage = "<building>",
            Description = "Teleport to a building's front door, e.g. 'goto saloon'.",
            Suggest = i => i == 0 ? m.Arena.Buildings.Select(b => b.Name.ToString().ToLowerInvariant()) : null,
            Run = a =>
            {
                var b = m.Arena.Buildings.FirstOrDefault(x => x.Name.ToString().Equals(Arg(a, 0, ""), StringComparison.OrdinalIgnoreCase));
                if (b == null) return Err($"Buildings: {string.Join(", ", m.Arena.Buildings.Select(x => x.Name.ToString().ToLowerInvariant()))}");
                var door = b.GlobalTransform * new Vector3(0, 1f, b.Depth / 2 + 2.5f);
                m.Player.GlobalPosition = door;
                m.Player.Rig?.SnapToTarget();
                return Ok($"At the {b.Sign} door.");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "textures", Category = "Run & World", Usage = "<on|off>",
            Description = "Use the CC0 textures or flat colours (restarts the run to rebuild the world).",
            Suggest = i => i == 0 ? new[] { "on", "off" } : null,
            Run = a =>
            {
                Art.TexturesEnabled = OnOff(Arg(a, 0)) ?? !Art.TexturesEnabled;
                Art.ClearTextureCache();
                m.DebugRestart();
                return null;
            },
        });
        c.Add(new DebugCommand { Name = "magnet", Category = "Run & World", Description = "Pull every gold nugget to you.", Run = _ => { m.Pickups.MagnetizeAll(); return Ok("Gold incoming."); } });
        c.Add(new DebugCommand
        {
            Name = "dmgnumbers", Category = "Run & World", Usage = "[on|off]", Description = "Show/hide floating damage numbers.",
            Suggest = i => i == 0 ? new[] { "on", "off" } : null,
            Run = a => { Settings.DamageNumbers = OnOff(Arg(a, 0)) ?? !Settings.DamageNumbers; Settings.ApplyAndSave(); return Ok($"Damage numbers {(DamageNumber.Enabled ? "on" : "off")}"); },
        });
        c.Add(new DebugCommand
        {
            Name = "firecone", Category = "Weapons & Perks", Usage = "[degrees|off]",
            Description = "Guns (Peacemaker, Scattergun, Gatling) only shoot zombies within this many degrees either side of where you face. " +
                          "Default 50. 'off' (or 180) = shoot all around like before. Dynamite and the Lantern ignore it.",
            Suggest = i => i == 0 ? new[] { "30", "50", "70", "90", "off" } : null,
            Run = a =>
            {
                if (a.Length > 0)
                    Weapon.FireConeDegrees = a[0] == "off" ? 180f : Mathf.Clamp(F(a[0]), 5f, 180f);
                return Ok(Weapon.FireConeDegrees >= 180f ? "Guns shoot in every direction." : $"Guns shoot within {Weapon.FireConeDegrees:0} degrees of where you face ({Weapon.FireConeDegrees * 2:0} degree cone).");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "camera", Category = "Player", Usage = "[shoulder|classic|toggle|swap|distance <m>|fov <deg>]",
            Description = "Camera on stops. 'shoulder' = over-the-shoulder shooter view (default), 'classic' = the old high orbit, 'swap' = other shoulder (Q in game), " +
                          "'distance' = how far back the shoulder camera sits (2-7 m), 'fov' = field of view. Saved like the Options menu. No argument = show the settings.",
            Suggest = i => i == 0 ? new[] { "shoulder", "classic", "toggle", "swap", "distance", "fov" } : i == 1 ? new[] { "2.5", "3.6", "5", "60", "72", "90" } : null,
            Run = a =>
            {
                switch (Arg(a, 0, "").ToLowerInvariant())
                {
                    case "": break;
                    case "shoulder": Settings.ShoulderCamera = true; break;
                    case "classic": Settings.ShoulderCamera = false; break;
                    case "toggle": Settings.ShoulderCamera = !Settings.ShoulderCamera; break;
                    case "swap": Settings.LeftShoulder = !Settings.LeftShoulder; break;
                    case "distance": Settings.CameraDistance = Mathf.Clamp(F(Arg(a, 1, "3.6")), 1.5f, 12f); break;
                    case "fov": Settings.CameraFov = Mathf.Clamp(F(Arg(a, 1, "72")), 40f, 120f); break;
                    default: return Err("shoulder, classic, swap, distance <m> or fov <deg>");
                }
                if (a.Length > 0) Settings.ApplyAndSave();
                return Ok(Settings.ShoulderCamera
                    ? $"Over the {(Settings.LeftShoulder ? "left" : "right")} shoulder, {Settings.CameraDistance:0.0} m back, FOV {Settings.CameraFov:0}"
                    : "Classic high orbit camera");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "healthbars", Category = "Run & World", Usage = "[hit|always|off|cycle]",
            Description = "Zombie health bars: 'hit' = show when damaged, fade after 5 s (default); 'always'; 'off'. Saved like the Options menu.",
            Suggest = i => i == 0 ? new[] { "hit", "always", "off", "cycle" } : null,
            Run = a =>
            {
                Settings.HealthBars = Arg(a, 0, "cycle").ToLowerInvariant() switch
                {
                    "hit" or "ondamage" or "damage" => HealthBarMode.OnDamage,
                    "always" or "on" => HealthBarMode.Always,
                    "off" => HealthBarMode.Off,
                    "cycle" => (HealthBarMode)(((int)Settings.HealthBars + 1) % 3),
                    _ => throw new ArgumentException("Use hit, always, off or cycle."),
                };
                Settings.ApplyAndSave();
                return Ok($"Health bars: {Settings.HealthBars}");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "corpses", Category = "Run & World", Usage = "[on|off|clear|laydown|life <s>|max <n>|info]",
            Description = "Ragdoll corpses. on/off toggles ragdolls, 'clear' sinks them all, 'laydown' lays every corpse flat on the ground now, 'life 0' = never disappear, 'max' caps how many linger. " +
                          "'info' also counts corpses that landed badly and had to be laid down. Saved like Options.",
            Suggest = i => i == 0 ? new[] { "on", "off", "clear", "laydown", "life", "max", "info" } : null,
            Run = a =>
            {
                var cm = m.Enemies.Corpses;
                switch (Arg(a, 0, "info").ToLowerInvariant())
                {
                    case "clear": return Ok($"Sank {cm.ClearAll()} corpses.");
                    case "laydown": return Ok($"Laid down {cm.LayDownAll()} corpses.");
                    case "life": Settings.CorpseLifetime = Mathf.Max(0f, F(a[1])); break;
                    case "max": Settings.MaxCorpses = Mathf.Max(0, I(a[1])); break;
                    case "info": break;
                    default:
                        Settings.Ragdolls = OnOff(a[0]) ?? throw new ArgumentException("Use on, off, clear, life, max or info.");
                        break;
                }
                Settings.ApplyAndSave();
                return Ok($"Ragdolls {(Settings.Ragdolls ? "on" : "OFF")}, linger {(Settings.CorpseLifetime <= 0 ? "forever" : $"{Settings.CorpseLifetime:0}s")}, " +
                          $"max {Settings.MaxCorpses}. Lying around now: {cm.Count} (total this run: {cm.Spawned}, laid down by hand: {Corpse.ForcedLayDowns})");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "drop", Category = "Run & World", Usage = "<nugget|dollar|whiskey|horseshoe> [count]",
            Description = "Drop pickups in a ring around you.",
            Suggest = i => i == 0 ? Enum.GetNames<PickupKind>().Select(n => n.ToLowerInvariant()) : null,
            Run = a =>
            {
                if (!Enum.TryParse<PickupKind>(Arg(a, 0, ""), true, out var kind)) return Err("Pickups: " + string.Join(", ", Enum.GetNames<PickupKind>()).ToLowerInvariant());
                int n = Mathf.Clamp(a.Length > 1 ? I(a[1]) : 1, 1, 200);
                var p = m.Player.GlobalPosition;
                for (int i = 0; i < n; i++)
                {
                    float ang = i * Mathf.Tau / n, r = 2.5f + (i % 3) * 0.8f;
                    float value = kind switch { PickupKind.Nugget => 1, PickupKind.Dollar => 1, PickupKind.Whiskey => 25, PickupKind.Horseshoe => 0, _ => 1 };
                    m.Pickups.DebugDrop(kind, p + new Vector3(Mathf.Cos(ang) * r, 0, Mathf.Sin(ang) * r), value);
                }
                return Ok($"Dropped {n} x {kind}");
            },
        });
        c.Add(new DebugCommand
        {
            Name = "sound", Category = "Run & World", Usage = "[list|play <name>|mute|stats]",
            Description = "Sound effects (CC0, see assets/LICENSES.md). 'play' at your position, 'mute' toggles all game sounds, 'stats' shows how many played / were rate-limited.",
            Suggest = i => i == 0 ? new[] { "list", "play", "mute", "stats" } : i == 1 ? Sfx.Catalog.Keys : null,
            Run = a =>
            {
                switch (Arg(a, 0, "list").ToLowerInvariant())
                {
                    case "play":
                        var name = Arg(a, 1, "");
                        if (!Sfx.Catalog.ContainsKey(name)) return Err("Unknown sound. Try 'sound list'.");
                        if (Sfx.Catalog[name].Bus == Sfx.BusSfx) Sfx.At(name, m.Player.ChestPosition + m.Player.ModelForward * 2f);
                        else Sfx.Ui(name);
                        return Ok($"Playing {name}");
                    case "mute":
                        Sfx.Muted = !Sfx.Muted;
                        m.Sound?.SetAmbience(!Sfx.Muted);
                        return Ok($"Sound {(Sfx.Muted ? "MUTED" : "on")}");
                    case "stats":
                        return Ok($"Played {Sfx.PlayedCount}, rate-limited {Sfx.SkippedCount}, 3D voices busy {m.Sound?.Busy3D ?? 0}, ambience {(m.Sound?.AmbienceOn == true ? "on" : "off")}");
                    default:
                        return string.Join("\n", Sfx.Catalog.Select(kv =>
                            $"  [color={DebugConsole.CCmd}]{kv.Key}[/color] {Dim($"{kv.Value.What}  ({kv.Value.Bus}{(kv.Value.Variants > 0 ? $", {kv.Value.Variants} variants" : "")}, {Sfx.Streams(kv.Key).Length} loaded)")}"));
                }
            },
        });
        c.Add(new DebugCommand
        {
            Name = "ambience", Category = "Run & World", Usage = "[on|off]", Description = "Night ambience (crickets + wind).",
            Suggest = i => i == 0 ? new[] { "on", "off" } : null,
            Run = a => { bool on = OnOff(Arg(a, 0)) ?? !(m.Sound?.AmbienceOn ?? false); m.Sound?.SetAmbience(on); return Ok($"Ambience {(on ? "on" : "off")}"); },
        });
        c.Add(new DebugCommand { Name = "almanac", Category = "Run & World", Description = "Open the Almanac (everything in the game, with Test buttons).", Run = _ => { m.DebugOpenMenu(true); return Ok("Almanac open (close the console to use it)."); } });
        c.Add(new DebugCommand
        {
            Name = "options", Category = "Run & World", Usage = "[reset]", Description = "Open the Options menu, or 'reset' every option to its default.",
            Suggest = i => i == 0 ? new[] { "reset" } : null,
            Run = a =>
            {
                if (Arg(a, 0) == "reset") { Settings.ResetToDefaults(); return Ok("Options reset to defaults."); }
                m.DebugOpenMenu(false);
                return Ok("Options open (close the console to use it).");
            },
        });
        c.Add(new DebugCommand { Name = "start", Category = "Run & World", Description = "Start a run from the title screen.", Run = _ => { m.DebugStartRun(); return Ok("Run started (close the console to play)."); } });
        c.Add(new DebugCommand { Name = "win", Category = "Run & World", Description = "End the run as a victory (tests the dawn screen).", Run = _ => { m.DebugEndRun(true); return Ok("Dawn breaks."); } });
        c.Add(new DebugCommand { Name = "restart", Category = "Run & World", Description = "Restart the run (reloads the scene).", Run = _ => { m.DebugRestart(); return null; } });
        c.Add(new DebugCommand { Name = "quit", Category = "Run & World", Description = "Quit the game.", Run = _ => { m.GetTree().Quit(); return null; } });
    }
}
