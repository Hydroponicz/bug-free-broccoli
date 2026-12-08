using Godot;

namespace GravedustGulch;

/// <summary>
/// A dead zombie as a tumbling rigid body. Takes over the zombie's model when it dies, gets flung
/// away from the killing blow (hat flies off), settles, then lingers until its lifetime runs out
/// or the corpse cap is reached, and finally sinks back into the dirt.
///
/// A corpse is only frozen once it is lying down on the ground, so the dead never stay standing or
/// hang in the air: one that comes to rest upright gets nudged over, and if that doesn't work it is
/// laid flat on the ground. Corpses don't collide with each other (no propped-up stacks), and their
/// glowing eyes go out so the dead are easy to tell from the living.
/// Configured in Options (Settings.Ragdolls / CorpseLifetime / MaxCorpses).
/// </summary>
public partial class Corpse : RigidBody3D
{
    public float Age { get; private set; }
    public bool Sinking { get; private set; }

    /// <summary>How many corpses had to be laid down by hand this session (debug "corpses info").</summary>
    public static int ForcedLayDowns { get; private set; }

    private const float GiveUpAfter = 3.5f; // seconds: then it's laid down, however it landed
    private float _height;
    private float _settleTimer;
    private Vector3 _size;       // collision box size (local)
    private bool _tall;          // a standing body (zombie) rather than a long, low one (coyote)
    private Vector3 _fallDir;    // flat direction it was knocked
    private int _nudges;
    private bool _layingDown;

