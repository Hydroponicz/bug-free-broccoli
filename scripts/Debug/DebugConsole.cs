using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace GravedustGulch;

/// <summary>
/// In-game developer console.
///   F1 or `  open / close (the game freezes while it's open)
///   F3       toggle the performance / stats overlay
///   Tab      autocomplete commands and their arguments
///   Up/Down  command history
/// Commands live in DebugCommands.cs. Every new feature should get commands there.
/// Enabled in the editor and debug exports; in release exports only with `-- --debug-console`.
/// </summary>
public partial class DebugConsole : CanvasLayer
{
    public static bool IsAllowed =>
        OS.IsDebugBuild() || Array.IndexOf(OS.GetCmdlineUserArgs(), "--debug-console") >= 0;

    public static bool IsOpen { get; private set; }
    public static bool OverlayVisible { get; private set; }

    public Main Main;
    public readonly SortedDictionary<string, DebugCommand> Commands = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Commands in the order they were registered (keeps 'help' grouped sensibly).</summary>
    public readonly List<DebugCommand> Ordered = new();

    private PanelContainer _panel;
    private RichTextLabel _output;
    private LineEdit _input;
    private Label _overlay;
    private readonly List<string> _history = new();
    private int _historyIndex = -1;
    private float _overlayTimer;

    // Colours used in output
    public const string CCmd = "#ffd27a", CArg = "#9fd3ff", COk = "#9dff9d", CErr = "#ff7a6a", CDim = "#b8a58a";

    public override void _Ready()
    {
        Layer = 100;
        ProcessMode = ProcessModeEnum.Always;
        DebugCommands.Register(this, Main);
        BuildUi();
        Print($"[color={CDim}]Gravedust Gulch debug console. Type [color={CCmd}]help[/color] to list commands. " +
              $"[color={CCmd}]Tab[/color] autocompletes, [color={CCmd}]Up/Down[/color] = history, [color={CCmd}]F1[/color] closes.[/color]");
    }

    public override void _ExitTree()
    {
        // The scene reloads on restart; never leave a stale "open" flag behind.
        IsOpen = false;
    }

    public void Add(DebugCommand cmd)
    {
        if (Commands.TryGetValue(cmd.Name, out var old)) Ordered.Remove(old);
        Commands[cmd.Name] = cmd;
        Ordered.Add(cmd);
    }

