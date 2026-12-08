using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Peacemaker: the starting six-shooter. It lives in the hip holster. For each volley the
/// gunslinger draws, aims and fires every shot (with recoil), then spins it back into the holster.
/// With 2+ bullets the free left hand fans the hammer. The whole animation speeds up with fire
/// rate (Quick Draw perks, level 4). Turn it off with the debug command "quickdraw off".
/// </summary>
public partial class Revolver : Weapon
{
    /// <summary>Debug toggle: false = old behaviour (gun always in hand, arm snaps to targets).</summary>
    public static bool Animated = true;

    public override string DisplayName => "Peacemaker";
    public override string Description => "Fires at the nearest zombie.";
    // Balance (toned down from 10 + 4/level, pierce 3, 0.75 s): a starter gun should need help from the rest of the kit.
    protected override float BaseCooldown => Level >= 4 ? 0.85f : 1.0f;

    private float Damage => 7f + 2.5f * (Level - 1);
    private int Shots => 1 + (Level >= 2 ? 1 : 0) + (Level >= 5 ? 1 : 0) + Player.Stats.ProjectileBonus;
    private int Pierce => (Level >= 3 ? 1 : 0) + (Level >= 6 ? 1 : 0);
    private const float Range = 20f;
    private const float TimeBetweenShots = 0.09f;

    // Animation timings at the base fire rate; all scale with SpeedScale.
    private const float DrawTime = 0.24f;
    private const float HoldTime = 0.3f;
    private const float HolsterTime = 0.34f;
    private const float GrabAt = 0.4f;     // fraction of the draw when the hand closes on the grip
    private const float DropAt = 0.6f;     // fraction of the holster when the gun goes back in

    private enum Pose { Holstered, Drawing, Drawn, Holstering }

    private readonly HashSet<Enemy> _targeted = new();
    private readonly Queue<Enemy> _pending = new();
    private float _shotTimer;

    private Node3D _gun;
    private Pose _pose = Pose.Holstered;
    private float _poseT;             // 0..1 through Drawing / Holstering
    private float _idle;              // time since the last shot while drawn
    private Quaternion _armFrom;      // right arm rotation when the current move started
    private Vector3 _aimPoint;
    private float _recoil;
    private float _fan;               // left-hand fanning swipe, 1 right after a shot
    private bool _fanning;
    private bool _grabbed;

    public override string NextLevelText() => (Level + 1) switch
    {
        2 => "+1 bullet, +2.5 damage",
        3 => "Bullets pierce 1 zombie, +2.5 damage",
        4 => "Faster fan-the-hammer, +2.5 damage",
        5 => "+1 bullet, +2.5 damage",
        6 => "Bullets pierce 2, +2.5 damage",
        _ => "+2.5 damage",
    };

    /// <summary>The revolver's geometry (also used by the Almanac preview). Barrel points down -Z.</summary>
    public static void BuildGun(Node3D gun)
    {
        var steel = new Color(0.25f, 0.25f, 0.28f);
        Art.Box(gun, new Vector3(0.06f, 0.16f, 0.08f), Art.WoodDark, new Vector3(0, -0.06f, 0.02f), new Vector3(-15, 0, 0)); // grip
        Art.Box(gun, new Vector3(0.08f, 0.09f, 0.13f), steel, new Vector3(0, 0.04f, -0.07f));                               // frame
        Art.Cyl(gun, 0.05f, 0.05f, 0.09f, steel, new Vector3(0, 0.04f, -0.08f), new Vector3(90, 0, 0));                     // cylinder
        Art.Box(gun, new Vector3(0.04f, 0.04f, 0.26f), steel, new Vector3(0, 0.06f, -0.25f));                               // barrel
        Art.Box(gun, new Vector3(0.025f, 0.05f, 0.04f), steel, new Vector3(0, 0.1f, 0.0f), new Vector3(-30, 0, 0));          // hammer
    }

    protected override void BuildModel()
    {
        _gun = new Node3D { Name = "RevolverModel" };
        BuildGun(_gun);
        Muzzle = new Marker3D { Name = "Muzzle", Position = new Vector3(0, 0.06f, -0.39f) };
        _gun.AddChild(Muzzle);
        if (Animated && Player.RightHolster != null)
        {
            Player.RightHolster.AddChild(_gun);
            _pose = Pose.Holstered;
        }
        else
        {
            Player.RightArm.Hand.AddChild(_gun);
            _pose = Pose.Drawn;
            _grabbed = true;
        }
    }

