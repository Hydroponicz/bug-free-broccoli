using System;
using System.Linq;
using Godot;

namespace GravedustGulch;

/// <summary>
/// The train's paperwork, opened from things on the walkable train (or as the full "ledger" with tabs
/// from the train's pause menu / debug console):
///   Map   - Smokestack Pete: pick a town along the tracks and travel (costs coal), or stop the train and fight.
///   Train - the workbench: upgrade the cars with silver + salvage.
///   Crew  - the Help Wanted board: hire characters, choose who rides out; everyone left aboard gives a passive bonus.
/// </summary>
public partial class TrainHub : Control
{
    public event Action StopRequested;
    /// <summary>The Back button (or Esc): go back to walking around the train.</summary>
    public event Action Closed;
    /// <summary>Something about the train changed (hired, dismissed, rider, upgrade, travel): rebuild the 3D train.</summary>
    public event Action Changed;
    /// <summary>The train moved to another town.</summary>
    public event Action Traveled;

    private Label _resources, _status;
    private Control _mapTab, _trainTab, _crewTab;
    private HBoxContainer _tabBar;
    private MapView _map;
    private VBoxContainer _townInfo, _carList, _crewList;
    private ModelPreview _trainPreview;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var bg = new ColorRect { Color = new Color(0.08f, 0.05f, 0.03f, 0.94f) };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bg);
        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 28);
        AddChild(margin);
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 10);
        margin.AddChild(root);

        // Header: name, resources, menu
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 20);
        root.AddChild(top);
        top.AddChild(UiTheme.Label("THE IRON HEARSE", 38, UiTheme.GoldText, HorizontalAlignment.Left));
        _resources = UiTheme.Label("", 22, null, HorizontalAlignment.Left);
        _resources.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _resources.VerticalAlignment = VerticalAlignment.Center;
        top.AddChild(_resources);
        var back = new Button { Text = "Back to the train", CustomMinimumSize = new Vector2(220, 44) };
        back.Pressed += () => Closed?.Invoke();
        top.AddChild(back);

        _tabBar = new HBoxContainer();
        _tabBar.AddThemeConstantOverride("separation", 8);
        root.AddChild(_tabBar);
        var body = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(body);
        _status = UiTheme.Label("", 18, new Color(0.75f, 1f, 0.75f), HorizontalAlignment.Left);
        root.AddChild(_status);

        _mapTab = BuildMapTab(body);
        _trainTab = BuildTrainTab(body);
        _crewTab = BuildCrewTab(body);
        AddTab("Map", _mapTab);
        AddTab("Train", _trainTab);
        AddTab("Crew", _crewTab);
        ShowTab(_mapTab);
    }

    /// <summary>Open on a tab ("map", "train", "crew"). full = show the tab bar (the ledger); otherwise just that page.</summary>
    public string CurrentTab => _trainTab.Visible ? "train" : _crewTab.Visible ? "crew" : "map";
    public bool Full => _tabBar.Visible;

    public void Open(string tab = "map", bool full = true)
    {
        Visible = true;
        Say("");
        _tabBar.Visible = full;
        var page = tab switch { "train" => _trainTab, "crew" => _crewTab, _ => _mapTab };
        RefreshAll();
        ShowTab(page);
        if (page == _mapTab) _map.FocusCurrent();
    }

    private void AddTab(string name, Control tab)
    {
        var b = new Button { Text = name, ToggleMode = true, CustomMinimumSize = new Vector2(150, 42) };
        b.Pressed += () => ShowTab(tab);
        b.SetMeta("tab", tab);
        _tabBar.AddChild(b);
    }

    private void ShowTab(Control tab)
    {
        _mapTab.Visible = tab == _mapTab;
        _trainTab.Visible = tab == _trainTab;
        _crewTab.Visible = tab == _crewTab;
        foreach (var c in _tabBar.GetChildren())
            if (c is Button b) b.SetPressedNoSignal(b.GetMeta("tab").AsGodotObject() == tab);
        RefreshAll();
    }

    private void Say(string text, bool good = true)
    {
        _status.Text = text;
        _status.AddThemeColorOverride("font_color", good ? new Color(0.75f, 1f, 0.75f) : new Color(1f, 0.55f, 0.45f));
    }

    private void RefreshAll()
    {
        _resources.Text = $"Day {Campaign.Day}    Coal {Campaign.Coal}/{Campaign.CoalCap}    Silver ${Campaign.Silver}    Salvage {Campaign.Salvage}    Crew {Campaign.Hired.Count}/{Campaign.CrewCap}";
        _map?.Refresh();
        if (_map?.Selected != null) ShowTown(_map.Selected);
        if (_trainTab.Visible) RefreshTrain();
        if (_crewTab.Visible) RefreshCrew();
    }

    private static Control Page(Control parent)
    {
        var c = new HBoxContainer();
        c.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        c.AddThemeConstantOverride("separation", 16);
        parent.AddChild(c);
        return c;
    }

    // ---------------------------------------------------------------- Map
    private Control BuildMapTab(Control parent)
    {
        var page = Page(parent);
        _map = new MapView { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        _map.TownSelected += ShowTown;
        page.AddChild(_map);
        var side = new PanelContainer { CustomMinimumSize = new Vector2(400, 0) };
        page.AddChild(side);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        side.AddChild(scroll);
        _townInfo = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _townInfo.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_townInfo);
        return page;
    }

    private void ShowTown(TownDef t)
    {
        if (_townInfo == null || t == null) return;
        foreach (var c in _townInfo.GetChildren()) c.QueueFree();
        bool here = t.Id == Campaign.TownId;
        int cleared = Campaign.Cleared.TryGetValue(t.Id, out int n) ? n : 0;

        _townInfo.AddChild(UiTheme.Label(t.Name, 30, UiTheme.GoldText, HorizontalAlignment.Left));
        _townInfo.AddChild(Wrap($"{new string('*', t.Danger)}{new string('.', 5 - t.Danger)}  Danger {t.Danger}    {t.RunMinutes:0} min till dawn", 18));
        _townInfo.AddChild(Wrap(t.KindText, 17, new Color(0.85f, 0.75f, 0.55f)));
        _townInfo.AddChild(Wrap(t.Blurb, 17));
        float repeat = cleared > 0 ? 0.6f : 1f;
        _townInfo.AddChild(Wrap($"Reward for surviving: ~{Mathf.RoundToInt(t.Coal * (t.Kind == TownKind.CoalDepot ? 1.5f : 1f) * repeat * Campaign.CoalMult)} coal, " +
                                $"~{Mathf.RoundToInt(t.Salvage * (t.Kind is TownKind.Mining or TownKind.Ghost ? 1.5f : 1f) * repeat * Campaign.SalvageMult)} salvage, " +
                                "plus whatever coal, salvage and silver you pick up." + (cleared > 0 ? " (Cleared before: 60% reward.)" : ""), 17, new Color(0.75f, 0.9f, 1f)));
        _townInfo.AddChild(Wrap(cleared > 0 ? $"Survived here {cleared}x." : "Not cleared yet.", 16, new Color(0.75f, 0.68f, 0.55f)));
        var recruits = CharacterDef.All.Where(c => c.RecruitTown == t.Id).ToList();
        if (recruits.Count > 0)
            _townInfo.AddChild(Wrap("Clear it to meet: " + string.Join(", ", recruits.Select(c => $"{c.Name} ({c.Title})")), 16, UiTheme.GoldText));

        _townInfo.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        if (here)
        {
            _townInfo.AddChild(Wrap($"Riding out: {Campaign.Rider.Name} ({Campaign.Rider.Title}) with the {Campaign.StartWeapon.Name}. Talk to a crewmate to send them instead; change guns at the gun rack.", 17));
            var stop = new Button { Text = "STOP THE TRAIN & FIGHT", CustomMinimumSize = new Vector2(0, 60) };
            stop.AddThemeFontSizeOverride("font_size", 24);
            stop.Pressed += () => StopRequested?.Invoke();
            _townInfo.AddChild(stop);
            _townInfo.AddChild(Wrap("Survive till dawn to bring the haul back. Die and it's lost (your crew and train are safe).", 15, new Color(0.75f, 0.68f, 0.55f)));
        }
        else
        {
            var link = TownDef.Neighbours(Campaign.TownId).FirstOrDefault(x => x.Town?.Id == t.Id);
            if (link.Town != null)
            {
                int cost = Campaign.TravelCost(link.Coal);
                var go = new Button { Text = $"Ride the rails here  ({cost} coal)", CustomMinimumSize = new Vector2(0, 52), Disabled = Campaign.Coal < cost };
                go.Pressed += () =>
                {
                    var err = Campaign.Travel(t.Id);
                    if (err != null) { Say(err, false); return; }
                    Sfx.Ui("horse_whinny", -6f, 0.6f);
                    Say($"Chugga-chugga... the Iron Hearse pulls into {t.Name}.");
                    _map.Select(t);
                    RefreshAll();
                    Traveled?.Invoke();
                    Changed?.Invoke();
                };
                _townInfo.AddChild(go);
                if (Campaign.Coal < cost) _townInfo.AddChild(Wrap("Not enough coal. Stop the train here and fight for some.", 15, new Color(1f, 0.55f, 0.45f)));
            }
            else _townInfo.AddChild(Wrap("No track runs there from here.", 16, new Color(0.75f, 0.68f, 0.55f)));
        }
    }

    // ---------------------------------------------------------------- Train
    private Control BuildTrainTab(Control parent)
    {
        var page = Page(parent);
        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        page.AddChild(left);
        _trainPreview = new ModelPreview { CustomMinimumSize = new Vector2(560, 300), SizeFlagsVertical = SizeFlags.ExpandFill };
        left.AddChild(_trainPreview);
        left.AddChild(Wrap("Upgrade cars with silver and salvage you bring back from stops. Built cars show up on the train.", 16, new Color(0.75f, 0.68f, 0.55f)));

        var side = new PanelContainer { CustomMinimumSize = new Vector2(560, 0) };
        page.AddChild(side);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        side.AddChild(scroll);
        _carList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _carList.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(_carList);
        return page;
    }

    private void RefreshTrain()
    {
        _trainPreview.Show(TrainModel.Build);
        foreach (var c in _carList.GetChildren()) c.QueueFree();
        foreach (var car in TrainCarDef.All)
        {
            int level = Campaign.Car(car.Id);
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 2);
            _carList.AddChild(box);
            box.AddChild(UiTheme.Label($"{car.Name}   {(level == 0 ? "not built" : $"Lv {level}/{car.MaxLevel}")}", 22, UiTheme.GoldText, HorizontalAlignment.Left));
            box.AddChild(Wrap(car.Description, 16));
            if (level > 0) box.AddChild(Wrap("Now: " + car.LevelText(level), 16, new Color(0.75f, 0.9f, 1f)));
            var cost = Campaign.UpgradeCost(car);
            if (cost == null) { box.AddChild(Wrap("Fully upgraded.", 16, new Color(0.7f, 1f, 0.7f))); continue; }
            bool afford = Campaign.Silver >= cost.Value.Silver && Campaign.Salvage >= cost.Value.Salvage;
            var b = new Button
            {
                Text = $"{(level == 0 ? "Build" : "Upgrade")}: {car.LevelText(level + 1)}   (${cost.Value.Silver}, {cost.Value.Salvage} salvage)",
                CustomMinimumSize = new Vector2(0, 44),
                Disabled = !afford,
                Alignment = HorizontalAlignment.Left,
            };
            b.AddThemeFontSizeOverride("font_size", 17);
            var id = car.Id;
            b.Pressed += () =>
            {
                var err = Campaign.Upgrade(id);
                if (err != null) { Say(err, false); return; }
                Sfx.Ui("cash_register");
                Say($"The {TrainCarDef.Find(id).Name} is now level {Campaign.Car(id)}.");
                RefreshAll();
                Changed?.Invoke();
            };
            box.AddChild(b);
        }
    }

    // ---------------------------------------------------------------- Crew
    private Control BuildCrewTab(Control parent)
    {
        var page = Page(parent);
        var scroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        page.AddChild(scroll);
        _crewList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _crewList.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(_crewList);
        return page;
    }

    private void RefreshCrew()
    {
        foreach (var c in _crewList.GetChildren()) c.QueueFree();
        _crewList.AddChild(Wrap($"One crew member rides out on each stop and uses their own bonus. Everyone else stays on the train and helps from there. Bunks: {Campaign.Hired.Count}/{Campaign.CrewCap}.", 17));
        foreach (var ch in CharacterDef.All)
        {
            bool hired = Campaign.Hired.Contains(ch.Id);
            bool rider = Campaign.RiderId == ch.Id;
            var panel = new PanelContainer();
            _crewList.AddChild(panel);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 14);
            panel.AddChild(row);

            var swatch = new VBoxContainer();
            foreach (var col in new[] { ch.HatColor, ch.Coat, ch.Shirt, ch.Pants })
                swatch.AddChild(new ColorRect { Color = col, CustomMinimumSize = new Vector2(34, 16) });
            row.AddChild(swatch);

            var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.AddChild(text);
            string tag = rider ? "RIDING OUT" : hired ? "on the train" : "";
            text.AddChild(UiTheme.Label($"{ch.Name}  -  {ch.Title}   {tag}", 21, rider ? new Color(1f, 0.6f, 0.45f) : UiTheme.GoldText, HorizontalAlignment.Left));
            text.AddChild(Wrap(ch.Bio, 15, new Color(0.8f, 0.72f, 0.58f)));
            text.AddChild(Wrap("On a stop: " + ch.RunText, 16));
            text.AddChild(Wrap("On the train: " + ch.TrainText, 16, new Color(0.75f, 0.9f, 1f)));

            var buttons = new VBoxContainer { CustomMinimumSize = new Vector2(190, 0) };
            row.AddChild(buttons);
            var id = ch.Id;
            if (hired)
            {
                var ride = new Button { Text = rider ? "Riding out" : "Ride out", Disabled = rider, CustomMinimumSize = new Vector2(0, 40) };
                ride.Pressed += () => { Campaign.SetRider(id); Say($"{ch.Name} will ride out on the next stop."); RefreshAll(); Changed?.Invoke(); };
                buttons.AddChild(ride);
                if (ch != CharacterDef.Drifter)
                {
                    var dismiss = new Button { Text = "Dismiss", CustomMinimumSize = new Vector2(0, 36) };
                    dismiss.Pressed += () => { var err = Campaign.Dismiss(id); Say(err ?? $"{ch.Name} packs up and leaves the train.", err == null); RefreshAll(); Changed?.Invoke(); };
                    buttons.AddChild(dismiss);
                }
            }
            else
            {
                bool can = Campaign.CanHire(ch, out var why);
                var hire = new Button { Text = $"Hire  (${ch.HireCost})", Disabled = !can, CustomMinimumSize = new Vector2(0, 40), TooltipText = why ?? "" };
                hire.Pressed += () =>
                {
                    var err = Campaign.Hire(id);
                    if (err != null) { Say(err, false); return; }
                    Sfx.Ui("cash_register");
                    Say($"{ch.Name} throws a bedroll in the bunk car.");
                    RefreshAll();
                    Changed?.Invoke();
                };
                buttons.AddChild(hire);
                if (!can) buttons.AddChild(Wrap(why, 14, new Color(1f, 0.6f, 0.5f)));
            }
        }
    }

    private static Label Wrap(string text, int size, Color? color = null)
    {
        var l = UiTheme.Label(text, size, color, HorizontalAlignment.Left);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(120, 0);
        return l;
    }
}
