using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>A thrown stick of dynamite: arcs to its target, then explodes.</summary>
public partial class DynamiteStick : Node3D
{
    private EnemyManager _enemies;
    private Vector3 _start, _target;
    private float _damage, _radius, _flightTime, _t;
    private bool _started;
    private readonly List<Enemy> _scratch = new();

    public void Setup(EnemyManager enemies, Vector3 target, float damage, float radius, float flightTime)
    {
        _enemies = enemies;
        _target = target;
        _damage = damage;
        _radius = radius;
        _flightTime = flightTime;
        Art.Add(this, Art.CylMesh(0.07f, 0.07f, 0.45f), Art.Mat(new Color(0.8f, 0.15f, 0.1f)), Vector3.Zero, new Vector3(0, 0, 90), null, false);
        Art.Glow(this, 0.06f, new Color(1f, 0.8f, 0.3f), new Vector3(0.25f, 0, 0), 6f);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_started) { _start = GlobalPosition; _started = true; }
        _t += (float)delta / _flightTime;
        float t = Mathf.Min(_t, 1f);
        var p = _start.Lerp(_target, t);
        p.Y = Mathf.Lerp(_start.Y, 0.2f, t) + Mathf.Sin(t * Mathf.Pi) * 3.5f;
        GlobalPosition = p;
        RotateZ((float)delta * 12f);
        if (_t >= 1f) Explode();
    }

    private void Explode()
    {
        _enemies.Query(GlobalPosition, _radius, _scratch);
        foreach (var e in _scratch)
            _enemies.Damage(e, _damage, e.GlobalPosition - GlobalPosition, 9f);
        Fx.Burst(GetParent<Node3D>(), GlobalPosition, _radius, new Color(1f, 0.55f, 0.15f, 0.7f));
        Sfx.At("explosion", GlobalPosition);
        QueueFree();
    }
}
