using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace GravedustGulch;

/// <summary>
/// The Almanac: browse everything in the game (weapons, perks, zombies, trader wares, pickups,
/// events, places) with a 3D preview and stats. With the debug console available, "Test it"
/// buttons start a run (or return to the current one) and run debug commands to try it out.
///
/// Reads the same registries as the debug console (UpgradeDatabase, EnemyDef.All,
/// TraderStock.Catalogue), so new content appears here automatically. Pickups, events and places
/// are listed by hand in BuildEntries(): add to them when you add one.
/// </summary>
public partial class AlmanacMenu : Control
{
    public event Action Closed;
    /// <summary>"Test it" pressed: the debug commands to run (';'-separated).</summary>
    public event Action<string> TestRequested;

    private record Test(string Label, string Command);
    private record Entry(string Title, string Tag, string Body, Action<Node3D> Preview, Test[] Tests);

    private readonly Dictionary<string, List<Entry>> _tabs = new();
    private string _tab;
    private HFlowContainer _tabBar; // wraps onto two rows when there are many tabs
    private VBoxContainer _list;
    private RichTextLabel _details;
    private Label _title, _tag;
    private ModelPreview _preview;
    private HBoxContainer _testRow;
    private Label _testHint;

    private static string Gold(string s) => $"[color=#ffcc59]{s}[/color]";
    private static string Dim(string s) => $"[color=#b8a88c]{s}[/color]";
    private static string Cmd(string s) => $"[color=#7fd4ff]{s}[/color]";

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var bg = new ColorRect { Color = new Color(0.07f, 0.04f, 0.03f, 0.92f) };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 36);
        AddChild(margin);
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 12);
        margin.AddChild(root);

        var top = new HBoxContainer();
        root.AddChild(top);
        var heading = UiTheme.Label("THE ALMANAC", 46, UiTheme.GoldText, HorizontalAlignment.Left);
        heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(heading);
        var back = new Button { Text = "Back", CustomMinimumSize = new Vector2(180, 48) };
        back.Pressed += Close;
        top.AddChild(back);

        _tabBar = new HFlowContainer();
        _tabBar.AddThemeConstantOverride("h_separation", 8);
        _tabBar.AddThemeConstantOverride("v_separation", 6);
        root.AddChild(_tabBar);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 16);
        root.AddChild(body);

        // Left: the list
        var listPanel = new PanelContainer { CustomMinimumSize = new Vector2(340, 0) };
        body.AddChild(listPanel);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        listPanel.AddChild(scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_list);

        // Right: preview + details
        var detailPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddChild(detailPanel);
        var dv = new VBoxContainer();
        dv.AddThemeConstantOverride("separation", 8);
        detailPanel.AddChild(dv);
        var head = new HBoxContainer();
        dv.AddChild(head);
        _title = UiTheme.Label("", 34, UiTheme.GoldText, HorizontalAlignment.Left);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(_title);
        _tag = UiTheme.Label("", 18, new Color(0.75f, 0.68f, 0.55f), HorizontalAlignment.Right);
        head.AddChild(_tag);

        var mid = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        mid.AddThemeConstantOverride("separation", 16);
        dv.AddChild(mid);
        _preview = new ModelPreview();
        mid.AddChild(_preview);
        _details = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = false,
            ScrollActive = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SelectionEnabled = true,
        };
        _details.AddThemeFontSizeOverride("normal_font_size", 19);
        _details.AddThemeFontSizeOverride("bold_font_size", 19);
        mid.AddChild(_details);

        _testRow = new HBoxContainer();
        _testRow.AddThemeConstantOverride("separation", 10);
        dv.AddChild(_testRow);
        _testHint = UiTheme.Label("", 15, new Color(0.7f, 0.62f, 0.5f), HorizontalAlignment.Left);
        _testHint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        dv.AddChild(_testHint);

        BuildEntries();
        foreach (var name in _tabs.Keys)
        {
            string n = name;
            var b = new Button { Text = $"{n} ({_tabs[n].Count})", ToggleMode = true, CustomMinimumSize = new Vector2(0, 44) };
            b.Pressed += () => SelectTab(n);
            _tabBar.AddChild(b);
        }
        SelectTab(_tabs.Keys.First());
    }

    public void Open()
    {
        Visible = true;
        _tabBar.GetChild<Button>(0).CallDeferred(Control.MethodName.GrabFocus);
    }

    public void Close()
    {
        Visible = false;
        Closed?.Invoke();
    }

    private void SelectTab(string tab)
    {
        _tab = tab;
        foreach (var c in _tabBar.GetChildren())
            if (c is Button b) b.SetPressedNoSignal(b.Text.StartsWith(tab + " ("));
        foreach (var c in _list.GetChildren()) c.QueueFree();
        Button first = null;
        foreach (var e in _tabs[tab])
        {
            var entry = e;
            var b = new Button { Text = e.Title, Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(0, 44) };
            b.AddThemeFontSizeOverride("font_size", 19);
            b.Pressed += () => ShowEntry(entry);
            b.FocusEntered += () => ShowEntry(entry);
            _list.AddChild(b);
            first ??= b;
        }
        if (_tabs[tab].Count > 0) ShowEntry(_tabs[tab][0]);
    }

    private void ShowEntry(Entry e)
    {
        _title.Text = e.Title;
        _tag.Text = e.Tag;
        _details.Text = e.Body;
        _details.ScrollToLine(0);
        _preview.Show(e.Preview);

        foreach (var c in _testRow.GetChildren()) c.QueueFree();
        bool canTest = DebugConsole.IsAllowed && e.Tests is { Length: > 0 };
        if (canTest)
        {
            _testRow.AddChild(UiTheme.Label("Test it:", 18, UiTheme.GoldText));
            foreach (var t in e.Tests)
            {
                var test = t;
                var b = new Button { Text = t.Label, CustomMinimumSize = new Vector2(0, 42), TooltipText = t.Command };
                b.AddThemeFontSizeOverride("font_size", 18);
                b.Pressed += () => TestRequested?.Invoke(test.Command);
                _testRow.AddChild(b);
            }
            _testHint.Text = "Test buttons start a run (or go back to yours) and run the debug command shown on hover. Open the console with F1 to see the result.";
        }
        else
        {
            _testHint.Text = e.Tests is { Length: > 0 } ? "Test buttons need the debug console (debug builds, or launch with -- --debug-console)." : "";
        }
    }

    // ---------- Content ----------
    private void Add(string tab, Entry e)
    {
        if (!_tabs.TryGetValue(tab, out var list)) _tabs[tab] = list = new List<Entry>();
        list.Add(e);
    }

    private void BuildEntries()
    {
        // Weapons (from UpgradeDatabase.WeaponFactories)
        foreach (var w in UpgradeDatabase.WeaponFactories)
        {
            var probe = w.Create();
            var levels = string.Join("\n", Enumerable.Range(2, Math.Max(0, probe.MaxLevel - 1)).Select(l => $"  {Gold($"Lv {l}")}  {probe.LevelText(l)}"));
            string body = $"{probe.Description}\n\n{Gold("Max level")}: {probe.MaxLevel}\n\n[b]Level-ups[/b]\n{levels}\n\n" +
                          Dim($"Console key: {Cmd(w.Key)}   e.g. {Cmd("give " + w.Key)}, {Cmd($"weaponlevel {w.Key} {probe.MaxLevel}")}") +
                          (w.Key == "revolver" ? "\n\n" + Dim("Your starting gun. Draws from the hip holster, aims and fires every shot; with 2+ bullets the gunslinger fans the hammer.") : "");
            int max = probe.MaxLevel;
            probe.Free();
            Add("Weapons", new Entry(w.Name, "Weapon", body, w.Preview ?? Crate,
                new[] { new Test("Give it", $"give {w.Key}"), new Test("Max it out", $"give {w.Key}; weaponlevel {w.Key} {max}"), new Test("+ zombies to shoot", $"give {w.Key}; spawn cowpoke 15") }));
        }

        // Perks (UpgradeDatabase.Passives)
        foreach (var p in UpgradeDatabase.Passives)
        {
            string body = $"{p.Text} per level.\n\n{Gold("Max level")}: {p.MaxLevel}\n\n" +
                          Dim($"Offered on level-up. Console key: {Cmd(p.Id)}   e.g. {Cmd($"perk {p.Id} {p.MaxLevel}")}");
            Add("Perks", new Entry(p.Title, "Perk", body, Perk(p.Id),
                new[] { new Test("Take 1 level", $"perk {p.Id}"), new Test("Max it out", $"perk {p.Id} {p.MaxLevel}") }));
        }

        // Zombies (EnemyDef.All)
        foreach (var d in EnemyDef.All)
        {
            string body = $"{d.Description}\n\n" +
                          $"{Gold("Health")}: {d.MaxHp:0}   {Gold("Speed")}: {d.Speed:0.0}   {Gold("Bite")}: {d.Damage:0}\n" +
                          $"{Gold("XP")}: {d.Xp:0}   {Gold("Size")}: {d.Height:0.0} m tall\n" +
                          $"{Gold("Knockback resist")}: {d.KnockbackResist * 100:0}%   {Gold("Shove")}: {d.PushStrength * 100:0}%\n" +
                          $"{Gold("Silver")}: {d.DollarChance * 100:0}% chance of ${d.Dollars}\n\n" +
                          Dim("Health and bite grow the longer the night goes on.\n") +
                          Dim($"Console key: {Cmd(d.Key)}   e.g. {Cmd($"spawn {d.Key} 5")}   (x-ray: [color=#{d.XrayColor.ToHtml(false)}]this colour[/color])");
            Add("Zombies", new Entry(d.Name, d.IsBoss ? "Boss" : "Zombie", body, d.BuildModel,
                new[] { new Test("Spawn 1", $"spawn {d.Key} 1"), new Test("Spawn 10", $"spawn {d.Key} 10") }));
        }

        // Trader wares (TraderStock.Catalogue)
        foreach (var w in TraderStock.Catalogue)
        {
            string body = $"{w.Description}\n\n{Gold("Price")}: from ${w.BasePrice} (rises each visit, and +{TraderStock.RepeatMarkup * 100:0}% every time you buy it)\n" +
                          $"{Gold("Limit")}: {w.MaxPerVisit} per visit\n" +
                          $"{Gold("Sold from")}: visit {w.MinVisit}\n" +
                          (w.NeedsWeaponChoice ? "You pick which weapon it's used on.\n" : "") +
                          "\n" + Dim($"Sold by Doc Pettigrew from his barred stagecoach at 3, 6 and 9 minutes. Console key: {Cmd(w.Id)}");
            Add("Trader", new Entry(w.Name, "Trader ware", body, Bottle(w.Id),
                new[] { new Test("Open Doc's shop", $"money 200; trader here; restock {w.Id}; shop") }));
        }

        // Crew (CharacterDef.All)
        foreach (var ch in CharacterDef.All)
        {
            var town = ch.RecruitTown != null ? TownDef.Find(ch.RecruitTown)?.Name : null;
            string body = $"{ch.Bio}\n\n{Gold("On a stop")}: {ch.RunText}\n{Gold("Left on the train")}: {ch.TrainText}\n\n" +
                          $"{Gold("Hire")}: {(ch.HireCost == 0 && town == null ? "with you from the start" : $"${ch.HireCost}" + (town != null ? $", after clearing {town}" : ""))}\n" +
                          Dim($"Console key: {Cmd(ch.Id)}   e.g. {Cmd($"rider {ch.Id}")}");
            var look = ch;
            Add("Crew", new Entry(ch.Name, ch.Title, body, n => BuildCharacter(n, look),
                new[] { new Test("Ride out as them", $"rider {ch.Id}; stop") }));
        }

        // Towns (TownDef.All)
        foreach (var t in TownDef.All)
        {
            var links = string.Join(", ", TownDef.Neighbours(t.Id).Select(x => $"{x.Town?.Name} ({x.Coal} coal)"));
            string body = $"{t.Blurb}\n\n{Gold("Danger")}: {t.Danger}/5   {Gold("Till dawn")}: {t.RunMinutes:0} min\n{t.KindText}\n" +
                          $"{Gold("Reward")}: {t.Coal} coal, {t.Salvage} salvage (before bonuses)\n{Gold("Tracks to")}: {links}\n\n" +
                          Dim($"Console key: {Cmd(t.Id)}   e.g. {Cmd($"travel {t.Id}")}");
            var town = t;
            Add("Towns", new Entry(t.Name, $"Danger {t.Danger}", body, n => BuildTownIcon(n, town),
                new[] { new Test("Fight here", $"travel {t.Id}; stop") }));
        }

        // Train cars (TrainCarDef.All)
        foreach (var car in TrainCarDef.All)
        {
            var levels = string.Join("\n", Enumerable.Range(1, car.MaxLevel).Select(l =>
                $"  {Gold($"Lv {l}")}  {car.LevelText(l)}   {Dim(l - 1 < car.Costs.Length ? $"(${car.Costs[l - 1].Silver}, {car.Costs[l - 1].Salvage} salvage)" : "")}"));
            string body = $"{car.Description}\n\n{Gold("Starts at")}: level {car.StartLevel}\n\n[b]Levels[/b]\n{levels}\n\n" +
                          Dim($"Console key: {Cmd(car.Id)}   e.g. {Cmd($"upgrade {car.Id} max")}");
            Add("Train", new Entry(car.Name, "Train car", body, TrainModel.Build,
                new[] { new Test("Max it & see the train", $"upgrade {car.Id} max; train") }));
        }

        // Pickups (listed by hand)
        AddPickup(PickupKind.Nugget, "Gold Nugget", "Dropped by every zombie. Gives experience. Big orange nuggets are worth more. Nuggets merge when there are too many.", "nugget");
        AddPickup(PickupKind.Dollar, "Silver Dollar", "Dropped now and then (bosses and miners drop more). Spend them at Doc's wagon.", "dollar");
        AddPickup(PickupKind.Whiskey, "Whiskey Bottle", "Rare drop. Heals some health.", "whiskey");
        AddPickup(PickupKind.Horseshoe, "Lucky Horseshoe", "Rare drop. Pulls every nugget, dollar, coal lump and salvage crate on the map to you.", "horseshoe");
        AddPickup(PickupKind.Coal, "Coal Lump", "Train stops only. Zombies (miners most of all) drop coal for the train's tender. Banked only if you survive.", "coal");
        AddPickup(PickupKind.Salvage, "Salvage Crate", "Train stops only. Parts and planks for upgrading the train. Miners and the Undertaker carry them. Banked only if you survive.", "salvage");

        // The train itself (listed by hand)
        Add("Train", new Entry("Walking the Iron Hearse", "Your hub",
            "Between stops you walk around inside the train (WASD, E to use). Everyone you've hired hangs around in their favourite car: talk to them for a word, " +
            "to send them out on the next stop instead of you, or to let them go.\n\n" +
            $"{Gold("Smokestack Pete")} (the locomotive cab) feeds the firebox. Talk to him to open the map, travel and stop the train.\n" +
            $"{Gold("Gun rack")} (bunk car): choose the gun the rider starts with.\n" +
            $"{Gold("Help Wanted board")} (bunk car): hire crew.\n" +
            $"{Gold("Workbench")} (coal tender): build and upgrade cars.\n" +
            $"{Gold("Logbook")}, {Gold("coal heap")}, {Gold("weapons bench")}, {Gold("medicine cabinet")}, {Gold("bar")} and {Gold("piano")}: a look at how the journey's going, and some flavor.\n\n" +
            Dim($"Console: {Cmd("train")}, {Cmd("hub use stoker")}, {Cmd("hub goto saloon")}, {Cmd("loadout")}"),
            n => n.AddChild(CharacterModel.Create(CharacterDef.Stoker)), null));

        // Events & places (listed by hand)
        Add("Events", new Entry("The Horde", "Event", "Every minute a ring of zombies rises around you. It gets thicker as the night goes on.\n\n" + Dim($"Console: {Cmd("horde")}"),
            n => EnemyDef.Cowpoke.BuildModel(n), new[] { new Test("Trigger it", "horde") }));
        Add("Events", new Entry("The Undertaker Rises", "Event", "A boss every 4 minutes. Slow, huge and tough, and pays a fortune in silver.\n\n" + Dim($"Console: {Cmd("spawn undertaker")}"),
            n => EnemyDef.Undertaker.BuildModel(n), new[] { new Test("Summon him", "spawn undertaker") }));
        Add("Events", new Entry("Doc Pettigrew's Wagon", "Event", "A snake-oil salesman rolls in at 3, 6 and 9 minutes in a barred stagecoach. Walk up and press E (or X on a pad) to shop. The game pauses while you shop.\n\n" + Dim($"Console: {Cmd("trader here")}, {Cmd("shop")}"),
            Bottle("snakeoil"), new[] { new Test("Call the wagon", "trader here") }));
        Add("Events", new Entry("Dawn", "Event", "Survive 15 minutes and the sun comes up: you win the run.\n\n" + Dim($"Console: {Cmd("time 870")} or {Cmd("win")}"),
            n => Art.Glow(n, 0.6f, new Color(1f, 0.75f, 0.35f), Vector3.Zero, 4f), new[] { new Test("Skip to near dawn", "time 870") }));
        foreach (var kind in Enum.GetValues<Building.Kind>())
        {
            var k = kind;
            string key = k.ToString().ToLowerInvariant();
            Add("Places", new Entry(PlaceName(k), "Building", PlaceText(k) + "\n\n" + Dim($"Every building can be walked into. Console: {Cmd("goto " + key)}"),
                n => Art.Box(n, new Vector3(1.2f, 0.9f, 1f), new Color(0.45f, 0.3f, 0.18f), Vector3.Zero), new[] { new Test("Go there", "goto " + key) }));
        }
    }

    private void AddPickup(PickupKind kind, string name, string text, string key) =>
        Add("Pickups", new Entry(name, "Pickup", text + "\n\n" + Dim($"Console: {Cmd($"drop {key} 10")}"), n => Pickup.BuildModel(n, kind, false),
            new[] { new Test("Drop 10 here", $"drop {key} 10") }));

    private static string PlaceName(Building.Kind k) => k switch
    {
        Building.Kind.GeneralStore => "General Store",
        Building.Kind.Sheriff => "Sheriff's Office",
        _ => k.ToString(),
    };

    private static string PlaceText(Building.Kind k) => k switch
    {
        Building.Kind.Saloon => "Batwing doors, a long bar, card tables and a piano. Good cover, bad exits.",
        Building.Kind.Bank => "Teller counter and a big iron safe.",
        Building.Kind.GeneralStore => "Shelves, crates and a counter.",
        Building.Kind.Sheriff => "A desk and two jail cells. The bars keep the dead out... mostly.",
        Building.Kind.Undertaker => "Coffins standing up against the walls. Some of them are empty.",
        Building.Kind.Hotel => "Front desk and a few beds.",
        _ => "",
    };

    // ---------- Simple preview models ----------
    private static void BuildCharacter(Node3D n, CharacterDef c) => n.AddChild(CharacterModel.Create(c));

    private static void BuildTownIcon(Node3D n, TownDef t)
    {
        var wall = t.Kind switch { TownKind.Fort => new Color(0.4f, 0.35f, 0.3f), TownKind.Ghost => new Color(0.5f, 0.5f, 0.48f), _ => Art.Wood };
        for (int i = 0; i < Mathf.Clamp(t.Danger + 1, 2, 5); i++)
            Art.Box(n, new Vector3(0.8f, 0.6f + (i % 2) * 0.35f, 0.7f), wall, new Vector3((i - 2) * 0.9f, 0.4f, (i % 2) * 0.4f));
        if (t.Kind is TownKind.Mining) Art.Box(n, new Vector3(0.3f, 1.6f, 0.3f), Art.WoodDark, new Vector3(1.6f, 0.8f, -0.6f));
        if (t.Kind is TownKind.CoalDepot) Art.Box(n, new Vector3(0.9f, 0.4f, 0.9f), new Color(0.08f, 0.08f, 0.09f), new Vector3(1.6f, 0.2f, -0.6f));
    }

    /// <summary>A stable colour per id (string.GetHashCode changes every launch).</summary>
    private static float Hue(string id)
    {
        uint h = 7;
        foreach (char ch in id) h = h * 31 + ch;
        return h % 360 / 360f;
    }

    private static void Crate(Node3D n) => Art.Box(n, new Vector3(0.6f, 0.6f, 0.6f), Art.Wood, Vector3.Zero);

    private static Action<Node3D> Perk(string id) => n =>
    {
        // A little badge with a gem whose colour comes from the perk id.
        var c = Color.FromHsv(Hue(id), 0.6f, 0.95f);
        Art.Cyl(n, 0.5f, 0.5f, 0.08f, new Color(0.75f, 0.6f, 0.3f), Vector3.Zero, new Vector3(90, 0, 0));
        Art.Glow(n, 0.18f, c, new Vector3(0, 0, 0.08f), 2f);
    };

    private static Action<Node3D> Bottle(string id) => n =>
    {
        var c = Color.FromHsv(Hue(id), 0.55f, 0.75f);
        Art.Cyl(n, 0.18f, 0.2f, 0.55f, c, Vector3.Zero);
        Art.Cyl(n, 0.06f, 0.08f, 0.22f, c, new Vector3(0, 0.38f, 0));
        Art.Box(n, new Vector3(0.3f, 0.2f, 0.01f), new Color(0.95f, 0.9f, 0.75f), new Vector3(0, 0, 0.2f));
    };
}
