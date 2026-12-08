using System;
using Godot;

namespace GravedustGulch;

/// <summary>
/// The conversation box at the bottom of the screen on the train: speaker, typewriter text and
/// numbered replies (click, 1-9, or pad). E / X finishes the text early; Esc closes.
/// </summary>
public partial class DialogueBox : Control
{
    public event Action Closed;
    public bool IsOpen => Visible;

    private Label _speaker, _subtitle;
    private RichTextLabel _text;
    private VBoxContainer _options;
    private ColorRect _face, _faceHat, _faceSkin;
    private Dialogue _current;
    private Tween _typing;
    private float _armed; // ignore the key press that opened the box

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        OffsetTop = -300; OffsetBottom = -16; OffsetLeft = 60; OffsetRight = -60;
        MouseFilter = MouseFilterEnum.Stop;
        var panel = new PanelContainer();
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(panel);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 18);
        panel.AddChild(row);

        // A tiny "portrait": hat, face and coat colours of whoever's talking.
        var faceBox = new VBoxContainer { CustomMinimumSize = new Vector2(110, 0) };
        faceBox.AddThemeConstantOverride("separation", 0);
        row.AddChild(faceBox);
        _faceHat = new ColorRect { CustomMinimumSize = new Vector2(110, 26) };
        _faceSkin = new ColorRect { CustomMinimumSize = new Vector2(110, 50) };
        _face = new ColorRect { CustomMinimumSize = new Vector2(110, 60) };
        faceBox.AddChild(_faceHat); faceBox.AddChild(_faceSkin); faceBox.AddChild(_face);

        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 6);
        row.AddChild(v);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 14);
        v.AddChild(head);
        _speaker = UiTheme.Label("", 26, UiTheme.GoldText, HorizontalAlignment.Left);
        head.AddChild(_speaker);
        _subtitle = UiTheme.Label("", 17, new Color(0.8f, 0.7f, 0.55f), HorizontalAlignment.Left);
        _subtitle.VerticalAlignment = VerticalAlignment.Bottom;
        head.AddChild(_subtitle);
        _text = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _text.AddThemeFontSizeOverride("normal_font_size", 20);
        _text.AddThemeFontSizeOverride("bold_font_size", 20);
        _text.AddThemeColorOverride("default_color", UiTheme.Parchment);
        v.AddChild(_text);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        v.AddChild(scroll);
        _options = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _options.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_options);
        Visible = false;
    }

    public void Show(Dialogue d)
    {
        _current = d;
        Visible = true;
        _armed = 0.2f;
        _speaker.Text = d.Speaker;
        _subtitle.Text = d.Subtitle;
        var face = d.Portrait;
        _faceHat.Color = face?.HatColor ?? new Color(0.2f, 0.14f, 0.1f);
        _faceSkin.Color = face?.Skin ?? new Color(0.3f, 0.22f, 0.15f);
        _face.Color = face?.Coat ?? new Color(0.25f, 0.18f, 0.12f);
        _faceHat.Visible = _faceSkin.Visible = _face.Visible = face != null;

        _text.Text = d.Text;
        _text.VisibleRatio = 0f;
        _typing?.Kill();
        _typing = CreateTween();
        _typing.TweenProperty(_text, "visible_ratio", 1f, Mathf.Clamp(d.Text.Length / 70f, 0.25f, 2.5f));

        foreach (var c in _options.GetChildren()) c.QueueFree();
        if (d.Options.Count == 0) d.Option("Goodbye.");
        Button first = null;
        for (int i = 0; i < d.Options.Count; i++)
        {
            var (label, act) = d.Options[i];
            var b = new Button { Text = $"{i + 1}.  {label}", Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(0, 36) };
            b.AddThemeFontSizeOverride("font_size", 18);
            var action = act;
            b.Pressed += () => Pick(action);
            _options.AddChild(b);
            first ??= b;
        }
        first?.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void Pick(Action action)
    {
        if (_armed > 0f) return;
        Visible = false;
        _current = null;
        action?.Invoke();
        if (!Visible) Closed?.Invoke(); // the reply didn't open another page
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        _current = null;
        Closed?.Invoke();
    }

    public override void _Process(double delta)
    {
        if (_armed > 0f) _armed -= (float)delta;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Visible || _current == null) return;
        if (e.IsActionPressed(GameInput.Pause) || e.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            Close();
            return;
        }
        if (e.IsActionPressed(GameInput.Interact) && _text.VisibleRatio < 1f)
        {
            GetViewport().SetInputAsHandled();
            _typing?.Kill();
            _text.VisibleRatio = 1f;
            return;
        }
        if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            int idx = (int)key.PhysicalKeycode - (int)Key.Key1;
            if (idx >= 0 && idx < 9 && idx < _current.Options.Count)
            {
                GetViewport().SetInputAsHandled();
                Pick(_current.Options[idx].Do);
            }
        }
    }
}
