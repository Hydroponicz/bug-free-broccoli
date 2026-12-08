using System;
using System.Linq;
using Godot;

namespace GravedustGulch;

/// <summary>
/// The railroad map: tracks drawn as lines, a button per town (so mouse, keyboard and gamepad all work).
/// Gold = cleared, red ring = where the train is, bright tracks = where you can go from here.
/// </summary>
public partial class MapView : Control
{
    public event Action<TownDef> TownSelected;
    public TownDef Selected { get; private set; }

    private readonly System.Collections.Generic.Dictionary<string, Button> _buttons = new();

    public override void _Ready()
    {
        ClipContents = true;
        foreach (var t in TownDef.All)
        {
            var town = t;
            var b = new Button { Text = t.Name, Flat = false, CustomMinimumSize = new Vector2(0, 34) };
            b.AddThemeFontSizeOverride("font_size", 16);
            b.Pressed += () => Select(town);
            b.FocusEntered += () => Select(town);
            AddChild(b);
            _buttons[t.Id] = b;
        }
        Resized += Layout;
        Layout();
        Select(Campaign.Town);
    }

    public void Select(TownDef t)
    {
        Selected = t;
        Refresh();
        TownSelected?.Invoke(t);
    }

    public void Refresh()
    {
        var neighbours = TownDef.Neighbours(Campaign.TownId).Select(n => n.Town?.Id).ToHashSet();
        foreach (var t in TownDef.All)
        {
            var b = _buttons[t.Id];
            bool here = t.Id == Campaign.TownId;
            bool cleared = Campaign.Cleared.ContainsKey(t.Id);
            b.Text = (here ? "» " : "") + t.Name;
            var col = here ? new Color(1f, 0.55f, 0.45f) : cleared ? UiTheme.GoldText : neighbours.Contains(t.Id) ? UiTheme.Parchment : new Color(0.65f, 0.58f, 0.48f);
            b.AddThemeColorOverride("font_color", col);
            b.Modulate = Selected == t ? Colors.White : new Color(1, 1, 1, 0.92f);
        }
        QueueRedraw();
    }

    private Vector2 Pos(TownDef t) => new(t.MapPos.X * Size.X, t.MapPos.Y * Size.Y);

    private void Layout()
    {
        foreach (var t in TownDef.All)
        {
            var b = _buttons[t.Id];
            var size = b.GetCombinedMinimumSize();
            b.Size = size;
            b.Position = Pos(t) + new Vector2(-size.X / 2f, 14f);
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.80f, 0.68f, 0.48f));
        // A few faint "terrain" blotches so it reads as a map
        var rng = new RandomNumberGenerator { Seed = 7 };
        for (int i = 0; i < 26; i++)
            DrawCircle(new Vector2(rng.Randf() * Size.X, rng.Randf() * Size.Y), 20 + rng.Randf() * 60, new Color(0.62f, 0.5f, 0.34f, 0.18f));
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.35f, 0.22f, 0.12f), false, 4f);

        var neighbours = TownDef.Neighbours(Campaign.TownId).Select(n => n.Town?.Id).ToHashSet();
        foreach (var (a, b, coal) in TownDef.Tracks)
        {
            var ta = TownDef.Find(a); var tb = TownDef.Find(b);
            if (ta == null || tb == null) continue;
            bool live = (a == Campaign.TownId && neighbours.Contains(b)) || (b == Campaign.TownId && neighbours.Contains(a));
            var pa = Pos(ta); var pb = Pos(tb);
            DrawLine(pa, pb, live ? new Color(0.2f, 0.1f, 0.05f) : new Color(0.35f, 0.25f, 0.15f, 0.6f), live ? 5f : 3f);
            // Sleepers
            var dir = (pb - pa).Normalized();
            var perp = new Vector2(-dir.Y, dir.X) * 6f;
            float len = pa.DistanceTo(pb);
            for (float d = 18f; d < len - 18f; d += 14f)
            {
                var p = pa + dir * d;
                DrawLine(p - perp, p + perp, new Color(0.3f, 0.2f, 0.1f, live ? 0.9f : 0.4f), 2f);
            }
            if (live)
            {
                var mid = (pa + pb) / 2f;
                DrawString(ThemeDB.FallbackFont, mid + new Vector2(6, -6), $"{Campaign.TravelCost(coal)} coal", HorizontalAlignment.Left, -1, 15, new Color(0.15f, 0.08f, 0.03f));
            }
        }
        foreach (var t in TownDef.All)
        {
            var p = Pos(t);
            bool here = t.Id == Campaign.TownId;
            bool cleared = Campaign.Cleared.ContainsKey(t.Id);
            if (Selected == t) DrawCircle(p, 17f, new Color(1f, 1f, 0.8f, 0.5f));
            DrawCircle(p, 12f, new Color(0.2f, 0.12f, 0.08f));
            DrawCircle(p, 9f, cleared ? UiTheme.GoldText : new Color(0.55f, 0.45f, 0.35f));
            if (here) DrawArc(p, 15f, 0, Mathf.Tau, 24, new Color(0.8f, 0.1f, 0.05f), 4f);
            // Danger pips
            for (int i = 0; i < t.Danger; i++) DrawCircle(p + new Vector2(-12 + i * 6, -18), 2.5f, UiTheme.Blood);
        }
    }

    public void FocusCurrent() => _buttons[Campaign.TownId].CallDeferred(Control.MethodName.GrabFocus);
}
