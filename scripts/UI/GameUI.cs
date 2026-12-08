using System;
using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>All 2D UI: HUD, main menu, Options, Almanac, level-up picker, pause and game-over screens.</summary>
public partial class GameUI : CanvasLayer
{
    public event Action StartPressed;      // quick run (no train)
    public event Action HubPressed;        // board the train (continue / start the journey)
    public event Action NewJourneyPressed; // wipe the save and start over
    public event Action StopPressed;       // stop the train at the current town and fight
    public event Action ResumePressed;
    public event Action RestartPressed;
    public event Action TitlePressed;
    public event Action QuitPressed;
    public event Action<UpgradeOption> UpgradeChosen;
    public event Action ShopCloseRequested;
    /// <summary>An Almanac "Test it" button: debug commands to run in a run.</summary>
    public event Action<string> TestRequested;

    private Control _root;
    private Control _hud, _title, _levelUp, _pause, _gameOver;
    private ShopMenu _shop;
    private OptionsMenu _options;
    private AlmanacMenu _almanac;
    private TrainHub _hub;
    private Button _boardButton, _newJourneyButton, _pauseQuitButton, _rideAgainButton, _toTrainButton;
    private bool _confirmNewJourney;
    private Control _returnTo; // the screen Options / Almanac go back to
    private Label _moneyLabel, _traderPrompt, _traderTimer;
    private Control _traderArrow;
    private ProgressBar _hpBar, _xpBar;
    private Label _hpLabel, _levelLabel, _timeLabel, _killsLabel, _loadoutLabel, _announce;
    private ColorRect _damageFlash;
    private VBoxContainer _choiceBox;
    private Label _gameOverTitle, _gameOverStats;
    private List<UpgradeOption> _currentChoices = new();
    private Tween _announceTween;
    private bool _choicesArmed;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        // Every button anywhere (menus, shop, Almanac, debug console) clicks.
        GetTree().NodeAdded += OnNodeAdded;
        _root = new Control { Theme = UiTheme.Build(), MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        BuildHud();
        BuildTitle();
        BuildLevelUp();
        BuildPause();
        BuildGameOver();
        _shop = new ShopMenu();
        _shop.CloseRequested += () => ShopCloseRequested?.Invoke();
        _root.AddChild(_shop);
        _options = new OptionsMenu();
        _options.Closed += BackFromSubmenu;
        _root.AddChild(_options);
        _almanac = new AlmanacMenu();
        _almanac.Closed += BackFromSubmenu;
        _almanac.TestRequested += cmd => { _almanac.Visible = false; TestRequested?.Invoke(cmd); };
        _root.AddChild(_almanac);
        _hub = new TrainHub();
        _hub.StopRequested += () => StopPressed?.Invoke();
        _hub.MenuRequested += () => TitlePressed?.Invoke();
        _root.AddChild(_hub);
        HideAll();
    }

    public override void _ExitTree() => GetTree().NodeAdded -= OnNodeAdded;

    private static void OnNodeAdded(Node n)
    {
        if (n is BaseButton b) b.Pressed += () => Sfx.Ui("ui_click");
    }

