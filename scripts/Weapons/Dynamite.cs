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
            any = true;
        }
        return any;
    }
}
