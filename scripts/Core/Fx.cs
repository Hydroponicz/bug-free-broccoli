using Godot;

namespace GravedustGulch;

/// <summary>Tiny procedural effects (explosions, pickup sparkles).</summary>
public static class Fx
{
    /// <summary>Small dust/spark puff where a bullet hits a wall or the ground (no light: cheap).</summary>
    public static void Puff(Node3D parent, Vector3 pos, Color color)
    {
        if (parent == null) return;
        var mat = FxMatPooled(color);
        var mi = new MeshInstance3D
        {
            Mesh = Art.SphereMesh(1f, 8),
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Scale = Vector3.One * 0.08f,
        };
        parent.AddChild(mi);
        mi.GlobalPosition = pos;
        var tw = mi.CreateTween();
        tw.TweenProperty(mi, "scale", Vector3.One * 0.35f, 0.18f).SetEase(Tween.EaseType.Out);
        tw.TweenProperty(mi, "scale", Vector3.Zero, 0.12f);
        tw.TweenCallback(Callable.From(mi.QueueFree));
    }

    /// <summary>Brief flash + light at a gun's muzzle.</summary>
    public static void MuzzleFlash(Node3D parent, Vector3 pos, Color color, float size = 1f)
    {
        if (parent == null) return;
        var mi = new MeshInstance3D
        {
            Mesh = Art.SphereMesh(0.12f * size, 8),
            MaterialOverride = Art.Mat(color, true, 6f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        parent.AddChild(mi);
        mi.GlobalPosition = pos;
        var light = new OmniLight3D { LightColor = color, LightEnergy = 2.5f * size, OmniRange = 3f * size, ShadowEnabled = false };
        mi.AddChild(light);
        var tw = mi.CreateTween();
        tw.TweenProperty(mi, "scale", Vector3.One * 0.2f, 0.07f);
        tw.Parallel().TweenProperty(light, "light_energy", 0f, 0.07f);
        tw.TweenCallback(Callable.From(mi.QueueFree));
    }

    // Puffs shrink rather than fade, so they can share one material per colour.
    private static readonly System.Collections.Generic.Dictionary<Color, StandardMaterial3D> PuffMats = new();
    private static StandardMaterial3D FxMatPooled(Color c)
    {
        if (!PuffMats.TryGetValue(c, out var m)) { m = Art.FxMat(c); PuffMats[c] = m; }
        return m;
    }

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