    // ---------- HUD ----------
    private void BuildHud()
    {
        _hud = FullRect(_root);
        _hud.MouseFilter = Control.MouseFilterEnum.Ignore;

        _damageFlash = new ColorRect { Color = new Color(0.6f, 0f, 0f, 0f), MouseFilter = Control.MouseFilterEnum.Ignore };
        _damageFlash.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hud.AddChild(_damageFlash);

        // XP bar across the top
        _xpBar = UiTheme.Bar(new Color(1f, 0.75f, 0.2f), new Color(0.1f, 0.07f, 0.05f, 0.8f), 18);
        _xpBar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        _xpBar.OffsetLeft = 12; _xpBar.OffsetRight = -12; _xpBar.OffsetTop = 10; _xpBar.OffsetBottom = 28;
        _hud.AddChild(_xpBar);

        _levelLabel = UiTheme.Label("LV 1", 20, UiTheme.GoldText, HorizontalAlignment.Left);
        _levelLabel.Position = new Vector2(18, 32);
        _hud.AddChild(_levelLabel);

        _timeLabel = UiTheme.Label("00:00", 40);
        _timeLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        _timeLabel.OffsetTop = 32; _timeLabel.OffsetLeft = -150; _timeLabel.OffsetRight = 150;
        _hud.AddChild(_timeLabel);

        var sub = UiTheme.Label("SURVIVE TILL DAWN", 14, new Color(0.85f, 0.75f, 0.6f));
        sub.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        sub.OffsetTop = 80; sub.OffsetLeft = -150; sub.OffsetRight = 150;
        _hud.AddChild(sub);

        _killsLabel = UiTheme.Label("Kills: 0", 22, null, HorizontalAlignment.Right);
        _killsLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _killsLabel.OffsetLeft = -260; _killsLabel.OffsetRight = -18; _killsLabel.OffsetTop = 32;
        _hud.AddChild(_killsLabel);

        _moneyLabel = UiTheme.Label("$0", 24, new Color(0.85f, 0.9f, 1f), HorizontalAlignment.Right);
        _moneyLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _moneyLabel.OffsetLeft = -460; _moneyLabel.OffsetRight = -18; _moneyLabel.OffsetTop = 62;
        _hud.AddChild(_moneyLabel);

        _traderTimer = UiTheme.Label("", 18, UiTheme.GoldText, HorizontalAlignment.Right);
        _traderTimer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _traderTimer.OffsetLeft = -360; _traderTimer.OffsetRight = -18; _traderTimer.OffsetTop = 94;
        _hud.AddChild(_traderTimer);

        _traderPrompt = UiTheme.Label("", 26, UiTheme.GoldText);
        _traderPrompt.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        _traderPrompt.OffsetTop = -150; _traderPrompt.OffsetBottom = -110; _traderPrompt.OffsetLeft = -400; _traderPrompt.OffsetRight = 400;
        _hud.AddChild(_traderPrompt);

        // Edge-of-screen arrow pointing at the trader's wagon when it's off-screen
        _traderArrow = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _traderArrow.AddChild(new Polygon2D
        {
            Polygon = new[] { new Vector2(22, 0), new Vector2(-12, -14), new Vector2(-4, 0), new Vector2(-12, 14) },
            Color = UiTheme.GoldText,
        });
        var arrowLabel = UiTheme.Label("$", 22, UiTheme.GoldText);
        arrowLabel.Position = new Vector2(-40, -16);
        arrowLabel.Size = new Vector2(20, 30);
        _traderArrow.AddChild(arrowLabel);
        _hud.AddChild(_traderArrow);

        _announce = UiTheme.Label("", 42, UiTheme.Blood);
        _announce.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        _announce.OffsetTop = 130; _announce.OffsetLeft = -500; _announce.OffsetRight = 500;
        _announce.AddThemeConstantOverride("outline_size", 10);
        _hud.AddChild(_announce);

        // Health bottom-left
        var hpBox = new VBoxContainer();
        hpBox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        hpBox.OffsetLeft = 18; hpBox.OffsetTop = -80; hpBox.OffsetRight = 380; hpBox.OffsetBottom = -18;
        _hud.AddChild(hpBox);
        _hpLabel = UiTheme.Label("HP 100 / 100", 20, null, HorizontalAlignment.Left);
        hpBox.AddChild(_hpLabel);
        _hpBar = UiTheme.Bar(new Color(0.75f, 0.12f, 0.08f), new Color(0.1f, 0.05f, 0.04f, 0.85f), 22);
        hpBox.AddChild(_hpBar);

        // Loadout bottom-right
        _loadoutLabel = UiTheme.Label("", 18, null, HorizontalAlignment.Right);
        _loadoutLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        _loadoutLabel.OffsetLeft = -420; _loadoutLabel.OffsetTop = -200; _loadoutLabel.OffsetRight = -18; _loadoutLabel.OffsetBottom = -18;
        _loadoutLabel.VerticalAlignment = VerticalAlignment.Bottom;
        _hud.AddChild(_loadoutLabel);
    }

    public void UpdateHud(Player p, float time, int kills)
    {
        _hpBar.Value = p.Health / p.Stats.MaxHealth;
        _hpLabel.Text = $"HP {Mathf.CeilToInt(p.Health)} / {Mathf.RoundToInt(p.Stats.MaxHealth)}";
        _xpBar.Value = p.Xp / p.XpToNext;
        _levelLabel.Text = $"LV {p.Level}";
        int t = (int)time;
        _timeLabel.Text = $"{t / 60:00}:{t % 60:00}";
        _killsLabel.Text = $"Kills: {kills}";

        var lines = new List<string>();
        foreach (var w in p.Weapons) lines.Add($"{w.DisplayName}  Lv {w.Level}{(w.IsMaxed ? " (MAX)" : "")}");
        _loadoutLabel.Text = string.Join("\n", lines);

        var c = _damageFlash.Color;
        c.A = Mathf.Max(0f, c.A - (float)GetProcessDeltaTime() * 1.5f);
        _damageFlash.Color = c;
    }

