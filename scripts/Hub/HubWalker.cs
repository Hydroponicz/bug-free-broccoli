using Godot;

namespace GravedustGulch;

/// <summary>
/// You, walking around the train between stops: whoever is set to ride out next.
/// WASD / left stick to walk (relative to the fixed cutaway camera). No weapons on board.
/// </summary>
public partial class HubWalker : CharacterBody3D
{
    private const float Gravity = 24f;
    public float Speed = 4.6f;
    /// <summary>True while a dialogue, panel or menu is open (no walking).</summary>
    public bool Locked;
    public CharacterModel Model { get; private set; }
    public CharacterDef Character { get; private set; }

    private float _yaw;

    public override void _Ready()
    {
        CollisionLayer = Layers.Player;
        CollisionMask = Layers.World;
        FloorSnapLength = 0.3f;
        AddChild(new CollisionShape3D
        {
            Shape = new CapsuleShape3D { Radius = 0.38f, Height = 1.8f },
            Position = new Vector3(0, 0.9f, 0),
        });
        if (Model == null) SetCharacter(Campaign.Rider);
    }

    /// <summary>Swap the body to another crew member (e.g. after choosing a new rider).</summary>
    public void SetCharacter(CharacterDef def)
    {
        Character = def;
        Model?.QueueFree();
        Model = CharacterModel.Create(def);
        Model.Rotation = new Vector3(0, _yaw, 0);
        AddChild(Model);
        Speed = def.Girth > 1.3f ? 3.9f : 4.6f;
    }

    /// <summary>Turn to face a point (when talking to someone).</summary>
    public void FaceToward(Vector3 worldPoint)
    {
        var d = worldPoint - GlobalPosition;
        if (new Vector2(d.X, d.Z).LengthSquared() < 0.0001f) return;
        _yaw = Mathf.Atan2(d.X, d.Z);
        if (Model != null) Model.Rotation = new Vector3(0, _yaw, 0);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        var input = Locked ? Vector2.Zero : Input.GetVector(GameInput.MoveLeft, GameInput.MoveRight, GameInput.MoveForward, GameInput.MoveBack);
        // The camera looks along -Z from the +Z side: screen right = +X, screen up = -Z.
        var dir = new Vector3(input.X, 0, input.Y);
        if (dir.LengthSquared() > 1f) dir = dir.Normalized();

        var v = Velocity;
        var h = new Vector3(v.X, 0, v.Z).Lerp(dir * Speed, 1f - Mathf.Exp(-14f * dt));
        v.X = h.X; v.Z = h.Z;
        v.Y = IsOnFloor() ? -0.5f : v.Y - Gravity * dt;
        Velocity = v;
        MoveAndSlide();

        if (dir.LengthSquared() > 0.01f)
        {
            float target = Mathf.Atan2(dir.X, dir.Z);
            _yaw = Mathf.LerpAngle(_yaw, target, 1f - Mathf.Exp(-14f * dt));
        }
        if (Model != null)
        {
            Model.Rotation = new Vector3(0, _yaw, 0);
            Model.Animate(dt, new Vector2(Velocity.X, Velocity.Z).Length());
        }
    }
}
