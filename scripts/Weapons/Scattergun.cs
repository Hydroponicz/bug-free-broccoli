using Godot;

namespace GravedustGulch;

/// <summary>Sawed-off double-barrel held in the left hand: wide cone of pellets with heavy knockback.</summary>
public partial class Scattergun : Weapon
{
    public override string DisplayName => "Scattergun";
    public override string Description => "Blasts a cone of buckshot at zombies in front of you. Big knockback.";
    protected override float BaseCooldown => 1.7f - Level * 0.08f;

    private int Pellets => 5 + Level + Player.Stats.ProjectileBonus * 2;
    private float Damage => 6f + 2.5f * (Level - 1);

    public override string NextLevelText() => "+1 pellet, +2.5 damage, faster reload";

    /// <summary>The scattergun's geometry (also used by the Almanac preview).</summary>
    public static void BuildGun(Node3D gun)
    {
        var steel = new Color(0.2f, 0.2f, 0.22f);
        Art.Box(gun, new Vector3(0.08f, 0.1f, 0.22f), Art.Wood, new Vector3(0, -0.03f, 0.06f), new Vector3(-12, 0, 0)); // stock
        Art.Box(gun, new Vector3(0.05f, 0.05f, 0.45f), steel, new Vector3(-0.028f, 0.03f, -0.22f));                     // barrels
        Art.Box(gun, new Vector3(0.05f, 0.05f, 0.45f), steel, new Vector3(0.028f, 0.03f, -0.22f));
        Art.Box(gun, new Vector3(0.07f, 0.04f, 0.2f), Art.Wood, new Vector3(0, -0.01f, -0.18f));                         // fore-end
    }

    protected override void BuildModel()
    {
        var hand = Player.LeftArm.Hand;
        var gun = new Node3D { Name = "ScattergunModel" };
        hand.AddChild(gun);
        BuildGun(gun);
        Muzzle = new Marker3D { Name = "Muzzle", Position = new Vector3(0, 0.03f, -0.46f) };
        gun.AddChild(Muzzle);
    }

    protected override bool Fire()
    {
        var target = FindTargetAhead(Player.ChestPosition, 11f * Area);
        if (target == null) return false;
        var aim = AimPoint(target);
        Player.FaceToward(aim);
        Player.LeftArm.AimAt(aim);
        var from = MuzzlePoint;
        var baseDir = (aim - from).Normalized();

        float spread = Mathf.DegToRad(40f);
        int n = Pellets;
        for (int i = 0; i < n; i++)
        {
            float a = n == 1 ? 0 : Mathf.Lerp(-spread / 2, spread / 2, i / (float)(n - 1)) + Rng.RandfRange(-0.05f, 0.05f);
            var dir = baseDir.Rotated(Vector3.Up, a);
            SpawnBullet(from, dir, Rng.RandfRange(26f, 32f), Dmg(Damage), 0.38f * Area, 0, 7f, new Color(1f, 0.6f, 0.3f), 0.7f);
        }
        Fx.MuzzleFlash(World, from, new Color(1f, 0.65f, 0.3f), 1.6f);
        Sfx.At("scattergun", from);
        return true;
    }
}