    /// <summary>1 at the base fire rate, faster with fire-rate upgrades (up to 4x).</summary>
    private float SpeedScale => Mathf.Clamp(1.0f / (BaseCooldown * Player.Stats.CooldownMult), 1f, 4f);

    protected override bool Fire()
    {
        _targeted.Clear();
        _pending.Clear();
        var eye = Player.ChestPosition;
        for (int i = 0; i < Shots; i++)
        {
            var target = Enemies.FindNearestVisible(eye, Range, _targeted);
            if (target == null) break;
            _targeted.Add(target);
            _pending.Enqueue(target);
        }
        if (_pending.Count == 0) return false;
        // Extra shots with no new target double up on the closest one
        var first = _pending.Peek();
        while (_pending.Count < Shots) _pending.Enqueue(first);
        _shotTimer = 0f;
        _aimPoint = AimPoint(first);
        if (Animated && _pose is Pose.Holstered or Pose.Holstering) StartDraw();
        return true;
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (_gun == null || !IsInstanceValid(_gun)) return;
        float dt = (float)delta;
        if (Player.IsDead) { ReleaseLeftHand(); return; }

        if (!Animated) EnsureInHand();
        else Animate(dt);

        if (_pending.Count == 0 || (Animated && _pose != Pose.Drawn)) return;
        _shotTimer -= dt;
        if (_shotTimer > 0f) return;
        _shotTimer = TimeBetweenShots / (Animated ? SpeedScale : 1f);

        var target = _pending.Dequeue();
        if (!IsInstanceValid(target) || target.IsDead)
            target = Enemies.FindNearestVisible(Player.ChestPosition, Range);
        if (target != null) Shoot(target);
    }

    private void Shoot(Enemy target)
    {
        var aim = AimPoint(target);
        _aimPoint = aim;
        Player.FaceToward(aim);
        if (Animated)
        {
            // Snap the gun straight and the arm onto the target so the shot leaves the barrel true.
            _gun.Transform = Transform3D.Identity;
            Player.RightArm.GlobalQuat = ArmMount.PointingAlong(aim - Player.RightArm.GlobalPosition, Vector3.Up);
            _idle = 0f;
            _recoil = 1f;
            if (Shots >= 2 && LeftHandFree()) { _fanning = true; _fan = 1f; }
        }
        else
        {
            Player.RightArm.AimAt(aim); // swing the arm first so the muzzle is in the right place
        }
        var from = MuzzlePoint;
        SpawnBullet(from, aim - from, 40f, Dmg(Damage), 0.9f, Pierce, 2.5f, new Color(1f, 0.85f, 0.4f));
        Fx.MuzzleFlash(World, from, new Color(1f, 0.8f, 0.4f));
        Sfx.At("revolver_shot", from);
    }

    // ---------------------------------------------------------------- animation
    private void StartDraw()
    {
        _pose = Pose.Drawing;
        _poseT = 0f;
        _armFrom = Player.RightArm.GlobalQuat;
        Player.RightArm.Manual = true;
    }

