using Godot;

namespace GravedustGulch;

/// <summary>Double-barrel scattergun: wide cone of pellets with heavy knockback.</summary>
public partial class Scattergun : Weapon
{
    public override string DisplayName => "Scattergun";
    public override string Description => "Blasts a cone of buckshot. Big knockback.";
    protected override float BaseCooldown => 1.7f - Level * 0.08f;

    private int Pellets => 5 + Level + Player.Stats.ProjectileBonus * 2;
    private float Damage => 6f + 2.5f * (Level - 1);

    public override string NextLevelText() => "+1 pellet, +2.5 damage, faster reload";

    protected override bool Fire()
    {
        var target = Enemies.FindNearest(Player.GlobalPosition, 11f * Area);
        if (target == null) return false;
        var baseDir = target.GlobalPosition - Player.GlobalPosition;
        baseDir.Y = 0;
        baseDir = baseDir.Normalized();
        float spread = Mathf.DegToRad(40f);
        int n = Pellets;
        for (int i = 0; i < n; i++)
        {
            float a = n == 1 ? 0 : Mathf.Lerp(-spread / 2, spread / 2, i / (float)(n - 1)) + Rng.RandfRange(-0.05f, 0.05f);
            var dir = baseDir.Rotated(Vector3.Up, a);
            SpawnBullet(Muzzle, dir, Rng.RandfRange(26f, 32f), Dmg(Damage), 0.38f * Area, 0, 7f, new Color(1f, 0.6f, 0.3f), 0.7f);
        }
        return true;
    }
}
