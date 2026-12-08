using Godot;

namespace GravedustGulch;

/// <summary>
/// A dead zombie as a tumbling rigid body. Takes over the zombie's model when it dies, gets flung
/// away from the killing blow (hat flies off), settles, then lingers until its lifetime runs out
/// or the corpse cap is reached, and finally sinks back into the dirt.
/// Configured in Options (Settings.Ragdolls / CorpseLifetime / MaxCorpses).
/// </summary>
public partial class Corpse : RigidBody3D
{
    public float Age { get; private set; }
    public bool Sinking { get; private set; }

    private float _height;
    private float _settleTimer;

    /// <summary>Build a corpse at the zombie's transform and hand the model over to it.</summary>
    public static Corpse FromEnemy(Node3D parent, Node3D model, Transform3D xform, EnemyDef def, Vector3 hitDir, float force)
    {
        float h = def.Height;
        float w = Mathf.Max(def.Radius * 1.3f, 0.35f);
        var c = new Corpse
        {
            _height = h,
            CollisionLayer = Layers.Corpses,
            CollisionMask = Layers.Solid | Layers.Corpses,
            Mass = def.IsBoss ? 12f : 3f,
            AngularDamp = 1.5f,
            LinearDamp = 0.2f,
            ContinuousCd = true,
            PhysicsMaterialOverride = new PhysicsMaterial { Friction = 0.9f, Bounce = 0.15f },
        };
        parent.AddChild(c);
        // Body origin sits at the zombie's middle; the model is shifted down by half its height.
        c.GlobalTransform = new Transform3D(xform.Basis, xform.Origin + new Vector3(0, h * 0.5f + 0.02f, 0));
        c.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(w, h, w * 0.8f) } });

        var keep = model.GlobalTransform;
        model.GetParent()?.RemoveChild(model);
        c.AddChild(model);
        model.GlobalTransform = keep;

        // Fling: away from the hit, a little up, with a spin that tips it over backwards.
        hitDir.Y = 0;
        if (hitDir.LengthSquared() < 0.0001f) hitDir = new Vector3(GD.Randf() - 0.5f, 0, GD.Randf() - 0.5f);
        hitDir = hitDir.Normalized();
        float f = Mathf.Clamp(force, 2f, 14f) * (def.IsBoss ? 0.5f : 1f);
        c.ApplyCentralImpulse(c.Mass * (hitDir * f * 0.6f + Vector3.Up * (2.2f + GD.Randf() * 1.5f)));
        var tipAxis = Vector3.Up.Cross(hitDir);
        c.ApplyTorqueImpulse(c.Mass * (tipAxis * (2.5f + GD.Randf() * 2f) + Vector3.Up * (GD.Randf() - 0.5f) * 3f));

        c.LaunchHats(model, hitDir);
        return c;
    }

    /// <summary>Hats (Art.Hat nodes) pop off and become their own little tumbling bodies.</summary>
    private void LaunchHats(Node3D model, Vector3 hitDir)
    {
        foreach (var n in model.FindChildren("Hat*", "Node3D", true, false))
        {
            if (n is not Node3D hat) continue;
            var keep = hat.GlobalTransform;
            var body = new RigidBody3D
            {
                CollisionLayer = Layers.Corpses,
                CollisionMask = Layers.Solid,
                Mass = 0.3f,
                AngularDamp = 2f,
            };
            AddSibling(body);
            body.GlobalTransform = new Transform3D(Basis.Identity, keep.Origin);
            body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.35f * keep.Basis.Scale.X, Height = 0.25f * keep.Basis.Scale.X } });
            hat.GetParent().RemoveChild(hat);
            body.AddChild(hat);
            hat.GlobalTransform = keep;
            body.ApplyCentralImpulse(body.Mass * (hitDir * 3f + Vector3.Up * (5f + GD.Randf() * 2f)));
            body.ApplyTorqueImpulse(body.Mass * new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.5f, GD.Randf() - 0.5f) * 2f);
            // The hat belongs to this corpse: it goes when the corpse goes.
            TreeExiting += () => { if (IsInstanceValid(body)) body.QueueFree(); };
            _hats.Add(body);
        }
    }

    private readonly System.Collections.Generic.List<RigidBody3D> _hats = new();

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        Age += dt;
        if (Sinking) return;

        // Once it has come to rest, freeze it so a field of corpses costs no physics time.
        if (!Freeze && Age > 0.5f)
        {
            _settleTimer = LinearVelocity.LengthSquared() < 0.05f && AngularVelocity.LengthSquared() < 0.1f ? _settleTimer + dt : 0f;
            if (_settleTimer > 0.6f || Age > 8f)
            {
                FreezeMode = FreezeModeEnum.Static;
                Freeze = true;
            }
        }
        // Fell out of the world somehow
        if (GlobalPosition.Y < -20f) QueueFree();
    }

    /// <summary>Sink into the ground and free (lifetime over, cap reached, or "corpses clear").</summary>
    public void Sink()
    {
        if (Sinking) return;
        Sinking = true;
        FreezeMode = FreezeModeEnum.Kinematic;
        Freeze = true;
        CollisionLayer = 0;
        foreach (var h in _hats) if (IsInstanceValid(h)) { h.FreezeMode = FreezeModeEnum.Kinematic; h.Freeze = true; h.CollisionLayer = 0; }
        var tw = CreateTween().SetParallel();
        tw.TweenProperty(this, "global_position:y", GlobalPosition.Y - _height - 0.5f, 1.6f).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
        foreach (var h in _hats) if (IsInstanceValid(h)) tw.TweenProperty(h, "global_position:y", h.GlobalPosition.Y - 0.8f, 1.6f);
        tw.Chain().TweenCallback(Callable.From(QueueFree));
    }
}
