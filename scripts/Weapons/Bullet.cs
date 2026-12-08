using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// A fast projectile. Each physics step it raycasts against level geometry (so it stops at
/// buildings, rocks, cacti and the ground) and sweeps the enemy grid along its path.
/// </summary>
public partial class Bullet : Node3D
{
    private EnemyManager _enemies;
    private Vector3 _velocity;
    private float _damage, _life, _knockback;
    private int _pierce;
    private Vector3 _safeOrigin;
    private bool _firstStep = true;
    private readonly HashSet<Enemy> _alreadyHit = new();
    private readonly List<Enemy> _scratch = new();
    private const float HitRadius = 0.25f;
    private const float SweepStep = 0.35f;

    /// <param name="safeOrigin">A point inside the shooter (chest). On the first step we check the
    /// line from here to the muzzle, so a gun poking through a wall can't shoot through it.</param>
    public void Setup(EnemyManager enemies, Vector3 dir, float speed, float damage, float life, int pierce,
        float knockback, Color color, float size, Vector3 safeOrigin)
    {
        _enemies = enemies;
        _velocity = dir.Normalized() * speed;
        _damage = damage;
        _life = life;
        _pierce = pierce;
        _knockback = knockback;
        _safeOrigin = safeOrigin;

        var mesh = Art.Add(this, Art.BoxMesh(new Vector3(0.09f, 0.09f, 0.5f)), Art.Mat(color, true, 4f), Vector3.Zero, null, Vector3.One * size, false);
        if (Mathf.Abs(_velocity.Normalized().Dot(Vector3.Up)) < 0.98f)
            mesh.Basis = Basis.LookingAt(_velocity.Normalized(), Vector3.Up) * Basis.FromScale(Vector3.One * size);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _life -= dt;
        if (_life <= 0f) { QueueFree(); return; }

        var from = GlobalPosition;
        if (_firstStep)
        {
            _firstStep = false;
            if (WorldRay.Cast(this, _safeOrigin, from, out var blocked, out var n))
            {
                Impact(blocked, n);
                return;
            }
        }

        var to = from + _velocity * dt;
        bool hitWall = WorldRay.Cast(this, from, to, out var wallPoint, out var wallNormal);
        if (hitWall) to = wallPoint;

        // Sweep along the segment so fast bullets can't skip over a zombie between frames.
        float len = from.DistanceTo(to);
        int steps = Mathf.Max(1, Mathf.CeilToInt(len / SweepStep));
        for (int i = 1; i <= steps; i++)
        {
            var p = from.Lerp(to, i / (float)steps);
            if (CheckEnemies(p)) { QueueFree(); return; }
        }

        GlobalPosition = to;
        if (hitWall) Impact(wallPoint, wallNormal);
    }

    /// <summary>Returns true when the bullet is used up.</summary>
    private bool CheckEnemies(Vector3 p)
    {
        _enemies.Query(p, HitRadius, _scratch);
        foreach (var e in _scratch)
        {
            if (_alreadyHit.Contains(e) || e.IsRising) continue;
            float y = e.GlobalPosition.Y;
            if (p.Y < y - 0.2f || p.Y > y + e.Def.Height + 0.25f) continue; // flew over / under it
            _alreadyHit.Add(e);
            _enemies.Damage(e, _damage, _velocity, _knockback);
            if (_pierce-- <= 0) return true;
        }
        return false;
    }

    private void Impact(Vector3 point, Vector3 normal)
    {
        Fx.Puff(GetParent<Node3D>(), point + normal * 0.05f, new Color(0.85f, 0.72f, 0.5f, 0.8f));
        QueueFree();
    }
}
