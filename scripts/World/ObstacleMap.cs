using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// 2D (XZ) footprint of everything zombies must walk around: circles for props, rotated boxes for
/// building walls and furniture. Bucketed in a coarse grid so per-zombie queries stay cheap.
/// Used for zombie collision, the pathfinding flow field, and "is this spot clear?" checks.
/// </summary>
public class ObstacleMap
{
    public class Obstacle
    {
        public bool IsBox;
        public Vector2 Center;
        public float Radius;      // circles
        public Vector2 Half;      // boxes: half extents in the box's local x/z
        public float Cos = 1f, Sin;  // boxes: rotation (yaw)
        public float BoundRadius => IsBox ? Half.Length() : Radius;
    }

    private const float BucketSize = 8f;
    private readonly List<Obstacle> _all = new();
    private readonly Dictionary<long, List<Obstacle>> _buckets = new();
    private bool _dirty = true;

    public IReadOnlyList<Obstacle> All => _all;
    /// <summary>Changes whenever obstacles are added/removed (lets the flow field know).</summary>
    public int Version { get; private set; }

    public Obstacle AddCircle(Vector2 center, float radius)
    {
        var o = new Obstacle { Center = center, Radius = radius };
        _all.Add(o);
        MarkDirty();
        return o;
    }

    /// <summary>Box footprint from a node's global transform (uses its yaw only) and size.</summary>
    public Obstacle AddBox(Transform3D global, Vector3 size)
    {
        float yaw = Mathf.Atan2(global.Basis.Z.X, global.Basis.Z.Z);
        var o = new Obstacle
        {
            IsBox = true,
            Center = new Vector2(global.Origin.X, global.Origin.Z),
            Half = new Vector2(size.X * 0.5f, size.Z * 0.5f),
            Cos = Mathf.Cos(yaw),
            Sin = Mathf.Sin(yaw),
        };
        _all.Add(o);
        MarkDirty();
        return o;
    }

    public void Remove(Obstacle o)
    {
        if (_all.Remove(o)) MarkDirty();
    }

    private void MarkDirty() { _dirty = true; Version++; }

    private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

    private void Rebuild()
    {
        _buckets.Clear();
        foreach (var o in _all)
        {
            float r = o.BoundRadius + 1.5f; // margin for zombie radius
            int x0 = Mathf.FloorToInt((o.Center.X - r) / BucketSize), x1 = Mathf.FloorToInt((o.Center.X + r) / BucketSize);
            int z0 = Mathf.FloorToInt((o.Center.Y - r) / BucketSize), z1 = Mathf.FloorToInt((o.Center.Y + r) / BucketSize);
            for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
            {
                long k = Key(x, z);
                if (!_buckets.TryGetValue(k, out var list)) _buckets[k] = list = new List<Obstacle>();
                list.Add(o);
            }
        }
        _dirty = false;
    }

    private List<Obstacle> BucketAt(Vector2 p)
    {
        if (_dirty) Rebuild();
        return _buckets.TryGetValue(Key(Mathf.FloorToInt(p.X / BucketSize), Mathf.FloorToInt(p.Y / BucketSize)), out var l) ? l : null;
    }

    // Box local space: lx = dx*cos - dz*sin, lz = dx*sin + dz*cos  (inverse of Godot's yaw rotation)
    private static Vector2 ToLocal(Obstacle o, Vector2 p)
    {
        var d = p - o.Center;
        return new Vector2(d.X * o.Cos - d.Y * o.Sin, d.X * o.Sin + d.Y * o.Cos);
    }

    private static Vector2 ToWorld(Obstacle o, Vector2 l) =>
        o.Center + new Vector2(l.X * o.Cos + l.Y * o.Sin, -l.X * o.Sin + l.Y * o.Cos);

    /// <summary>True if a circle at p with radius r overlaps obstacle o.</summary>
    public static bool Overlaps(Obstacle o, Vector2 p, float r)
    {
        if (!o.IsBox) return p.DistanceSquaredTo(o.Center) < (o.Radius + r) * (o.Radius + r);
        var l = ToLocal(o, p);
        var closest = new Vector2(Mathf.Clamp(l.X, -o.Half.X, o.Half.X), Mathf.Clamp(l.Y, -o.Half.Y, o.Half.Y));
        return l.DistanceSquaredTo(closest) < r * r;
    }

    /// <summary>Is a circle at p (radius r) free of every obstacle?</summary>
    public bool IsClear(Vector2 p, float r)
    {
        if (r <= 1.5f)
        {
            var bucket = BucketAt(p);
            if (bucket == null) return true;
            foreach (var o in bucket) if (Overlaps(o, p, r)) return false;
            return true;
        }
        foreach (var o in _all) if (Overlaps(o, p, r)) return false;
        return true;
    }

    /// <summary>Push a circle (zombie) out of any obstacle it overlaps.</summary>
    public Vector2 Resolve(Vector2 p, float r)
    {
        var bucket = BucketAt(p);
        if (bucket == null) return p;
        foreach (var o in bucket)
        {
            if (!o.IsBox)
            {
                var d = p - o.Center;
                float min = o.Radius + r;
                float lenSq = d.LengthSquared();
                if (lenSq < min * min && lenSq > 0.000001f) p = o.Center + d / Mathf.Sqrt(lenSq) * min;
                continue;
            }
            var l = ToLocal(o, p);
            var closest = new Vector2(Mathf.Clamp(l.X, -o.Half.X, o.Half.X), Mathf.Clamp(l.Y, -o.Half.Y, o.Half.Y));
            var diff = l - closest;
            float dsq = diff.LengthSquared();
            if (dsq >= r * r) continue;
            if (dsq > 0.000001f)
            {
                l = closest + diff / Mathf.Sqrt(dsq) * r;
            }
            else
            {
                // Centre is inside the box: leave through the nearest face.
                float px = o.Half.X - Mathf.Abs(l.X), pz = o.Half.Y - Mathf.Abs(l.Y);
                if (px < pz) l.X = Mathf.Sign(l.X == 0 ? 1 : l.X) * (o.Half.X + r);
                else l.Y = Mathf.Sign(l.Y == 0 ? 1 : l.Y) * (o.Half.Y + r);
            }
            p = ToWorld(o, l);
        }
        return p;
    }
}
