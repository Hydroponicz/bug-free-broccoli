using Godot;

namespace GravedustGulch;

/// <summary>
/// Tiny Tubbs's hand-cranked Gatling gun, hugged at the belly. It has to spin up: the first shots
/// are slow, then it hoses lead at the nearest zombie in front of you; it spins down when there's nothing to shoot.
/// Signature weapon: it never shows up in level-ups or the trader unless you already carry it.
/// </summary>
public partial class Gatling : Weapon
{
    public override string DisplayName => "Gatling Gun";
    public override string Description => "Spins up, then hoses lead at the nearest zombie in front of you. Only Tiny can lift it.";

    private const float Range = 17f;
    private const float SpinUpTime = 0.9f, SpinDownTime = 1.4f;
    private const float SlowInterval = 0.38f;

    /// <summary>0 = still, 1 = full speed.</summary>
    public float Spin { get; private set; }
    private float _firingHold;
    private float _barrelAngle;
    private Node3D _gun, _barrels, _crank;
    private Vector3 _aimDir = Vector3.Forward;

    private float FastInterval => 0.1f - 0.008f * (Level - 1);
    private float Damage => 3f + 0.9f * (Level - 1);
    private int Pierce => Level >= 5 ? 1 : 0;
    private int Streams => 1 + Player.Stats.ProjectileBonus;

    protected override float BaseCooldown => Mathf.Lerp(SlowInterval, FastInterval, Spin);

    public override string NextLevelText() => (Level + 1) switch
    {
        5 => "+0.9 damage, faster, bullets pierce 1 zombie",
        _ => "+0.9 damage, fires faster when spun up",
    };

    /// <summary>The Gatling's geometry (also used by the Almanac preview). Barrels point along -Z.</summary>
    public static void BuildGun(Node3D gun)
    {
        var steel = new Color(0.22f, 0.22f, 0.24f);
        var brass = new Color(0.85f, 0.65f, 0.25f);
        Art.Box(gun, new Vector3(0.26f, 0.26f, 0.42f), steel, new Vector3(0, 0, 0.12f));               // breech housing
        Art.Box(gun, new Vector3(0.12f, 0.2f, 0.16f), brass, new Vector3(0, 0.22f, 0.08f));            // magazine hopper
        Art.Cyl(gun, 0.05f, 0.05f, 0.12f, Art.Wood, new Vector3(0.18f, 0, 0.2f), new Vector3(0, 0, 90)); // crank axle
        var barrels = new Node3D { Name = "Barrels", Position = new Vector3(0, 0, -0.1f) };
        gun.AddChild(barrels);
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.Tau / 6f;
            Art.Cyl(barrels, 0.028f, 0.028f, 0.75f, steel, new Vector3(Mathf.Cos(a) * 0.08f, Mathf.Sin(a) * 0.08f, -0.36f), new Vector3(90, 0, 0));
        }
        Art.Cyl(barrels, 0.12f, 0.12f, 0.05f, brass, new Vector3(0, 0, -0.08f), new Vector3(90, 0, 0)); // rear ring
        Art.Cyl(barrels, 0.11f, 0.11f, 0.04f, brass, new Vector3(0, 0, -0.62f), new Vector3(90, 0, 0)); // muzzle ring
        var crank = new Node3D { Name = "Crank", Position = new Vector3(0.25f, 0, 0.2f) };
        gun.AddChild(crank);
        Art.Box(crank, new Vector3(0.03f, 0.18f, 0.03f), steel, new Vector3(0, -0.07f, 0));
        Art.Cyl(crank, 0.025f, 0.025f, 0.1f, Art.Wood, new Vector3(0.05f, -0.15f, 0), new Vector3(0, 0, 90));
    }

    protected override void BuildModel()
    {
        _gun = new Node3D { Name = "GatlingModel", TopLevel = true };
        AddChild(_gun);
        BuildGun(_gun);
        _barrels = _gun.GetNode<Node3D>("Barrels");
        _crank = _gun.GetNode<Node3D>("Crank");
        Muzzle = new Marker3D { Name = "Muzzle", Position = new Vector3(0, 0, -0.8f) };
        _gun.AddChild(Muzzle);
        _aimDir = Player.ModelForward;
        PlaceGun(0f);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (Player != null && !Player.IsDead)
        {
            _firingHold -= dt;
            Spin = _firingHold > 0f ? Mathf.Min(1f, Spin + dt / SpinUpTime) : Mathf.Max(0f, Spin - dt / SpinDownTime);
        }
        base._PhysicsProcess(delta);
    }

    public override void _Process(double delta)
    {
        if (_gun == null || Player == null) return;
        PlaceGun((float)delta);
    }

    /// <summary>Hold the gun at belly height in front of the body, turning toward what we shoot at.</summary>
    private void PlaceGun(float dt)
    {
        if (_firingHold <= 0f)
        {
            var fwd = Player.ModelForward;
            fwd.Y = 0;
            if (fwd.LengthSquared() > 0.01f) _aimDir = _aimDir.Slerp(fwd.Normalized(), 1f - Mathf.Exp(-10f * dt)).Normalized();
        }
        var flat = new Vector3(_aimDir.X, 0, _aimDir.Z);
        if (flat.LengthSquared() < 0.001f) flat = Vector3.Forward;
        flat = flat.Normalized();
        var pos = Player.GlobalPosition + Vector3.Up * 1.0f + flat * 0.55f;
        var dir = _aimDir.LengthSquared() > 0.001f ? _aimDir : flat;
        if (Mathf.Abs(dir.Dot(Vector3.Up)) > 0.95f) dir = flat;
        _gun.GlobalTransform = new Transform3D(Basis.LookingAt(dir, Vector3.Up), pos);
        _gun.Visible = Player.Visible;

        _barrelAngle += Spin * 28f * dt;
        _barrels.Rotation = new Vector3(0, 0, _barrelAngle);
        _crank.Rotation = new Vector3(_barrelAngle * 0.5f, 0, 0);
    }

    protected override bool Fire()
    {
        var target = FindTargetAhead(Player.ChestPosition, Range * Mathf.Max(1f, Area));
        if (target == null) return false;
        _firingHold = 0.4f;
        var aim = AimPoint(target);
        Player.FaceToward(aim, 0.5f);
        Player.LeftArm.AimAt(aim, 0.5f);
        _aimDir = (aim - (Player.GlobalPosition + Vector3.Up)).Normalized();

        var from = MuzzlePoint;
        var baseDir = (aim - from).Normalized();
        int n = Streams;
        float wobble = Mathf.DegToRad(Mathf.Lerp(2f, 5f, Spin)); // a little spray when it's really going
        for (int i = 0; i < n; i++)
        {
            float fan = n == 1 ? 0f : Mathf.Lerp(-0.12f, 0.12f, i / (float)(n - 1));
            var dir = baseDir.Rotated(Vector3.Up, fan + Rng.RandfRange(-wobble, wobble));
            dir.Y += Rng.RandfRange(-0.02f, 0.02f);
            SpawnBullet(from, dir.Normalized(), 48f, Dmg(Damage), Range / 48f * 1.15f, Pierce, 1.2f, new Color(1f, 0.85f, 0.45f), 0.55f);
        }
        Fx.MuzzleFlash(World, from, new Color(1f, 0.75f, 0.35f), 0.8f);
        Sfx.At("gatling", from);
        return true;
    }
}