    /// <summary>Money counter, "press E" prompt, departure timer and the off-screen arrow.</summary>
    public void UpdateTrader(Player p, Trader trader, Camera3D cam)
    {
        _moneyLabel.Text = Campaign.InRun ? $"Coal {p.RunCoal}   Salvage {p.RunSalvage}   ${p.Money}" : $"${p.Money}";
        bool parked = trader != null && IsInstanceValid(trader) && trader.State == Trader.Phase.Parked;
        bool inRange = parked && trader.PlayerInRange(p.GlobalPosition);
        _traderPrompt.Text = inRange ? $"[E]  Trade with {TraderStock.TraderName}" : "";

        if (parked) _traderTimer.Text = $"Doc leaves in {Mathf.CeilToInt(trader.TimeLeft)}s";
        else if (trader != null && IsInstanceValid(trader) && trader.State == Trader.Phase.Arriving) _traderTimer.Text = "Doc's wagon is rolling in...";
        else _traderTimer.Text = "";

        _traderArrow.Visible = false;
        if (trader == null || !IsInstanceValid(trader) || trader.State == Trader.Phase.Leaving || cam == null || inRange) return;

        var target = trader.GlobalPosition + new Vector3(0, 2f, 0);
        var size = GetViewport().GetVisibleRect().Size;
        var center = size / 2f;
        bool behind = cam.IsPositionBehind(target);
        var screen = cam.UnprojectPosition(target);
        if (behind) screen = center - (screen - center) * 1000f; // mirror so the arrow points the right way
        const float margin = 60f;
        bool onScreen = !behind && screen.X > margin && screen.X < size.X - margin && screen.Y > margin && screen.Y < size.Y - margin;
        if (onScreen) return;

        var dir = (screen - center).Normalized();
        if (dir == Vector2.Zero) dir = Vector2.Up;
        // Push the arrow out to the screen edge along dir
        float tx = dir.X != 0 ? (center.X - margin) / Mathf.Abs(dir.X) : float.MaxValue;
        float ty = dir.Y != 0 ? (center.Y - margin) / Mathf.Abs(dir.Y) : float.MaxValue;
        _traderArrow.Position = center + dir * Mathf.Min(tx, ty);
        _traderArrow.Rotation = dir.Angle();
        _traderArrow.Visible = true;
    }

    public void ShowShop(Trader trader, ShopContext ctx)
    {
        HideAll();
        _hud.Visible = true;
        _traderPrompt.Text = "";
        _shop.Visible = true;
        _shop.Open(trader, ctx);
    }

    public void FlashDamage() => _damageFlash.Color = new Color(0.6f, 0f, 0f, 0.35f);

    public void Announce(string text)
    {
        _announce.Text = text;
        _announce.Modulate = Colors.White;
        _announceTween?.Kill();
        _announceTween = CreateTween();
        _announceTween.TweenInterval(2.2);
        _announceTween.TweenProperty(_announce, "modulate:a", 0f, 0.8f);
    }

    // ---------- Options / Almanac (opened from the main menu or the pause menu) ----------
    public bool SubmenuOpen => _options.Visible || _almanac.Visible;

    public void OpenOptions() => OpenSubmenu(() => _options.Open());
    public void OpenAlmanac() => OpenSubmenu(() => _almanac.Open());

    private void OpenSubmenu(Action open)
    {
        _returnTo = _title.Visible ? _title : _pause.Visible ? _pause : _returnTo;
        _title.Visible = _pause.Visible = false;
        open();
    }

    private void BackFromSubmenu()
    {
        _options.Visible = _almanac.Visible = false;
        if (_returnTo != null) { _returnTo.Visible = true; FocusFirstButton(_returnTo); }
    }

    /// <summary>Close whichever submenu is open (Esc). Returns false if none was.</summary>
    public bool CloseSubmenu()
    {
        if (_options.Visible) { _options.Close(); return true; }
        if (_almanac.Visible) { _almanac.Close(); return true; }
        return false;
    }

