using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>Peacemaker: held in the right hand; fans shots at the nearest visible zombies.</summary>
public partial class Revolver : Weapon
{
    public override string DisplayName => "Peacemaker";
    public override string Description => "Fires at the nearest zombie.";
    protected override float BaseCooldown => Level >= 4 ? 0.75f : 0.95f;

    private float Damage => 10f + 4f * (Level - 1);
    private int Shots => 1 + (Level >= 2 ? 1 : 0) + (Level >= 5 ? 1 : 0) + Player.Stats.ProjectileBonus;
    private int Pierce => (Level >= 3 ? 1 : 0) + (Level >= 6 ? 2 : 0);
    private const float Range = 24f;
    private const float TimeBetweenShots = 0.09f;

    private readonly HashSet<Enemy> _targeted = new();
    private readonly Queue<Enemy> _pending = new();
    private float _shotTimer;

    public override string NextLevelText() => (Level + 1) switch
    {
        2 => "+1 bullet, +4 damage",
        3 => "Bullets pierce 1 zombie, +4 damage",
        4 => "Faster fan-the-hammer, +4 damage",
        5 => "+1 bullet, +4 damage",
        6 => "Bullets pierce 3, +4 damage",
        _ => "+4 damage",
    };

    protected override void BuildModel()
    {
        var hand = Player.RightArm.Hand;
        var gun = new Node3D { Name = "RevolverModel" };
        hand.AddChild(gun);
        var steel = new Color(0.25f, 0.25f, 0.28f);
        Art.Box(gun, new Vector3(0.06f, 0.16f, 0.08f), Art.WoodDark, new Vector3(0, -0.06f, 0.02f), new Vector3(-15, 0, 0)); // grip
        Art.Box(gun, new Vector3(0.08f, 0.09f, 0.13f), steel, new Vector3(0, 0.04f, -0.07f));                               // frame
        Art.Cyl(gun, 0.05f, 0.05f, 0.09f, steel, new Vector3(0, 0.04f, -0.08f), new Vector3(90, 0, 0));                     // cylinder
        Art.Box(gun, new Vector3(0.04f, 0.04f, 0.26f), steel, new Vector3(0, 0.06f, -0.25f));                               // barrel
        Muzzle = new Marker3D { Name = "Muzzle", Position = new Vector3(0, 0.06f, -0.39f) };
        gun.AddChild(Muzzle);
    }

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
        return true;
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (_pending.Count == 0 || Player.IsDead) return;
        _shotTimer -= (float)delta;
        if (_shotTimer > 0f) return;
        _shotTimer = TimeBetweenShots;

        var target = _pending.Dequeue();
        if (!IsInstanceValid(target) || target.IsDead)
            target = Enemies.FindNearestVisible(Player.ChestPosition, Range);
        if (target != null) Shoot(target);
    }

    private void Shoot(Enemy target)
    {
        var aim = AimPoint(target);
        Player.FaceToward(aim);
        Player.RightArm.AimAt(aim);           // swing the arm first so the muzzle is in the right place
        var from = MuzzlePoint;
        SpawnBullet(from, aim - from, 40f, Dmg(Damage), 0.9f, Pierce, 2.5f, new Color(1f, 0.85f, 0.4f));
        Fx.MuzzleFlash(World, from, new Color(1f, 0.8f, 0.4f));
    }
}
