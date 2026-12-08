using System;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Options screen (from the main menu and the pause menu). Every change applies at once and is
/// saved to user://settings.cfg. To add an option: add it to Settings, then add a row in Build().
/// </summary>
public partial class OptionsMenu : Control
{
    public event Action Closed;

    private VBoxContainer _rows;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var dim = new ColorRect { Color = new Color(0.05f, 0.02f, 0.02f, 0.6f) };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(720, 0) };
        center.AddChild(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        panel.AddChild(v);
        v.AddChild(UiTheme.Label("OPTIONS", 44, UiTheme.GoldText));

        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(680, 480), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        v.AddChild(scroll);
        _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _rows.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_rows);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 16);
        v.AddChild(buttons);
        var reset = new Button { Text = "Reset to Defaults", CustomMinimumSize = new Vector2(240, 48) };
        reset.Pressed += () => { Settings.ResetToDefaults(); Rebuild(); };
        buttons.AddChild(reset);
        var back = new Button { Text = "Back", CustomMinimumSize = new Vector2(240, 48) };
        back.Pressed += Close;
        buttons.AddChild(back);

        Rebuild();
    }

    public void Open()
    {
        Visible = true;
        Rebuild();
        foreach (var n in FindChildren("*", "Button", true, false))
            if (n is Button b && b.Text == "Back") { b.CallDeferred(Control.MethodName.GrabFocus); break; }
    }

    public void Close()
    {
        Visible = false;
        Closed?.Invoke();
    }

    private void Rebuild()
    {
        if (_rows == null) return;
        foreach (var c in _rows.GetChildren()) c.QueueFree();

        Header("Controls");
        Slider("Mouse sensitivity", 0.2f, 3f, 0.05f, Settings.MouseSensitivity, x => Settings.MouseSensitivity = x, x => $"{x:0.00}x");
        Toggle("Invert look up/down", Settings.InvertY, x => Settings.InvertY = x);

        Header("Camera");
        Choice("Camera style", new[] { "Over the shoulder", "Classic (high orbit)" }, Settings.ShoulderCamera ? 0 : 1, i => Settings.ShoulderCamera = i == 0);
        Toggle("Left shoulder (Q swaps in game)", Settings.LeftShoulder, x => Settings.LeftShoulder = x);
        Slider("Shoulder camera distance", 2f, 7f, 0.1f, Settings.CameraDistance, x => Settings.CameraDistance = x, x => $"{x:0.0} m");
        Slider("Field of view", 60f, 100f, 1f, Settings.CameraFov, x => Settings.CameraFov = x, x => $"{x:0} deg");

        Header("Video");
        Toggle("Fullscreen", Settings.Fullscreen, x => Settings.Fullscreen = x);
        Toggle("V-Sync", Settings.VSync, x => Settings.VSync = x);

        Header("Audio");
        Slider("Master volume", 0f, 1f, 0.05f, Settings.MasterVolume, x => Settings.MasterVolume = x, Percent);
        Slider("Effects", 0f, 1f, 0.05f, Settings.EffectsVolume, x => Settings.EffectsVolume = x, Percent);
        Slider("Menus", 0f, 1f, 0.05f, Settings.MenuVolume, x => Settings.MenuVolume = x, Percent);
        Slider("Night ambience", 0f, 1f, 0.05f, Settings.AmbienceVolume, x => Settings.AmbienceVolume = x, Percent);

        Header("Gameplay");
        Toggle("Damage numbers", Settings.DamageNumbers, x => Settings.DamageNumbers = x);
        Choice("Zombie health bars", new[] { "When damaged", "Always", "Off" }, (int)Settings.HealthBars, i => Settings.HealthBars = (HealthBarMode)i);

        Header("Corpses");
        Toggle("Ragdoll corpses", Settings.Ragdolls, x => Settings.Ragdolls = x);
        Slider("Corpses linger for", 0f, 120f, 5f, Settings.CorpseLifetime, x => Settings.CorpseLifetime = x, x => x <= 0f ? "Forever" : $"{x:0} s");
        Slider("Max corpses", 0f, 200f, 10f, Settings.MaxCorpses, x => Settings.MaxCorpses = Mathf.RoundToInt(x), x => x <= 0f ? "None" : $"{x:0}");
    }

    private static string Percent(float x) => $"{Mathf.RoundToInt(x * 100)}%";

    // ---------- Row helpers ----------
    private void Header(string text)
    {
        var l = UiTheme.Label(text, 24, UiTheme.GoldText, HorizontalAlignment.Left);
        _rows.AddChild(l);
    }

    private HBoxContainer Row(string label)
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 12);
        var l = UiTheme.Label(label, 20, null, HorizontalAlignment.Left);
        l.CustomMinimumSize = new Vector2(260, 0);
        h.AddChild(l);
        _rows.AddChild(h);
        return h;
    }

    private void Toggle(string label, bool value, Action<bool> set)
    {
        var cb = new CheckButton { ButtonPressed = value, Text = value ? "On" : "Off" };
        cb.Toggled += on => { set(on); cb.Text = on ? "On" : "Off"; Settings.ApplyAndSave(); };
        Row(label).AddChild(cb);
    }

    private void Slider(string label, float min, float max, float step, float value, Action<float> set, Func<float, string> format)
    {
        var h = Row(label);
        var s = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value, CustomMinimumSize = new Vector2(260, 28), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var val = UiTheme.Label(format(value), 18, null, HorizontalAlignment.Left);
        val.CustomMinimumSize = new Vector2(90, 0);
        s.ValueChanged += x => { set((float)x); val.Text = format((float)x); Settings.Apply(); }; // live (volume, sensitivity)
        s.DragEnded += _ => Settings.ApplyAndSave();
        // Keyboard / gamepad changes don't "drag", so save shortly after those too.
        s.ValueChanged += _ => { if (!s.HasFocus() || Input.IsMouseButtonPressed(MouseButton.Left)) return; Settings.ApplyAndSave(); };
        h.AddChild(s);
        h.AddChild(val);
    }

    private void Choice(string label, string[] options, int selected, Action<int> set)
    {
        var ob = new OptionButton { CustomMinimumSize = new Vector2(260, 40) };
        foreach (var o in options) ob.AddItem(o);
        ob.Selected = selected;
        ob.ItemSelected += i => { set((int)i); Settings.ApplyAndSave(); };
        Row(label).AddChild(ob);
    }
}
