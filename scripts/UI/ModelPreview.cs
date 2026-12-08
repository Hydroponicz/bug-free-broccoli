using System;
using Godot;

namespace GravedustGulch;

/// <summary>
/// A small 3D stage in the UI: shows any model on a slowly spinning turntable in its own world
/// (used by the Almanac). Show(build) builds the model, then scales and centres it to fit.
/// </summary>
public partial class ModelPreview : SubViewportContainer
{
    private SubViewport _viewport;
    private Node3D _pivot;
    private Node3D _content;

    public override void _Ready()
    {
        Stretch = true;
        CustomMinimumSize = new Vector2(380, 300);
        _viewport = new SubViewport
        {
            OwnWorld3D = true,
            TransparentBg = true,
            Msaa3D = Viewport.Msaa.Msaa4X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible,
        };
        AddChild(_viewport);

        _viewport.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.ClearColor,
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.75f, 0.65f, 0.55f),
                AmbientLightEnergy = 0.7f,
                TonemapMode = Godot.Environment.ToneMapper.Filmic,
                GlowEnabled = true,
            },
        });
        var sun = new DirectionalLight3D { LightEnergy = 1.4f, LightColor = new Color(1f, 0.9f, 0.75f) };
        _viewport.AddChild(sun);
        sun.RotationDegrees = new Vector3(-40, 35, 0);
        var rim = new DirectionalLight3D { LightEnergy = 0.6f, LightColor = new Color(0.5f, 0.6f, 1f) };
        _viewport.AddChild(rim);
        rim.RotationDegrees = new Vector3(-20, 200, 0);

        var cam = new Camera3D { Fov = 30f, Current = true };
        _viewport.AddChild(cam);
        cam.Position = new Vector3(0, 0.55f, 4.2f);
        cam.LookAt(Vector3.Zero);

        _pivot = new Node3D();
        _viewport.AddChild(_pivot);
    }

    /// <summary>Show a model. build adds meshes under the node it's given (any scale/origin).</summary>
    public void Show(Action<Node3D> build)
    {
        _content?.QueueFree();
        _content = null;
        _pivot.Rotation = new Vector3(0, -0.5f, 0);
        if (build == null) return;

        _content = new Node3D();
        _pivot.AddChild(_content);
        build(_content);

        // Fit: measure all meshes, then scale so the biggest side is ~1.9 m and centre it.
        Aabb box = default;
        bool any = false;
        var inv = _content.GlobalTransform.AffineInverse();
        foreach (var n in _content.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (n is not MeshInstance3D mi || mi.Mesh == null) continue;
            var b = (inv * mi.GlobalTransform) * mi.GetAabb();
            box = any ? box.Merge(b) : b;
            any = true;
        }
        if (!any) return;
        float size = Mathf.Max(box.Size.X, Mathf.Max(box.Size.Y, box.Size.Z));
        float scale = size > 0.001f ? 1.9f / size : 1f;
        _content.Scale = Vector3.One * scale;
        _content.Position = -box.GetCenter() * scale;
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree()) _pivot.RotateY((float)delta * 0.7f);
    }
}
