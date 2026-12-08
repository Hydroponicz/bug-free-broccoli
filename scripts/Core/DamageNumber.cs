using Godot;

namespace GravedustGulch;

/// <summary>Floating damage text.</summary>
public static class DamageNumber
{
    public static bool Enabled = true;
    private static int _activeCount;
    private const int MaxActive = 80;

    public static void Spawn(Node3D parent, Vector3 pos, float amount, bool big = false)
    {
        if (!Enabled || _activeCount >= MaxActive || parent == null) return;
        _activeCount++;
        var label = new Label3D
        {
            Text = Mathf.RoundToInt(amount).ToString(),
            FontSize = big ? 64 : 44,
            OutlineSize = 10,
            Modulate = big ? new Color(1f, 0.4f, 0.3f) : new Color(1f, 0.95f, 0.7f),
            OutlineModulate = new Color(0, 0, 0),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            PixelSize = 0.006f,
        };
        parent.AddChild(label);
        label.GlobalPosition = pos + new Vector3(GD.Randf() - 0.5f, 0, GD.Randf() - 0.5f) * 0.6f;
        var tw = label.CreateTween();
        tw.TweenProperty(label, "global_position", label.GlobalPosition + new Vector3(0, 1.2f, 0), 0.6f)
          .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tw.Parallel().TweenProperty(label, "modulate:a", 0f, 0.6f).SetDelay(0.2f);
        tw.TweenCallback(Callable.From(() => { _activeCount--; label.QueueFree(); }));
    }

    public static void Reset() => _activeCount = 0;
}
