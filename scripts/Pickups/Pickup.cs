using Godot;

namespace GravedustGulch;

public enum PickupKind { Nugget, Whiskey, Horseshoe, Dollar }

public partial class Pickup : Node3D
{
    public PickupKind Kind;
    public float Value;
    public bool Magnetized;
    public float Speed;
    private float _spin;

    public override void _Process(double delta)
    {
        _spin += (float)delta;
        RotateY((float)delta * 2.5f);
        var p = Position;
        if (!Magnetized) p.Y = 0.45f + Mathf.Sin(_spin * 3f) * 0.12f;
        Position = p;
    }
}
