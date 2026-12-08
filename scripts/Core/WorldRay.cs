using Godot;

namespace GravedustGulch;

/// <summary>Raycasts against level geometry (physics layer 1: ground, buildings, props, walls).</summary>
public static class WorldRay
{
    public const uint WorldMask = Layers.Solid;

    public static bool Cast(Node3D context, Vector3 from, Vector3 to, out Vector3 hitPoint, out Vector3 hitNormal)
    {
        hitPoint = to;
        hitNormal = Vector3.Up;
        if (from.IsEqualApprox(to)) return false;
        var query = PhysicsRayQueryParameters3D.Create(from, to, WorldMask);
        var result = context.GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (result.Count == 0) return false;
        hitPoint = result["position"].AsVector3();
        hitNormal = result["normal"].AsVector3();
        return true;
    }

    public static bool IsClear(Node3D context, Vector3 from, Vector3 to) => !Cast(context, from, to, out _, out _);
}
