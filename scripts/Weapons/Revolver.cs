using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>Peacemaker: auto-targets the nearest zombies.</summary>
public partial class Revolver : Weapon
{
    public override string DisplayName => "Peacemaker";
    public override string Description => "Fires at the nearest zombie.";
    protected override float BaseCooldown => Level >= 4 ? 0.75f : 0.95f;

    private float Damage => 10f + 4f * (Level - 1);
    private int Shots => 1 + (Level >= 2 ? 1 : 0) + (Level >= 5 ? 1 : 0) + Player.Stats.ProjectileBonus;
    private int Pierce => (Level >= 3 ? 1 : 0) + (Level >= 6 ? 2 : 0);

    private readonly HashSet<Enemy> _targeted = new();

    public override string NextLevelText() => (Level + 1) switch
    {
        2 => "+1 bullet, +4 damage",
        3 => "Bullets pierce 1 zombie, +4 damage",
        4 => "Faster fan-the-hammer, +4 damage",
        5 => "+1 bullet, +4 damage",
        6 => "Bullets pierce 3, +4 damage",
        _ => "+4 damage",
    };

    protected override bool Fire()
    {
        _targeted.Clear();
        bool fired = false;
        for (int i = 0; i < Shots; i++)
        {
            var target = Enemies.FindNearest(Player.GlobalPosition, 24f, _targeted) ?? Enemies.FindNearest(Player.GlobalPosition, 24f);
            if (target == null) break;
            _targeted.Add(target);
            var dir = target.GlobalPosition - Player.GlobalPosition;
            SpawnBullet(Muzzle, dir, 38f, Dmg(Damage), 0.9f, Pierce, 2.5f, new Color(1f, 0.85f, 0.4f));
            fired = true;
        }
        return fired;
    }
}
