using Godot;

namespace GravedustGulch;

/// <summary>Coal and Salvage only drop on train stops (Campaign) and are banked if you survive.</summary>
public enum PickupKind { Nugget, Whiskey, Horseshoe, Dollar, Coal, Salvage }

public partial class Pickup : Node3D
{
    public PickupKind Kind;
    public float Value;
    public bool Magnetized;
    public float Speed;
    private float _spin;

    /// <summary>Build the pickup's look under p (used by PickupManager and the Almanac).</summary>
    public static void BuildModel(Node3D p, PickupKind kind, bool big)
    {
        switch (kind)
        {
            case PickupKind.Nugget:
                Art.Add(p, Art.BoxMesh(Vector3.One * (big ? 0.38f : 0.24f)), Art.Mat(big ? new Color(1f, 0.55f, 0.2f) : Art.Gold, true, 1.2f),
                    Vector3.Zero, new Vector3(35, 0, 35), null, false);
                break;
            case PickupKind.Dollar:
                Art.Add(p, Art.CylMesh(0.2f, 0.2f, 0.05f, 16), Art.Mat(new Color(0.85f, 0.88f, 0.95f), true, 1.4f),
                    Vector3.Zero, new Vector3(90, 0, 0), big ? Vector3.One * 1.35f : null, false);
                break;
            case PickupKind.Whiskey:
                Art.Add(p, Art.CylMesh(0.14f, 0.16f, 0.45f), Art.Mat(new Color(0.55f, 0.3f, 0.1f), true, 0.6f), Vector3.Zero, null, null, false);
                Art.Add(p, Art.CylMesh(0.05f, 0.06f, 0.2f), Art.Mat(new Color(0.55f, 0.3f, 0.1f), true, 0.6f), new Vector3(0, 0.3f, 0), null, null, false);
                Art.Box(p, new Vector3(0.3f, 0.15f, 0.01f), new Color(0.95f, 0.9f, 0.75f), new Vector3(0, 0, 0.15f), null, false);
                break;
            case PickupKind.Coal:
                Art.Add(p, Art.BoxMesh(new Vector3(0.3f, 0.22f, 0.26f)), Art.Mat(new Color(0.08f, 0.08f, 0.09f), true, 0.15f), Vector3.Zero, new Vector3(20, 30, 10), null, false);
                Art.Add(p, Art.BoxMesh(new Vector3(0.18f, 0.16f, 0.2f)), Art.Mat(new Color(0.12f, 0.11f, 0.11f), true, 0.15f), new Vector3(0.12f, 0.08f, 0.05f), new Vector3(-15, 10, 25), null, false);
                break;
            case PickupKind.Salvage:
                Art.Box(p, new Vector3(0.42f, 0.3f, 0.32f), Art.Wood, Vector3.Zero, null, false);
                Art.Add(p, Art.BoxMesh(new Vector3(0.44f, 0.05f, 0.34f)), Art.Mat(new Color(0.55f, 0.55f, 0.6f), true, 0.5f), new Vector3(0, 0.08f, 0), null, null, false);
                Art.Add(p, Art.BoxMesh(new Vector3(0.44f, 0.05f, 0.34f)), Art.Mat(new Color(0.55f, 0.55f, 0.6f), true, 0.5f), new Vector3(0, -0.08f, 0), null, null, false);
                break;
            case PickupKind.Horseshoe:
                var silver = Art.Mat(new Color(0.85f, 0.85f, 0.9f), true, 1.2f);
                Art.Add(p, Art.BoxMesh(new Vector3(0.1f, 0.45f, 0.08f)), silver, new Vector3(-0.2f, 0, 0), null, null, false);
                Art.Add(p, Art.BoxMesh(new Vector3(0.1f, 0.45f, 0.08f)), silver, new Vector3(0.2f, 0, 0), null, null, false);
                Art.Add(p, Art.BoxMesh(new Vector3(0.5f, 0.1f, 0.08f)), silver, new Vector3(0, -0.22f, 0), null, null, false);
                break;
        }
    }

    public override void _Process(double delta)
    {
        _spin += (float)delta;
        RotateY((float)delta * 2.5f);
        var p = Position;
        if (!Magnetized) p.Y = 0.45f + Mathf.Sin(_spin * 3f) * 0.12f;
        Position = p;
    }
}