    // ---------------- UI ----------------
    private void BuildUi()
    {
        var root = new Control { Theme = UiTheme.Build(), MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        _overlay = UiTheme.Label("", 15, new Color(0.75f, 1f, 0.75f), HorizontalAlignment.Left);
        _overlay.Position = new Vector2(18, 62);
        _overlay.Visible = false;
        root.AddChild(_overlay);

        _panel = new PanelContainer { Visible = false };
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        _panel.OffsetBottom = 430;
        _panel.AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(0.06f, 0.04f, 0.03f, 0.94f), UiTheme.GoldText, 2, 0, 10));
        root.AddChild(_panel);

        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 12);
        _panel.AddChild(h);

        // Left: output + input
        var left = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        h.AddChild(left);
        left.AddChild(UiTheme.Label("DEBUG CONSOLE   (F1 / ` to close,  F3 stats overlay)", 16, UiTheme.GoldText, HorizontalAlignment.Left));
        _output = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollFollowing = true,
            SelectionEnabled = true,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        _output.AddThemeFontSizeOverride("normal_font_size", 16);
        _output.AddThemeFontSizeOverride("bold_font_size", 16);
        left.AddChild(_output);
        _input = new LineEdit { PlaceholderText = "type a command, e.g.  spawn miner 10   (Tab to autocomplete)", CaretBlink = true };
        _input.AddThemeFontSizeOverride("font_size", 18);
        _input.TextSubmitted += Submit;
        left.AddChild(_input);

        // Right: one-click quick actions (each runs a normal command, so you learn them too)
        var right = new VBoxContainer { CustomMinimumSize = new Vector2(230, 0) };
        right.AddThemeConstantOverride("separation", 4);
        h.AddChild(right);
        right.AddChild(UiTheme.Label("QUICK ACTIONS", 16, UiTheme.GoldText));
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        right.AddChild(grid);
        foreach (var (label, command) in DebugCommands.QuickActions)
        {
            var b = new Button { Text = label, TooltipText = command, CustomMinimumSize = new Vector2(112, 34), FocusMode = Control.FocusModeEnum.None };
            b.AddThemeFontSizeOverride("font_size", 13);
            var cmd = command;
            b.Pressed += () => Submit(cmd);
            grid.AddChild(b);
        }
    }

    public void Print(string bbcode) => _output.AppendText(bbcode + "\n");
    public void Clear() => _output.Clear();

    // ---------------- Open / close ----------------
    public void Toggle()
    {
        if (IsOpen) Close(); else Open();
    }

    public void Open()
    {
        IsOpen = true;
        _panel.Visible = true;
        Freeze();
        _input.CallDeferred(Control.MethodName.GrabFocus);
    }

    public void Close()
    {
        IsOpen = false;
        _panel.Visible = false;
        _input.ReleaseFocus();
        // Hand control back according to what the game is doing now (a command may have changed it).
        bool playing = Main != null && Main.StateName == "Playing";
        // The train keeps rolling on the title screen and while you walk around it.
        bool live = playing || (Main != null && Main.Train != null && Main.StateName is "Title" or "Hub" or "HubMenu");
        GetTree().Paused = !live;
        Input.MouseMode = playing ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
    }

    private void Freeze()
    {
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    public void SetOverlay(bool on)
    {
        OverlayVisible = on;
        _overlay.Visible = on;
    }

    // ---------------- Input ----------------
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } key) return;

        if (!key.Echo && (key.PhysicalKeycode == Key.F1 || key.PhysicalKeycode == Key.Quoteleft))
        {
            Toggle();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!key.Echo && key.PhysicalKeycode == Key.F3)
        {
            SetOverlay(!OverlayVisible);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!IsOpen) return;

        switch (key.PhysicalKeycode)
        {
            case Key.Escape:
                Close();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Tab:
                Autocomplete();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Up:
                BrowseHistory(-1);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Down:
                BrowseHistory(1);
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    private void BrowseHistory(int dir)
    {
        if (_history.Count == 0) return;
        _historyIndex = _historyIndex < 0 ? _history.Count : _historyIndex;
        _historyIndex = Mathf.Clamp(_historyIndex + dir, 0, _history.Count);
        _input.Text = _historyIndex < _history.Count ? _history[_historyIndex] : "";
        _input.CaretColumn = _input.Text.Length;
    }

    // ---------------- Running commands ----------------
    public void Submit(string text)
    {
        text = text.Trim();
        _input.Clear();
        if (text.Length == 0) return;
        if (_history.Count == 0 || _history[^1] != text) _history.Add(text);
        _historyIndex = -1;
        Print($"[color={CDim}]>[/color] [color={CCmd}]{Escape(text)}[/color]");
        Execute(text);
        if (IsOpen) Freeze(); // a command (e.g. start) may have unpaused the game
        _input.CallDeferred(Control.MethodName.GrabFocus);
    }

    /// <summary>Run a command line. Several commands can be chained with ';'.</summary>
    public void Execute(string line)
    {
        foreach (var part in line.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var tokens = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (!Commands.TryGetValue(tokens[0], out var cmd))
            {
                var close = Commands.Keys.Where(k => k.StartsWith(tokens[0][..1], StringComparison.OrdinalIgnoreCase)).Take(6);
                Print($"[color={CErr}]Unknown command '{Escape(tokens[0])}'.[/color] Try [color={CCmd}]help[/color]" +
                      (close.Any() ? $"  (did you mean: {string.Join(", ", close)}?)" : ""));
                continue;
            }
            try
            {
                var result = cmd.Run(tokens.Skip(1).ToArray());
                if (!string.IsNullOrEmpty(result)) Print(result);
            }
            catch (Exception ex)
            {
                Print($"[color={CErr}]Error:[/color] {Escape(ex.Message)}\n[color={CDim}]Usage: {cmd.Name} {Escape(cmd.Usage)}[/color]");
            }
        }
    }

    private void Autocomplete()
    {
        string text = _input.Text;
        var tokens = text.Split(' ');
        string current = tokens[^1];
        IEnumerable<string> options;

        if (tokens.Length == 1)
        {
            options = Commands.Keys;
        }
        else
        {
            if (!Commands.TryGetValue(tokens[0], out var cmd) || cmd.Suggest == null) return;
            options = cmd.Suggest(tokens.Length - 2) ?? Enumerable.Empty<string>();
        }

        var matches = options.Where(o => o.StartsWith(current, StringComparison.OrdinalIgnoreCase)).Distinct().ToList();
        if (matches.Count == 0) return;

        string completion = matches.Count == 1 ? matches[0] + " " : CommonPrefix(matches);
        if (matches.Count > 1)
            Print($"[color={CDim}]{string.Join("   ", matches)}[/color]");
        tokens[^1] = completion.Length >= current.Length ? completion : current;
        _input.Text = string.Join(" ", tokens);
        _input.CaretColumn = _input.Text.Length;
    }

    private static string CommonPrefix(List<string> items)
    {
        string prefix = items[0];
        foreach (var s in items)
            while (!s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) prefix = prefix[..^1];
        return prefix;
    }

    public static string Escape(string s) => s.Replace("[", "[lb]");

    // ---------------- Overlay ----------------
    public override void _Process(double delta)
    {
        if (!OverlayVisible || Main == null) return;
        _overlayTimer -= (float)delta;
        if (_overlayTimer > 0f) return;
        _overlayTimer = 0.25f;

        var p = Main.Player;
        var pos = p.GlobalPosition;
        int t = (int)Main.RunTime;
        _overlay.Text =
            $"FPS {Engine.GetFramesPerSecond()}   frame {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.0} ms   " +
            $"physics {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000:0.0} ms\n" +
            $"draw calls {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):0}   " +
            $"nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount):0}   " +
            $"mem {Performance.GetMonitor(Performance.Monitor.MemoryStatic) / (1024 * 1024):0} MB\n" +
            $"state {Main.StateName}   time {t / 60:00}:{t % 60:00}   timescale x{Engine.TimeScale:0.##}\n" +
            $"zombies {Main.Enemies.Count}   pickups {Main.Pickups.Count}   kills {Main.Kills}   spawning {(Main.Spawner.Enabled ? "on" : "OFF")}   " +
            $"corpses {Main.Enemies.Corpses?.Count ?? 0}{(Settings.Ragdolls ? "" : " (ragdolls off)")}   bars {Settings.HealthBars}   sfx {(Sfx.Muted ? "MUTED" : $"{Sfx.PlayedCount} played/{Sfx.SkippedCount} limited")}\n" +
            $"player ({pos.X:0.0}, {pos.Y:0.0}, {pos.Z:0.0})   hp {p.Health:0}/{p.Stats.MaxHealth:0}   lvl {p.Level}" +
            $"   xp {p.Xp:0}/{p.XpToNext:0}   ${p.Money}{(p.GodMode ? "   GOD MODE" : "")}{(XRay.Enabled ? "   X-RAY" : "")}\n" +
            TraderLine();
    }

    private string TraderLine()
    {
        var t = Main.Traders.Current;
        if (t != null && IsInstanceValid(t)) return $"trader: visit {t.Visit} {t.State}  leaves in {Mathf.CeilToInt(t.TimeLeft)}s  stock {t.Stock.Count(s => !s.Sold)}/{t.Stock.Count}";
        var next = Main.Traders.NextVisitTime;
        return next.HasValue ? $"trader: next visit at {(int)next.Value / 60}:{(int)next.Value % 60:00}" : "trader: no more visits";
    }
}
