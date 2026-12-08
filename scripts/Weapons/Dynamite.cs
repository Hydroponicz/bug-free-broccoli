using Godot;

namespace GravedustGulch;

/// <summary>Lobs lit sticks of dynamite at zombies; explodes in an area.</summary>
public partial class Dynamite : Weapon
{
    public override string DisplayName => "Dynamite";
    public override string Description => "Lobs explosive sticks into the horde.";
    protected override float BaseCooldown => 3.2f - Level * 0.15f;

    private int Sticks => 1 + Level / 2 + Player.Stats.ProjectileBonus;
    private float Damage => 28f + 10f * (Level - 1);
    private float Radius => (3.2f + 0.25f * Level) * Area;

    /// <summary>A bundle of three sticks with a lit fuse (Almanac preview).</summary>
    public static void BuildPreview(Node3D p)
    {
        var red = Art.Mat(new Color(0.8f, 0.15f, 0.1f));
        for (int i = 0; i < 3; i++)
            Art.Add(p, Art.CylMesh(0.07f, 0.07f, 0.45f), red, new Vector3((i - 1) * 0.13f, 0, i == 1 ? 0.08f : 0f), null, null, false);
        Art.Box(p, new Vector3(0.42f, 0.06f, 0.2f), new Color(0.35f, 0.25f, 0.15f), new Vector3(0, 0, 0.03f), null, false);
        Art.Glow(p, 0.05f, new Color(1f, 0.8f, 0.3f), new Vector3(0, 0.32f, 0.08f), 6f);
    }

    public override string NextLevelText() => (Level + 1) % 2 == 0 ? "+1 stick, +10 damage, bigger blast" : "+10 damage, bigger blast";

    protected override bool Fire()
    {
        bool any = false;
        for (int i = 0; i < Sticks; i++)
        {
            var target = Enemies.FindRandomInRange(Player.GlobalPosition, 16f, Rng);
            if (target == null) break;
            // Wind up and lob it from the left hand
            Player.FaceToward(target.GlobalPosition);
            Player.LeftArm.AimAt(target.GlobalPosition + new Vector3(0, 4f, 0), 0.35f);
            var stick = new DynamiteStick();
            stick.Setup(Enemies, target.GlobalPosition + new Vector3(Rng.RandfRange(-1, 1), 0, Rng.RandfRange(-1, 1)), Dmg(Damage), Radius, 0.75f + i * 0.08f);
            World.AddChild(stick);
            stick.GlobalPosition = Player.LeftArm.Hand.GlobalPosition;
            if (!any) { Sfx.At("throw", stick.GlobalPosition); Sfx.At("fuse", stick.GlobalPosition); }
            any = true;
        }
        return any;
    }
}