    // ---------- Main menu ----------
    private void BuildTitle()
    {
        _title = FullRect(_root);
        _title.AddChild(Dim(0.55f));
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _title.AddChild(center);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        center.AddChild(v);

        var title = UiTheme.Label("GRAVEDUST GULCH", 72, UiTheme.GoldText);
        title.AddThemeConstantOverride("outline_size", 14);
        v.AddChild(title);
        v.AddChild(UiTheme.Label("The dead won't stay buried. Ride the rails, clear the towns.", 22));
        v.AddChild(new Control { CustomMinimumSize = new Vector2(0, 20) });
        _boardButton = MakeButton("Board the Train", () => HubPressed?.Invoke());
        v.AddChild(_boardButton);
        _newJourneyButton = MakeButton("New Journey", () =>
        {
            if (!_confirmNewJourney) { _confirmNewJourney = true; _newJourneyButton.Text = "Really start over? Click again"; return; }
            _confirmNewJourney = false;
            NewJourneyPressed?.Invoke();
        });
        v.AddChild(_newJourneyButton);
        v.AddChild(MakeButton("Quick Run (no train)", () => StartPressed?.Invoke()));
        v.AddChild(MakeButton("Almanac", OpenAlmanac));
        v.AddChild(MakeButton("Options", OpenOptions));
        v.AddChild(MakeButton("Quit", () => QuitPressed?.Invoke()));
        v.AddChild(new Control { CustomMinimumSize = new Vector2(0, 20) });
        v.AddChild(UiTheme.Label($"v{GameVersion.Current}", 14, new Color(0.7f, 0.62f, 0.5f)));
        v.AddChild(UiTheme.Label("WASD / Left Stick: move    Mouse / Right Stick: look\nSpace / A: jump    Esc / Start: pause\nYour weapons fire automatically.", 16, new Color(0.85f, 0.78f, 0.65f)));
    }

    // ---------- Level up ----------
    private void BuildLevelUp()
    {
        _levelUp = FullRect(_root);
        _levelUp.AddChild(Dim(0.6f));
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _levelUp.AddChild(center);
        var panel = new PanelContainer();
        center.AddChild(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 12);
        panel.AddChild(v);
        v.AddChild(UiTheme.Label("LEVEL UP!", 44, UiTheme.GoldText));
        v.AddChild(UiTheme.Label("Pick your reward, partner  (1 / 2 / 3)", 18));
        _choiceBox = new VBoxContainer();
        _choiceBox.AddThemeConstantOverride("separation", 10);
        v.AddChild(_choiceBox);
    }

    public void ShowLevelUp(List<UpgradeOption> options)
    {
        HideAll();
        _hud.Visible = true;
        _levelUp.Visible = true;
        _currentChoices = options;
        foreach (var child in _choiceBox.GetChildren()) child.QueueFree();
        Button first = null;
        for (int i = 0; i < options.Count; i++)
        {
            var opt = options[i];
            var b = MakeButton($"{i + 1}.  [{opt.Tag}]  {opt.Title}\n{opt.Description}", () => Choose(opt));
            b.CustomMinimumSize = new Vector2(560, 84);
            b.Alignment = HorizontalAlignment.Left;
            b.Disabled = true; // brief guard so a held jump/attack key doesn't pick by accident
            _choiceBox.AddChild(b);
            first ??= b;
        }
        _choicesArmed = false;
        GetTree().CreateTimer(0.35, processAlways: true).Timeout += () =>
        {
            _choicesArmed = true;
            foreach (var child in _choiceBox.GetChildren())
                if (child is Button btn && IsInstanceValid(btn) && !btn.IsQueuedForDeletion()) btn.Disabled = false;
            if (IsInstanceValid(first)) first.GrabFocus();
        };
    }

    private void Choose(UpgradeOption opt)
    {
        if (!_levelUp.Visible || !_choicesArmed) return;
        _levelUp.Visible = false;
        UpgradeChosen?.Invoke(opt);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (SubmenuOpen && (e.IsActionPressed(GameInput.Pause) || e.IsActionPressed("ui_cancel")))
        {
            // Esc / B backs out of Options or the Almanac before anything else sees it.
            GetViewport().SetInputAsHandled();
            CloseSubmenu();
            return;
        }
        if (_levelUp.Visible && e is InputEventKey { Pressed: true, Echo: false } key)
        {
            int idx = key.PhysicalKeycode switch { Key.Key1 => 0, Key.Key2 => 1, Key.Key3 => 2, _ => -1 };
            if (idx >= 0 && idx < _currentChoices.Count)
            {
                GetViewport().SetInputAsHandled();
                Choose(_currentChoices[idx]);
            }
        }
    }

    // ---------- Pause ----------
    private void BuildPause()
    {
        _pause = FullRect(_root);
        _pause.AddChild(Dim(0.5f));
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _pause.AddChild(center);
        var panel = new PanelContainer();
        center.AddChild(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 12);
        panel.AddChild(v);
        v.AddChild(UiTheme.Label("PAUSED", 44, UiTheme.GoldText));
        v.AddChild(MakeButton("Resume", () => ResumePressed?.Invoke()));
        v.AddChild(MakeButton("Almanac", OpenAlmanac));
        v.AddChild(MakeButton("Options", OpenOptions));
        v.AddChild(MakeButton("Restart Run", () => RestartPressed?.Invoke()));
        _pauseQuitButton = MakeButton("Quit to Title", () => TitlePressed?.Invoke());
        v.AddChild(_pauseQuitButton);
        v.AddChild(MakeButton("Quit Game", () => QuitPressed?.Invoke()));
    }

