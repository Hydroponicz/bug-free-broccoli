using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Base class for auto-firing weapons. Subclasses define stats per level and what Fire() does.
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

    public void LevelUp()
    {
        if (!IsMaxed) Level++;
        OnLevelUp();
    }

    protected virtual void OnLevelUp() { }

    protected float Dmg(float baseDamage) => baseDamage * Player.Stats.DamageMult;
    protected float Area => Player.Stats.AreaMult;
    protected Vector3 Muzzle => Player.GlobalPosition + new Vector3(0, 1.0f, 0);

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
        b.Setup(Enemies, dir, speed, damage, life, pierce, knockback, color, size);
        World.AddChild(b);
        b.GlobalPosition = from;
    }
}
