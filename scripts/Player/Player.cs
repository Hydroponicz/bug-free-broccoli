using System;
using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>The gunslinger. Moves, jumps, levels up; weapons are child nodes that fire on their own.</summary>
public partial class Player : CharacterBody3D
{
    public const float Radius = 0.45f;
    private const float Gravity = 24f;
    private const float JumpVelocity = 9f;
    private const float Acceleration = 14f;

    public PlayerStats Stats { get; } = new();
    public float Health { get; private set; }
    public int Level { get; private set; } = 1;
    public float Xp { get; private set; }
    public float XpToNext { get; private set; } = XpForLevel(1);
    public int PendingLevelUps { get; set; }
    public bool IsDead { get; private set; }

    public readonly List<Weapon> Weapons = new();
    public readonly Dictionary<string, int> PassiveLevels = new();

    public CameraRig Rig;
    public Vector3 Facing { get; private set; } = Vector3.Forward;

    public event Action Died;
    public event Action LeveledUp;
    public event Action<float> Damaged;

    private Node3D _model;
    private Node3D _legL, _legR;
    private float _iframes;
    private float _walkPhase;

    public static float XpForLevel(int level) => 5f + level * 6f + Mathf.Pow(level, 1.6f);

    public override void _Ready()
    {
        CollisionLayer = 2;
        CollisionMask = 1;
        FloorSnapLength = 0.3f;
        Health = Stats.MaxHealth;

        AddChild(new CollisionShape3D
        {
            Shape = new CapsuleShape3D { Radius = Radius, Height = 1.8f },
            Position = new Vector3(0, 0.9f, 0),
        });
        BuildModel();
    }

    private void BuildModel()
    {
        _model = new Node3D { Rotation = new Vector3(0, Mathf.Pi, 0) }; // face away from camera
        AddChild(_model);
        _legL = new Node3D { Position = new Vector3(-0.15f, 0.8f, 0) };
        _legR = new Node3D { Position = new Vector3(0.15f, 0.8f, 0) };
        _model.AddChild(_legL); _model.AddChild(_legR);
        Art.Box(_legL, new Vector3(0.22f, 0.8f, 0.24f), Art.Denim, new Vector3(0, -0.4f, 0));
        Art.Box(_legR, new Vector3(0.22f, 0.8f, 0.24f), Art.Denim, new Vector3(0, -0.4f, 0));
        Art.Box(_legL, new Vector3(0.24f, 0.18f, 0.34f), Art.Black, new Vector3(0, -0.75f, 0.05f));
        Art.Box(_legR, new Vector3(0.24f, 0.18f, 0.34f), Art.Black, new Vector3(0, -0.75f, 0.05f));

        // Duster coat, shirt, belt
        Art.Box(_model, new Vector3(0.62f, 0.75f, 0.36f), Art.Leather, new Vector3(0, 1.17f, 0));
        Art.Box(_model, new Vector3(0.3f, 0.55f, 0.02f), Art.ShirtRed, new Vector3(0, 1.25f, 0.19f));
        Art.Box(_model, new Vector3(0.64f, 0.1f, 0.38f), Art.Black, new Vector3(0, 0.85f, 0));
        Art.Box(_model, new Vector3(0.1f, 0.08f, 0.02f), Art.Gold, new Vector3(0, 0.85f, 0.2f));
        // Arms + revolver in right hand
        Art.Box(_model, new Vector3(0.16f, 0.6f, 0.18f), Art.Leather, new Vector3(-0.4f, 1.15f, 0));
        Art.Box(_model, new Vector3(0.16f, 0.6f, 0.18f), Art.Leather, new Vector3(0.4f, 1.15f, 0.1f), new Vector3(-30, 0, 0));
        Art.Box(_model, new Vector3(0.08f, 0.12f, 0.35f), Art.Black, new Vector3(0.4f, 0.95f, 0.4f));
        // Head, bandana, hat
        Art.Sphere(_model, 0.2f, Art.Skin, new Vector3(0, 1.74f, 0));
        Art.Box(_model, new Vector3(0.36f, 0.14f, 0.1f), Art.ShirtRed, new Vector3(0, 1.6f, 0.14f));
        Art.Hat(_model, new Vector3(0, 1.88f, 0), Art.Leather, 1f, new Vector3(-6, 0, 0));
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (IsDead) return;

        // Movement relative to camera
        var input = Input.GetVector(GameInput.MoveLeft, GameInput.MoveRight, GameInput.MoveForward, GameInput.MoveBack);
        Vector3 forward = Rig?.FlatForward ?? Vector3.Forward;
        Vector3 right = Rig?.FlatRight ?? Vector3.Right;
        Vector3 dir = right * input.X - forward * input.Y;
        if (dir.LengthSquared() > 1f) dir = dir.Normalized();

        var v = Velocity;
        var targetH = dir * Stats.MoveSpeed;
        var h = new Vector3(v.X, 0, v.Z).Lerp(targetH, 1f - Mathf.Exp(-Acceleration * dt));
        v.X = h.X; v.Z = h.Z;

        if (IsOnFloor())
        {
            if (Input.IsActionJustPressed(GameInput.Jump)) v.Y = JumpVelocity;
        }
        else
        {
            v.Y -= Gravity * dt;
        }
        Velocity = v;
        MoveAndSlide();

        // Safety net: never fall through the world
        if (GlobalPosition.Y < -5f) GlobalPosition = new Vector3(0, 1, 0);

        Animate(dt, dir);

        if (Stats.Regen > 0f) Heal(Stats.Regen * dt);
        if (_iframes > 0f)
        {
            _iframes -= dt;
            _model.Visible = _iframes <= 0f || Mathf.PosMod(_iframes, 0.12f) > 0.05f;
        }
    }

