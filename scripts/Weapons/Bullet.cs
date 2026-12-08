using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>A straight-flying projectile that checks the enemy grid instead of using physics.</summary>
public partial class Bullet : Node3D
{
    private EnemyManager _enemies;
    private Vector3 _velocity;
    private float _damage, _life, _knockback;
    private int _pierce;
    private readonly HashSet<Enemy> _alreadyHit = new();
    private readonly List<Enemy> _scratch = new();
    private const float HitRadius = 0.25f;

    public void Setup(EnemyManager enemies, Vector3 dir, float speed, float damage, float life, int pierce, float knockback, Color color, float size)
    {
        _enemies = enemies;
        dir.Y = 0;
        _velocity = dir.Normalized() * speed;
        _damage = damage;
        _life = life;
        _pierce = pierce;
        _knockback = knockback;

        var mesh = Art.Add(this, Art.BoxMesh(new Vector3(0.09f, 0.09f, 0.5f)), Art.Mat(color, true, 4f), Vector3.Zero, null, Vector3.One * size, false);
        mesh.Rotation = new Vector3(0, Mathf.Atan2(_velocity.X, _velocity.Z), 0);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _life -= dt;
        if (_life <= 0f) { QueueFree(); return; }

        GlobalPosition += _velocity * dt;
        _enemies.Query(GlobalPosition, HitRadius, _scratch);
        foreach (var e in _scratch)
        {
            if (_alreadyHit.Contains(e) || e.IsRising) continue;
            _alreadyHit.Add(e);
            _enemies.Damage(e, _damage, _velocity, _knockback);
            if (_pierce-- <= 0) { QueueFree(); return; }
        }
    }
}
