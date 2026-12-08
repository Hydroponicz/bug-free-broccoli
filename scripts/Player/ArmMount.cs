using Godot;

namespace GravedustGulch;

/// <summary>
/// A shoulder pivot holding an arm and a hand. Weapons attach their model (and a muzzle marker)
/// to Hand. AimAt() swings the arm toward a point in the world; it relaxes back when idle.
/// The arm points along its local -Z axis.
/// </summary>
public partial class ArmMount : Node3D
{
    public Node3D Hand { get; private set; }
    public bool IsAiming => _aimTimer > 0f;
    /// <summary>When true a weapon animates this arm itself (see Revolver) and Tick leaves it alone.</summary>
    public bool Manual;

    private Quaternion _rest;
    private Vector3 _aimDir = Vector3.Forward;
    private float _aimTimer;

    public void Build(Color sleeve, Color skin)
    {
        Art.Box(this, new Vector3(0.16f, 0.16f, 0.55f), sleeve, new Vector3(0, 0, -0.27f));
        Hand = new Node3D { Name = "Hand", Position = new Vector3(0, 0, -0.58f) };
        AddChild(Hand);
        Art.Sphere(Hand, 0.08f, skin, Vector3.Zero);

        // Resting pose: hanging down, slightly forward (the model's front is +Z).
        _rest = new Quaternion(Basis.LookingAt(new Vector3(0, -1f, 0.35f).Normalized(), Vector3.Up));
        Quaternion = _rest;
    }

    /// <summary>Point the arm at a world position and hold it there for a moment.</summary>
    public void AimAt(Vector3 worldTarget, float hold = 0.45f)
    {
        var dir = worldTarget - GlobalPosition;
        if (dir.LengthSquared() < 0.0001f) return;
        _aimDir = dir.Normalized();
        _aimTimer = hold;
        ApplyAim();
    }

    private void ApplyAim()
    {
        // Avoid a degenerate basis when aiming straight up/down.
        if (Mathf.Abs(_aimDir.Dot(Vector3.Up)) > 0.98f) return;
        GlobalBasis = Basis.LookingAt(_aimDir, Vector3.Up);
    }

    /// <summary>The arm's world rotation when pointing along dir. upHint picks the roll and avoids a flip when pointing straight down.</summary>
    public static Quaternion PointingAlong(Vector3 dir, Vector3 upHint)
    {
        dir = dir.Normalized();
        if (Mathf.Abs(dir.Dot(upHint.Normalized())) > 0.98f) upHint = Vector3.Up.Cross(dir).LengthSquared() > 0.01f ? Vector3.Up : Vector3.Forward;
        return new Quaternion(Basis.LookingAt(dir, upHint).Orthonormalized());
    }

    public Quaternion GlobalQuat
    {
        get => new Quaternion(GlobalBasis.Orthonormalized());
        set => GlobalBasis = new Basis(value.Normalized());
    }

    public void Tick(float dt)
    {
        if (Manual) return;
        if (_aimTimer > 0f)
        {
            _aimTimer -= dt;
            ApplyAim(); // keep pointing at the target while the body turns
        }
        else
        {
            Quaternion = Quaternion.Normalized().Slerp(_rest, 1f - Mathf.Exp(-10f * dt));
        }
    }
}
