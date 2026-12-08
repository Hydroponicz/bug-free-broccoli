using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Base class for auto-firing weapons. Subclasses define stats per level and what Fire() does.
/// Weapons with a visible model override BuildModel() and attach it to one of the player's hands,
/// placing a muzzle marker at the barrel tip; projectiles spawn from MuzzlePoint.
/// To add a weapon: subclass this, then register it in UpgradeDatabase.WeaponFactories.
/// </summary>
public abstract partial class Weapon : Node3D
{
    public abstract string DisplayName { get; }
    public virtual int MaxLevel => 6;
    public int Level { get; private set; } = 1;
    public bool IsMaxed => Level >= MaxLevel;

    protected Player Player;
    protected EnemyManager Enemies;
    protected Node3D World;
    protected readonly RandomNumberGenerator Rng = new();
    protected readonly List<Enemy> Hits = new();

    /// <summary>Marker at the barrel tip (null for weapons without a held model).</summary>
    protected Marker3D Muzzle;

    private float _timer = 0.5f;

    protected abstract float BaseCooldown { get; }
    /// <summary>Fire once. Return false if there was nothing to shoot at (retries soon).</summary>
    protected abstract bool Fire();
    /// <summary>Short description of what the *next* level gives.</summary>
    public abstract string NextLevelText();
    public abstract string Description { get; }

    public void Init(Player player, EnemyManager enemies, Node3D world)
    {
        Player = player;
        Enemies = enemies;
        World = world;
        Rng.Randomize();
    }

    /// <summary>Called once the weapon has been given to the player.</summary>
    public void Equip() => BuildModel();

    /// <summary>Override to attach a model to Player.RightArm.Hand / LeftArm.Hand and set Muzzle.</summary>
    protected virtual void BuildModel() { }

    public void LevelUp()
    {
        if (!IsMaxed) Level++;
        OnLevelUp();
    }

    protected virtual void OnLevelUp() { }

    /// <summary>What reaching <paramref name="level"/> gives (Almanac). Doesn't change the weapon.</summary>
    public string LevelText(int level)
    {
        int old = Level;
        Level = level - 1;
        string text = NextLevelText();
        Level = old;
        return text;
    }

    /// <summary>
    /// Guns only shoot at zombies in front of you: within this many degrees either side of where you're
    /// facing (Player.AimForward). 180 = all around (the old behaviour). Thrown weapons and auras ignore it.
    /// </summary>
    public static float FireConeDegrees = 50f;

    /// <summary>Nearest visible zombie in front of the player (inside the fire cone).</summary>
    protected Enemy FindTargetAhead(Vector3 eye, float range, HashSet<Enemy> exclude = null)
    {
        if (FireConeDegrees >= 180f) return Enemies.FindNearestVisible(eye, range, exclude);
        return Enemies.FindNearestVisible(eye, range, exclude, 6, Player.AimForward, Mathf.Cos(Mathf.DegToRad(FireConeDegrees)));
    }

    protected float Dmg(float baseDamage) => baseDamage * Player.Stats.DamageMult;
    protected float Area => Player.Stats.AreaMult;

    /// <summary>World position of the barrel tip (falls back to chest height).</summary>
    protected Vector3 MuzzlePoint => Muzzle != null && IsInstanceValid(Muzzle) ? Muzzle.GlobalPosition : Player.ChestPosition;

    /// <summary>Where to aim on a zombie: a bit above its middle.</summary>
    protected static Vector3 AimPoint(Enemy e) => e.GlobalPosition + new Vector3(0, e.Def.Height * 0.55f, 0);

    public override void _PhysicsProcess(double delta)
    {
        if (Player == null || Player.IsDead) return;
        _timer -= (float)delta;
        if (_timer > 0f) return;
        _timer = Fire() ? BaseCooldown * Player.Stats.CooldownMult : 0.1f;
    }

    protected void SpawnBullet(Vector3 from, Vector3 dir, float speed, float damage, float life, int pierce, float knockback, Color color, float size = 1f)
    {
        var b = new Bullet();
        b.Setup(Enemies, dir, speed, damage, life, pierce, knockback, color, size, Player.ChestPosition);
        World.AddChild(b);
        b.GlobalPosition = from;
    }
}