    private void Animate(float dt)
    {
        var arm = Player.RightArm;
        float speed = SpeedScale;
        var fwd = Player.ModelForward;
        var toHolster = ArmMount.PointingAlong(Player.RightHolster.GlobalPosition + Vector3.Down * 0.05f - arm.GlobalPosition, fwd);

        switch (_pose)
        {
            case Pose.Holstered:
                return;

            case Pose.Drawing:
            {
                _poseT = Mathf.Min(1f, _poseT + dt * speed / DrawTime);
                Player.FaceToward(_aimPoint);
                if (_poseT < GrabAt)
                {
                    // Hand drops to the grip
                    arm.GlobalQuat = _armFrom.Slerp(toHolster, Ease(_poseT / GrabAt));
                }
                else
                {
                    if (!_grabbed) { MoveGun(arm.Hand, true); Sfx.At("gun_draw", arm.Hand.GlobalPosition); }
                    // Clear leather and come up on target
                    float t = Ease((_poseT - GrabAt) / (1f - GrabAt));
                    var aim = ArmMount.PointingAlong(_aimPoint - arm.GlobalPosition, Vector3.Up);
                    arm.GlobalQuat = toHolster.Slerp(aim, t);
                    _gun.Transform = _gun.Transform.InterpolateWith(Transform3D.Identity, Mathf.Min(1f, t * 1.5f));
                }
                if (_poseT >= 1f) { _pose = Pose.Drawn; _idle = 0f; _shotTimer = 0f; }
                break;
            }

            case Pose.Drawn:
            {
                // Track the current target, kick with recoil, holster after a short pause.
                arm.Manual = true;
                var aim = ArmMount.PointingAlong(_aimPoint - arm.GlobalPosition, Vector3.Up);
                arm.GlobalQuat = arm.GlobalQuat.Slerp(aim, 1f - Mathf.Exp(-25f * dt));
                _recoil = Mathf.Max(0f, _recoil - dt * 9f * speed);
                _gun.Transform = new Transform3D(new Basis(Vector3.Right, _recoil * 0.55f), new Vector3(0, 0, _recoil * 0.05f));
                if (_pending.Count == 0)
                {
                    _idle += dt;
                    if (_idle > HoldTime / speed && _recoil <= 0f)
                    {
                        _pose = Pose.Holstering;
                        _poseT = 0f;
                        Sfx.At("gun_spin_holster", arm.Hand.GlobalPosition);
                        _armFrom = arm.GlobalQuat;
                    }
                }
                break;
            }

            case Pose.Holstering:
            {
                _poseT = Mathf.Min(1f, _poseT + dt * speed / HolsterTime);
                if (_poseT < DropAt)
                {
                    // Lower the arm while the gun twirls round the trigger finger (two spins)
                    float t = _poseT / DropAt;
                    arm.GlobalQuat = _armFrom.Slerp(toHolster, Ease(t));
                    _gun.Transform = new Transform3D(new Basis(Vector3.Right, -t * Mathf.Tau * 2f), new Vector3(0, -0.04f * Mathf.Sin(t * Mathf.Pi), 0));
                }
                else
                {
                    if (_grabbed) MoveGun(Player.RightHolster, false);
                    float t = Ease((_poseT - DropAt) / (1f - DropAt));
                    _gun.Transform = _gun.Transform.InterpolateWith(Transform3D.Identity, Mathf.Min(1f, t * 2f));
                    arm.GlobalQuat = toHolster.Slerp(ArmMount.PointingAlong(arm.GetParentNode3D().GlobalBasis * new Vector3(0, -1f, 0.35f), fwd), t);
                }
                if (_poseT >= 1f)
                {
                    _pose = Pose.Holstered;
                    _gun.Transform = Transform3D.Identity;
                    arm.Manual = false; // ArmMount relaxes the rest of the way
                }
                break;
            }
        }

        AnimateLeftHand(dt, speed);
    }

    /// <summary>Fan the hammer: the free left hand slaps across the hammer after every shot.</summary>
    private void AnimateLeftHand(float dt, float speed)
    {
        var left = Player.LeftArm;
        if (!_fanning) return;
        if (_pose != Pose.Drawn || (_pending.Count == 0 && _fan <= 0f) || !LeftHandFree())
        {
            ReleaseLeftHand();
            return;
        }
        left.Manual = true;
        _fan = Mathf.Max(0f, _fan - dt * 14f * speed);
        var g = _gun.GlobalTransform;
        var hammer = g * new Vector3(0, 0.1f, 0.02f);
        var target = hammer + g.Basis.Y.Normalized() * (0.06f + 0.14f * _fan) + g.Basis.Z.Normalized() * (0.08f - 0.1f * _fan);
        var want = ArmMount.PointingAlong(target - left.GlobalPosition, Vector3.Up);
        left.GlobalQuat = left.GlobalQuat.Slerp(want, 1f - Mathf.Exp(-40f * dt));
    }

    private void ReleaseLeftHand()
    {
        if (!_fanning) return;
        _fanning = false;
        _fan = 0f;
        Player.LeftArm.Manual = false;
    }

    /// <summary>The left hand can fan only if it isn't holding or throwing something else.</summary>
    private bool LeftHandFree()
    {
        var left = Player.LeftArm;
        if (left.IsAiming) return false;
        foreach (var c in left.Hand.GetChildren())
            if (c is Node3D n && n.Name.ToString().EndsWith("Model")) return false;
        return true;
    }

    private void MoveGun(Node3D newParent, bool toHand)
    {
        var keep = _gun.GlobalTransform;
        _gun.GetParent()?.RemoveChild(_gun);
        newParent.AddChild(_gun);
        _gun.GlobalTransform = keep;
        _grabbed = toHand;
    }

    private void EnsureInHand()
    {
        if (!_grabbed) MoveGun(Player.RightArm.Hand, true);
        _gun.Transform = Transform3D.Identity;
        Player.RightArm.Manual = false;
        ReleaseLeftHand();
        _pose = Pose.Drawn;
    }

    private static float Ease(float t) => t * t * (3f - 2f * t);
}