    private void Animate(float dt, Vector3 dir)
    {
        if (dir.LengthSquared() > 0.01f)
        {
            Facing = dir.Normalized();
            float targetYaw = Mathf.Atan2(dir.X, dir.Z);
            _model.Rotation = new Vector3(0, Mathf.LerpAngle(_model.Rotation.Y, targetYaw, 1f - Mathf.Exp(-16f * dt)), 0);
        }
        float speed = new Vector2(Velocity.X, Velocity.Z).Length();
        _walkPhase += dt * speed * 1.6f;
        float swing = Mathf.Sin(_walkPhase) * Mathf.Clamp(speed / Stats.MoveSpeed, 0, 1) * 0.7f;
        _legL.Rotation = new Vector3(swing, 0, 0);
        _legR.Rotation = new Vector3(-swing, 0, 0);
        _model.Position = new Vector3(0, Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.06f * Mathf.Clamp(speed, 0, 1), 0);
    }

    public void TakeDamage(float amount)
    {
        if (IsDead || _iframes > 0f) return;
        amount = Mathf.Max(1f, amount - Stats.Armor);
        Health -= amount;
        _iframes = 0.5f;
        Damaged?.Invoke(amount);
        if (Health <= 0f)
        {
            Health = 0f;
            IsDead = true;
            _model.Visible = true;
            _model.RotationDegrees = new Vector3(-90, _model.RotationDegrees.Y, 0);
            _model.Position = new Vector3(0, 0.25f, 0);
            Died?.Invoke();
        }
    }

    public void Heal(float amount) => Health = Mathf.Min(Stats.MaxHealth, Health + amount);

    public void AddMaxHealth(float amount)
    {
        Stats.MaxHealth += amount;
        Health += amount;
    }

    public void AddXp(float amount)
    {
        if (IsDead) return;
        Xp += amount * Stats.XpMult;
        while (Xp >= XpToNext)
        {
            Xp -= XpToNext;
            Level++;
            XpToNext = XpForLevel(Level);
            PendingLevelUps++;
        }
        if (PendingLevelUps > 0) LeveledUp?.Invoke();
    }

    public T GetWeapon<T>() where T : Weapon
    {
        foreach (var w in Weapons) if (w is T t) return t;
        return null;
    }

    public void AddWeapon(Weapon weapon, EnemyManager enemies, Node3D world)
    {
        weapon.Init(this, enemies, world);
        Weapons.Add(weapon);
        AddChild(weapon);
    }
}
