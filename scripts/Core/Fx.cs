using Godot;

namespace GravedustGulch;

/// <summary>Tiny procedural effects (explosions, pickup sparkles).</summary>
public static class Fx
{
    public static void Burst(Node3D parent, Vector3 pos, float radius, Color color, float duration = 0.35f)
    {
        if (parent == null) return;
        var mat = Art.FxMat(color);
        var mi = new MeshInstance3D
        {
            Mesh = Art.SphereMesh(1f, 16),
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Scale = Vector3.One * radius * 0.3f,
        };
        parent.AddChild(mi);
        mi.GlobalPosition = pos;
        var light = new OmniLight3D { LightColor = new Color(color.R, color.G, color.B), LightEnergy = 4f, OmniRange = radius * 2.5f };
        mi.AddChild(light);

        var tw = mi.CreateTween();
        tw.TweenProperty(mi, "scale", Vector3.One * radius, duration).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
        tw.Parallel().TweenProperty(mat, "albedo_color:a", 0f, duration);
        tw.Parallel().TweenProperty(light, "light_energy", 0f, duration);
        tw.TweenCallback(Callable.From(mi.QueueFree));
    }
}