    // ---------- Game over ----------
    private void BuildGameOver()
    {
        _gameOver = FullRect(_root);
        _gameOver.AddChild(Dim(0.65f));
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _gameOver.AddChild(center);
        var panel = new PanelContainer();
        center.AddChild(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 12);
        panel.AddChild(v);
        _gameOverTitle = UiTheme.Label("", 48, UiTheme.Blood);
        v.AddChild(_gameOverTitle);
        _gameOverStats = UiTheme.Label("", 22);
        v.AddChild(_gameOverStats);
        _toTrainButton = MakeButton("Back to the Train", () => HubPressed?.Invoke());
        v.AddChild(_toTrainButton);
        _rideAgainButton = MakeButton("Ride Again", () => RestartPressed?.Invoke());
        v.AddChild(_rideAgainButton);
        v.AddChild(MakeButton("Quit to Title", () => TitlePressed?.Invoke()));
        v.AddChild(MakeButton("Quit Game", () => QuitPressed?.Invoke()));
    }

    // ---------- Screen switching ----------
    public void ShowTitle()
    {
        HideAll();
        _title.Visible = true;
        _boardButton.Text = Campaign.HasSave ? "Continue Journey" : "Board the Train";
        _newJourneyButton.Visible = Campaign.HasSave;
        _newJourneyButton.Text = "New Journey";
        _confirmNewJourney = false;
        FocusFirstButton(_title);
    }

    public void ShowHub() { HideAll(); _hub.Open(); }
    public void ShowHud() { HideAll(); _hud.Visible = true; }
    public void ShowPause()
    {
        HideAll();
        _hud.Visible = true;
        _pause.Visible = true;
        _pauseQuitButton.Text = Campaign.InRun ? "Abandon Stop (lose the haul)" : "Quit to Title";
        FocusFirstButton(_pause);
    }

    public void ShowGameOver(bool won, float time, int level, int kills, Campaign.Haul haul = null)
    {
        HideAll();
        _gameOver.Visible = true;
        _gameOverTitle.Text = won ? "DAWN BREAKS. YOU LIVED." : "PUSHIN' UP DAISIES";
        _gameOverTitle.AddThemeColorOverride("font_color", won ? UiTheme.GoldText : UiTheme.Blood);
        int t = (int)time;
        _gameOverStats.Text = $"Survived {t / 60:00}:{t % 60:00}\nReached level {level}\nZombies put down: {kills}";
        if (haul != null)
        {
            _gameOverStats.Text += haul.Survived
                ? $"\n\n{haul.Town} {(haul.FirstClear ? "is cleared!" : "is quiet again.")}\nBrought back to the train:\n" +
                  $"{haul.Coal} coal   {haul.Salvage} salvage   ${haul.Silver} silver" +
                  (haul.CoalLostToFullTender > 0 ? $"\n({haul.CoalLostToFullTender} coal left behind: the tender is full)" : "")
                : $"\n\nThe haul from {haul.Town} is lost.\nYour crew drags you back to the train.";
        }
        _toTrainButton.Visible = haul != null;
        _rideAgainButton.Visible = haul == null;
        FocusFirstButton(_gameOver);
    }

    private void HideAll()
    {
        _hud.Visible = _title.Visible = _levelUp.Visible = _pause.Visible = _gameOver.Visible = false;
        if (_shop != null) _shop.Visible = false;
        if (_options != null) _options.Visible = false;
        if (_almanac != null) _almanac.Visible = false;
        if (_hub != null) _hub.Visible = false;
    }

    // ---------- Helpers ----------
    private static Control FullRect(Control parent)
    {
        var c = new Control();
        c.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        parent.AddChild(c);
        return c;
    }

    private static ColorRect Dim(float alpha)
    {
        var r = new ColorRect { Color = new Color(0.05f, 0.02f, 0.02f, alpha) };
        r.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return r;
    }

    private static Button MakeButton(string text, Action onPressed)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(320, 52) };
        b.Pressed += onPressed;
        return b;
    }

    private static void FocusFirstButton(Node node)
    {
        foreach (var child in node.FindChildren("*", "Button", true, false))
        {
            if (child is Button b) { b.CallDeferred(Control.MethodName.GrabFocus); return; }
        }
    }
}
