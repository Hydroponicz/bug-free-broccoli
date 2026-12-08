using Godot;

namespace GravedustGulch;

/// <summary>Third-person orbit camera: mouse / right stick to look, spring arm avoids walls.</summary>
public partial class CameraRig : Node3D
{
    public Node3D Target;
    public Camera3D Camera { get; private set; }
    public float Yaw { get; private set; }
    public float Pitch { get; private set; } = -0.5f;

    public static float MouseSensitivity = 0.0025f;
    public static float StickSensitivity = 2.5f;
    public static bool InvertY;

    private SpringArm3D _arm;

    public override void _Ready()
    {
        _arm = new SpringArm3D
        {
            SpringLength = 9f,
            CollisionMask = Layers.World, // not Buildings: walls fade instead of yanking the camera in
            Margin = 0.3f,
            Shape = new SphereShape3D { Radius = 0.3f },
        };
        AddChild(_arm);
        Camera = new Camera3D { Fov = 70f, Current = true, Far = 400f };
        _arm.AddChild(Camera);
        if (Target is CollisionObject3D body) _arm.AddExcludedObject(body.GetRid());
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            Rotate(-mm.Relative.X * MouseSensitivity, -mm.Relative.Y * MouseSensitivity * (InvertY ? -1f : 1f));
        }
    }

    private void Rotate(float dYaw, float dPitch)
    {
        Yaw = Mathf.Wrap(Yaw + dYaw, -Mathf.Pi, Mathf.Pi);
        Pitch = Mathf.Clamp(Pitch + dPitch, -1.25f, -0.08f);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var stick = new Vector2(Input.GetJoyAxis(0, JoyAxis.RightX), Input.GetJoyAxis(0, JoyAxis.RightY));
        if (stick.Length() > 0.15f)
            Rotate(-stick.X * StickSensitivity * dt, -stick.Y * StickSensitivity * dt * (InvertY ? -1f : 1f));

        if (Target != null)
        {
            var goal = Target.GlobalPosition + new Vector3(0, 1.6f, 0);
            GlobalPosition = GlobalPosition.Lerp(goal, 1f - Mathf.Exp(-14f * dt));
        }
        Rotation = new Vector3(Pitch, Yaw, 0);
    }

    /// <summary>Flat forward vector (camera look direction projected on the ground).</summary>
    public Vector3 FlatForward => new Vector3(-Mathf.Sin(Yaw), 0, -Mathf.Cos(Yaw));
    public Vector3 FlatRight => new Vector3(Mathf.Cos(Yaw), 0, -Mathf.Sin(Yaw));

    public void SnapToTarget()
    {
        if (Target != null) GlobalPosition = Target.GlobalPosition + new Vector3(0, 1.6f, 0);
    }
}