    /// <summary>
    /// Build a corpse at the zombie's transform and hand the model over to it. The collision box is
    /// fitted to the model, so tall zombies topple and long ones (coyotes) flop onto their side.
    /// The motion is a gentle shove and a slow tip, not a spin: it should slump, not fly.
    /// </summary>
    public static Corpse FromEnemy(Node3D parent, Node3D model, Transform3D xform, EnemyDef def, Vector3 hitDir, float force)
    {
        // Measure the model (minus hats, which fly off separately) in the zombie's own space.
        var box = MeasureModel(model, xform);
        var size = new Vector3(Mathf.Max(box.Size.X, 0.2f), Mathf.Max(box.Size.Y, 0.2f), Mathf.Max(box.Size.Z, 0.2f)) * 0.9f;
        var flatXform = new Transform3D(new Basis(Vector3.Up, xform.Basis.GetEuler().Y), xform.Origin);

        var c = new Corpse
        {
            _height = size.Y,
            _size = size,
            _tall = size.Y > Mathf.Max(size.X, size.Z) * 1.2f,
            CollisionLayer = Layers.Corpses,
            CollisionMask = Layers.Solid, // not other corpses: a body propped on a body hangs in the air once that one sinks
            Mass = def.IsBoss ? 40f : 6f + size.X * size.Y * size.Z * 20f,
            AngularDamp = 3.5f,
            LinearDamp = 1.2f,
            CanSleep = true,
            PhysicsMaterialOverride = new PhysicsMaterial { Friction = 1f, Bounce = 0f, Rough = true },
        };
        parent.AddChild(c);
        c.GlobalTransform = new Transform3D(flatXform.Basis, flatXform * box.GetCenter() + new Vector3(0, 0.03f, 0));
        c.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });

        var keep = model.GlobalTransform;
        model.GetParent()?.RemoveChild(model);
        c.AddChild(model);
        model.GlobalTransform = keep;

        hitDir.Y = 0;
        if (hitDir.LengthSquared() < 0.0001f) hitDir = new Vector3(GD.Randf() - 0.5f, 0, GD.Randf() - 0.5f);
        hitDir = hitDir.Normalized();
        c._fallDir = hitDir;
        DimEyes(model);

        // Shove: a short stagger away from the hit, barely off the ground.
        float push = Mathf.Clamp(force, 2f, 10f) * (def.IsBoss ? 0.12f : 0.3f);
        c.LinearVelocity = hitDir * push + Vector3.Up * (def.IsBoss ? 0.3f : 0.8f + GD.Randf() * 0.6f);

        // Tip: tall bodies fall backwards away from the hit; long, low bodies roll onto a side.
        var basis = c.GlobalBasis;
        Vector3 axis;
        if (size.Z > size.Y * 1.2f)
            axis = basis.Z.Normalized() * (GD.Randf() < 0.5f ? -1f : 1f);
        else
            axis = Vector3.Up.Cross(hitDir).Normalized();
        float tipRate = (def.IsBoss ? 1.2f : 2.2f) + GD.Randf() * 1.2f; // rad/s: a fall, not a spin
        c.AngularVelocity = axis * tipRate + Vector3.Up * (GD.Randf() - 0.5f) * 0.8f;

        c.LaunchHats(model, hitDir);
        return c;
    }

    /// <summary>Glowing eyes (and any other emissive bits) go dark: the dead look dead.</summary>
    private static void DimEyes(Node3D model)
    {
        foreach (var n in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (n is not MeshInstance3D mi) continue;
            if (mi.MaterialOverride is StandardMaterial3D { EmissionEnabled: true } || mi.GetActiveMaterial(0) is StandardMaterial3D { EmissionEnabled: true })
                mi.MaterialOverride = Art.Mat(new Color(0.12f, 0.1f, 0.09f));
        }
    }

    private static Aabb MeasureModel(Node3D model, Transform3D zombieXform)
    {
        var inv = new Transform3D(new Basis(Vector3.Up, zombieXform.Basis.GetEuler().Y), zombieXform.Origin).AffineInverse();
        Aabb box = default;
        bool any = false;
        foreach (var n in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (n is not MeshInstance3D mi || mi.Mesh == null || IsUnderHat(mi, model)) continue;
            var b = (inv * mi.GlobalTransform) * mi.GetAabb();
            box = any ? box.Merge(b) : b;
            any = true;
        }
        return any ? box : new Aabb(new Vector3(-0.3f, 0, -0.3f), new Vector3(0.6f, 1.8f, 0.6f));
    }

    private static bool IsUnderHat(Node n, Node stop)
    {
        for (var p = n.GetParent(); p != null && p != stop; p = p.GetParent())
            if (p.Name.ToString().StartsWith("Hat")) return true;
        return false;
    }

    public override void _IntegrateForces(PhysicsDirectBodyState3D state)
    {
        // Never let a corpse turn into a pinwheel, whatever hits it.
        var w = state.AngularVelocity;
        if (w.LengthSquared() > 36f) state.AngularVelocity = w.Normalized() * 6f;
        var v = state.LinearVelocity;
        var flat = new Vector3(v.X, 0, v.Z);
        if (flat.LengthSquared() > 25f) state.LinearVelocity = flat.Normalized() * 5f + new Vector3(0, v.Y, 0);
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
            body.LinearVelocity = hitDir * 1.8f + Vector3.Up * (3f + GD.Randf() * 1.2f);
            body.AngularVelocity = new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.5f, GD.Randf() - 0.5f) * 6f;
            body.AngularDamp = 3f;
            // The hat belongs to this corpse: it goes when the corpse goes.
            TreeExiting += () => { if (IsInstanceValid(body)) body.QueueFree(); };
            _hats.Add(body);
        }
    }

    private readonly System.Collections.Generic.List<RigidBody3D> _hats = new();

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        float before = Age;
        Age += dt;
        if (Sinking) return;
        if (before < 0.35f && Age >= 0.35f) Sfx.At("body_fall", GlobalPosition);

        // Fell out of the world somehow
        if (GlobalPosition.Y < -20f) { QueueFree(); return; }
        if (Freeze || _layingDown || Age < 0.5f) return;

        // Once it has come to rest lying on the ground, freeze it so a field of corpses costs no physics time.
        bool still = LinearVelocity.LengthSquared() < 0.05f && AngularVelocity.LengthSquared() < 0.1f;
        _settleTimer = still ? _settleTimer + dt : 0f;
        if (_settleTimer < 0.4f && Age < GiveUpAfter) return;

        bool grounded = GroundGap(out _) < 0.25f;
        if (grounded && IsLying)
        {
            FreezeMode = FreezeModeEnum.Static;
            Freeze = true;
        }
        else if (Age < GiveUpAfter && grounded && _nudges < 2)
        {
            // Came to rest standing up (leaning on a wall, landed on its feet): give it a push over.
            _nudges++;
            _settleTimer = 0f;
            var lean = TallAxis;
            lean.Y = 0;
            var dir = lean.LengthSquared() > 0.01f ? lean.Normalized() : _fallDir;
            ApplyCentralImpulse(dir * Mass * 1.2f);
            AngularVelocity = Vector3.Up.Cross(dir).Normalized() * 3f;
        }
        else if (Age >= GiveUpAfter || _nudges >= 2 || !grounded)
        {
            if (!grounded && Age < GiveUpAfter) return; // still falling or sliding: wait
            LayDown();
        }
    }

    /// <summary>The body's head-to-toe axis (world space).</summary>
    private Vector3 TallAxis => (_tall ? GlobalBasis.Y : GlobalBasis.Z).Normalized();

    /// <summary>Lying down: a standing body tipped well over; a long, low body isn't stood on its nose or tail.</summary>
    private bool IsLying => Mathf.Abs(TallAxis.Dot(Vector3.Up)) < 0.55f;

    /// <summary>Half the box's height as it's turned now.</summary>
    private float HalfExtentY()
    {
        var b = GlobalBasis.Orthonormalized();
        return (Mathf.Abs(b.X.Y) * _size.X + Mathf.Abs(b.Y.Y) * _size.Y + Mathf.Abs(b.Z.Y) * _size.Z) / 2f;
    }

    /// <summary>Gap between the bottom of the box and the ground below it (large if there's nothing below).</summary>
    private float GroundGap(out float groundY)
    {
        var from = GlobalPosition + Vector3.Up * 0.5f;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(new PhysicsRayQueryParameters3D
        {
            From = from,
            To = from + Vector3.Down * 30f,
            CollisionMask = Layers.Solid,
            Exclude = new Godot.Collections.Array<Rid> { GetRid() },
        });
        groundY = hit.Count > 0 ? ((Vector3)hit["position"]).Y : 0f;
        return GlobalPosition.Y - HalfExtentY() - groundY;
    }

    /// <summary>Ease the body flat onto the ground (on its back, or a coyote on its side), then freeze.</summary>
    public void LayDown()
    {
        if (_layingDown || Sinking) return;
        _layingDown = true;
        ForcedLayDowns++;
        GroundGap(out float groundY);

        var lean = TallAxis;
        lean.Y = 0;
        lean = lean.LengthSquared() > 0.01f ? lean.Normalized() : _fallDir;
        Basis target;
        float half;
        if (_tall)
        {
            // Head toward where it was leaning, face up.
            var y = lean;
            var z = Vector3.Up;
            target = new Basis(y.Cross(z), y, z);
            half = _size.Z / 2f;
        }
        else
        {
            // On its side, keeping the way it was pointing.
            var z = lean;
            var y = Vector3.Up.Cross(z).Normalized();
            target = new Basis(y.Cross(z), y, z);
            half = _size.X / 2f;
        }
        var pos = new Vector3(GlobalPosition.X, groundY + half + 0.02f, GlobalPosition.Z);

        FreezeMode = FreezeModeEnum.Kinematic;
        Freeze = true;
        var from = GlobalTransform;
        var to = new Transform3D(target, pos);
        var tw = CreateTween();
        tw.TweenMethod(Callable.From<float>(t => { if (!Sinking) GlobalTransform = from.InterpolateWith(to, t); }), 0f, 1f, 0.35f)
          .SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
        tw.TweenCallback(Callable.From(() =>
        {
            if (Sinking) return;
            FreezeMode = FreezeModeEnum.Static;
            Freeze = true;
            Sfx.At("body_fall", GlobalPosition, -4f);
        }));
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
