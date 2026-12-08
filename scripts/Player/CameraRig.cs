using Godot;

namespace GravedustGulch;

/// <summary>
/// The camera on stops. Two styles (Options > Camera):
///   Over the shoulder (default) - third-person-shooter view: close behind the gunslinger, offset to one
///     shoulder, free mouse look up and down. Q / right-stick click swaps shoulders. Walls pull it in.
///   Classic - the old high orbit camera 9 m back.
/// Mouse / right stick to look either way; a spring arm keeps it out of walls.
/// </summary>
public partial class CameraRig : Node3D
{
    public Node3D Target;
    public Camera3D Camera { get; private set; }
    public float Yaw { get; private set; }
    public float Pitch { get; private set; } = -0.22f;

    public static float MouseSensitivity = 0.0025f;
    public static float StickSensitivity = 2.5f;
    public static bool InvertY;

    /// <summary>Over-the-shoulder style (false = classic high orbit).</summary>
    public static bool Shoulder = true;
    /// <summary>Which shoulder: +1 = right, -1 = left.</summary>
    public static float ShoulderSide = 1f;
    /// <summary>How far back the shoulder camera sits (metres).</summary>
    public static float ShoulderDistance = 3.6f;
    public static float ShoulderFov = 72f;

    private const float ClassicDistance = 9f, ClassicFov = 70f, ClassicHeight = 1.6f;
    private const float ShoulderHeight = 1.75f, ShoulderOffset = 0.75f;

    private Node3D _shoulder;
    private SpringArm3D _arm;
    private float _side = 1f; // eased toward ShoulderSide so swapping slides across

    public override void _Ready()
    {
        _shoulder = new Node3D { Name = "Shoulder" };
        AddChild(_shoulder);
        _arm = new SpringArm3D
        {
            SpringLength = Shoulder ? ShoulderDistance : ClassicDistance,
            Margin = 0.25f,
            Shape = new SphereShape3D { Radius = 0.25f },
        };
        _shoulder.AddChild(_arm);
        Camera = new Camera3D { Fov = Shoulder ? ShoulderFov : ClassicFov, Current = true, Far = 400f, Near = 0.08f };
        _arm.AddChild(Camera);
        if (Target is CollisionObject3D body) _arm.AddExcludedObject(body.GetRid());
        _side = ShoulderSide;
        if (!Shoulder) Pitch = -0.5f;
        ApplyStyle(1f);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            Rotate(-mm.Relative.X * MouseSensitivity, -mm.Relative.Y * MouseSensitivity * (InvertY ? -1f : 1f));
        }
        else if (Shoulder && e.IsActionPressed(GameInput.SwapShoulder) && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            ShoulderSide = -ShoulderSide;
            Settings.LeftShoulder = ShoulderSide < 0f; // remembered (Options shows it too)
            Settings.Save();
            GetViewport().SetInputAsHandled();
        }
    }

    private void Rotate(float dYaw, float dPitch)
    {
        Yaw = Mathf.Wrap(Yaw + dYaw, -Mathf.Pi, Mathf.Pi);
        // Over the shoulder you can look up at the sky; the classic camera stays above the ground.
        Pitch = Shoulder ? Mathf.Clamp(Pitch + dPitch, -1.15f, 0.55f) : Mathf.Clamp(Pitch + dPitch, -1.25f, -0.08f);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var stick = new Vector2(Input.GetJoyAxis(0, JoyAxis.RightX), Input.GetJoyAxis(0, JoyAxis.RightY));
        if (stick.Length() > 0.15f)
            Rotate(-stick.X * StickSensitivity * dt, -stick.Y * StickSensitivity * dt * (InvertY ? -1f : 1f));
        if (!Shoulder && Pitch > -0.08f) Pitch = Mathf.MoveToward(Pitch, -0.08f, dt * 2f); // after switching back to classic

        if (Target != null)
        {
            var goal = Target.GlobalPosition + new Vector3(0, Shoulder ? ShoulderHeight : ClassicHeight, 0);
            // Snappier follow over the shoulder: a lagging close camera feels floaty.
            GlobalPosition = GlobalPosition.Lerp(goal, 1f - Mathf.Exp(-(Shoulder ? 22f : 14f) * dt));
        }
        Rotation = new Vector3(Pitch, Yaw, 0);
        ApplyStyle(1f - Mathf.Exp(-8f * dt));
    }

    /// <summary>Ease the arm length, shoulder offset, FOV and what blocks the camera toward the chosen style.</summary>
    private void ApplyStyle(float t)
    {
        _side = Mathf.Lerp(_side, ShoulderSide, t);
        float offset = Shoulder ? ShoulderOffset * _side : 0f;
        _shoulder.Position = _shoulder.Position.Lerp(new Vector3(offset, 0, 0), t);
        _arm.SpringLength = Mathf.Lerp(_arm.SpringLength, Shoulder ? ShoulderDistance : ClassicDistance, t);
        Camera.Fov = Mathf.Lerp(Camera.Fov, Shoulder ? ShoulderFov : ClassicFov, t);
        // Close behind you, walls pull the camera in (like any shooter). From high up, walls fade instead.
        _arm.CollisionMask = Shoulder ? Layers.World | Layers.Buildings : Layers.World;
    }

    /// <summary>Flat forward vector (camera look direction projected on the ground).</summary>
    public Vector3 FlatForward => new Vector3(-Mathf.Sin(Yaw), 0, -Mathf.Cos(Yaw));
    public Vector3 FlatRight => new Vector3(Mathf.Cos(Yaw), 0, -Mathf.Sin(Yaw));

    public void SnapToTarget()
    {
        if (Target != null) GlobalPosition = Target.GlobalPosition + new Vector3(0, Shoulder ? ShoulderHeight : ClassicHeight, 0);
    }
}
