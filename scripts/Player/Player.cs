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
    /// <summary>Silver dollars, spent at Doc Pettigrew's wagon.</summary>
    public int Money { get; private set; }
    public event Action<int> MoneyChanged;
    public bool IsDead { get; private set; }
    /// <summary>Debug: ignore all damage.</summary>
    public bool GodMode;

    public readonly List<Weapon> Weapons = new();
    public readonly Dictionary<string, int> PassiveLevels = new();

    public CameraRig Rig;
    /// <summary>Right arm holds the starting revolver; left arm holds secondary weapons / throws.</summary>
    /// <summary>Who's playing (look + nothing else; bonuses are applied by Campaign). Set before adding to the tree.</summary>
    public CharacterDef Character = CharacterDef.Drifter;
    /// <summary>Campaign haul picked up this run (banked only if you survive).</summary>
    public int RunCoal, RunSalvage;
    /// <summary>Zombies drop silver more often (Silver-Tongue Sal).</summary>
    public bool LuckySilver;

    public ArmMount RightArm { get; private set; }
    public ArmMount LeftArm { get; private set; }
    /// <summary>Hip holster on the right side. A gun parented here hangs barrel-down (its -Z points down).</summary>
    public Node3D RightHolster { get; private set; }
    /// <summary>The way the character model is facing (world space, flat).</summary>
    public Vector3 ModelForward => _model.GlobalBasis.Z;
    /// <summary>Roughly chest height: used as a safe ray origin so shots can't start inside walls.</summary>
    public Vector3 ChestPosition => GlobalPosition + new Vector3(0, 1.2f, 0);
    public Vector3 Facing { get; private set; } = Vector3.Forward;
    /// <summary>
    /// The way the guns point (flat, normalized): where the camera looks with the over-the-shoulder camera,
    /// otherwise the way you last walked. Guns only fire at zombies inside a cone around this (Weapon.FireConeDegrees).
    /// </summary>
    public Vector3 AimForward => CameraRig.Shoulder && Rig != null ? Rig.FlatForward : Facing;

    public event Action Died;
    public event Action LeveledUp;
    public event Action<float> Damaged;

    private Node3D _model;
    private Node3D _legL, _legR;
    private float _iframes;
    private float _walkPhase;
    private Vector3 _pendingPush;     // displacement requested by zombies shoving us this frame
    private Vector3 _aimFacing;
    private float _aimFacingTimer;
    private const float MaxPushSpeed = 9f;

    public static float XpForLevel(int level) => 5f + level * 6f + Mathf.Pow(level, 1.6f);

    public override void _Ready()
    {
        CollisionLayer = Layers.Player;
        CollisionMask = Layers.World | Layers.Buildings;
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
        var look = Character ?? CharacterDef.Drifter;
        float g = look.Girth;
        float legX = 0.15f * Mathf.Sqrt(g);
        _legL = new Node3D { Position = new Vector3(-legX, 0.8f, 0) };
        _legR = new Node3D { Position = new Vector3(legX, 0.8f, 0) };
        _model.AddChild(_legL); _model.AddChild(_legR);
        var legSize = new Vector3(0.22f * Mathf.Sqrt(g), 0.8f, 0.24f * Mathf.Sqrt(g));
        Art.Box(_legL, legSize, look.Pants, new Vector3(0, -0.4f, 0));
        Art.Box(_legR, legSize, look.Pants, new Vector3(0, -0.4f, 0));
        Art.Box(_legL, new Vector3(legSize.X + 0.02f, 0.18f, 0.34f), Art.Black, new Vector3(0, -0.75f, 0.05f));
        Art.Box(_legR, new Vector3(legSize.X + 0.02f, 0.18f, 0.34f), Art.Black, new Vector3(0, -0.75f, 0.05f));

        // Duster coat, shirt, belt (and a belly for the stout ones)
        CharacterModel.BuildTorso(_model, look);
        // Arms. The model faces +Z, so the character's right side is -X.
        float sx = CharacterModel.ShoulderX(g);
        RightArm = new ArmMount { Name = "RightArm", Position = new Vector3(-sx, 1.45f, 0) };
        LeftArm = new ArmMount { Name = "LeftArm", Position = new Vector3(sx, 1.45f, 0) };
        _model.AddChild(RightArm);
        _model.AddChild(LeftArm);
        RightArm.Build(look.Coat, look.Skin);
        LeftArm.Build(look.Coat, look.Skin);
        // Gun belt holster on the right hip (the Peacemaker lives here between draws).
        float hip = 0.32f * g + 0.05f;
        RightHolster = new Node3D { Name = "RightHolster", Position = new Vector3(-hip, 0.95f, 0.03f), RotationDegrees = new Vector3(-90, 0, 0) };
        _model.AddChild(RightHolster);
        Art.Box(RightHolster, new Vector3(0.11f, 0.13f, 0.3f), Art.Leather.Darkened(0.35f), new Vector3(0, 0.03f, -0.2f));
        Art.Box(_model, new Vector3(0.06f, 0.14f, 0.12f), Art.Black, new Vector3(-hip + 0.03f, 0.87f, 0.03f)); // belt loop
        // Head and hat
        Art.Sphere(_model, 0.2f, look.Skin, new Vector3(0, 1.74f, 0));
        Art.Hat(_model, new Vector3(0, 1.88f, 0), look.HatColor, 1f, new Vector3(-6, 0, 0));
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

        // Zombies shoving us: convert the requested displacement into a velocity for this step only,
        // so walls still block it (MoveAndSlide) and it doesn't linger in our own momentum.
        var pushVel = _pendingPush / Mathf.Max(dt, 0.0001f);
        _pendingPush = Vector3.Zero;
        if (pushVel.Length() > MaxPushSpeed) pushVel = pushVel.Normalized() * MaxPushSpeed;
        v.X += pushVel.X; v.Z += pushVel.Z;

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
        Velocity -= new Vector3(pushVel.X, 0, pushVel.Z);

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
        if (dir.LengthSquared() > 0.01f) Facing = dir.Normalized();

        // Face what we're shooting at for a moment after firing, otherwise face where we're moving.
        _aimFacingTimer -= dt;
        // Over the shoulder, the body faces where the camera looks (strafe / backpedal), like a shooter.
        // With the classic camera it turns to face where it's walking. Either way that's where the guns point.
        Vector3 moveLook = CameraRig.Shoulder && Rig != null ? Rig.FlatForward : (dir.LengthSquared() > 0.01f ? dir : Vector3.Zero);
        Vector3 look = _aimFacingTimer > 0f ? _aimFacing : moveLook;
        if (look != Vector3.Zero)
        {
            float targetYaw = Mathf.Atan2(look.X, look.Z);
            _model.Rotation = new Vector3(0, Mathf.LerpAngle(_model.Rotation.Y, targetYaw, 1f - Mathf.Exp(-18f * dt)), 0);
        }
        RightArm.Tick(dt);
        LeftArm.Tick(dt);
        float speed = new Vector2(Velocity.X, Velocity.Z).Length();
        _walkPhase += dt * speed * 1.6f;
        float swing = Mathf.Sin(_walkPhase) * Mathf.Clamp(speed / Stats.MoveSpeed, 0, 1) * 0.7f;
        _legL.Rotation = new Vector3(swing, 0, 0);
        _legR.Rotation = new Vector3(-swing, 0, 0);
        _model.Position = new Vector3(0, Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.06f * Mathf.Clamp(speed, 0, 1), 0);
    }

    /// <summary>Turn the body toward a point we're attacking (used by weapons).</summary>
    public void FaceToward(Vector3 worldPoint, float hold = 0.4f)
    {
        var d = worldPoint - GlobalPosition;
        d.Y = 0;
        if (d.LengthSquared() < 0.0001f) return;
        _aimFacing = d.Normalized();
        _aimFacingTimer = hold;
    }

    /// <summary>Zombies call this to shove the player (a displacement in metres, applied next physics step).</summary>
    public void AddPush(Vector3 displacement)
    {
        if (IsDead) return;
        displacement.Y = 0;
        _pendingPush += displacement;
    }

    public void TakeDamage(float amount)
    {
        if (IsDead || GodMode || _iframes > 0f) return;
        amount = Mathf.Max(1f, amount - Stats.Armor);
        Health -= amount;
        _iframes = 0.5f;
        Damaged?.Invoke(amount);
        if (Health > 0f) Sfx.At("player_hurt", ChestPosition);
        if (Health <= 0f)
        {
            Health = 0f;
            IsDead = true;
            _model.Visible = true;
            _model.RotationDegrees = new Vector3(-90, _model.RotationDegrees.Y, 0);
            _model.Position = new Vector3(0, 0.25f, 0);
            Sfx.At("player_death", ChestPosition);
            Died?.Invoke();
        }
    }

    /// <summary>Debug: die immediately, even in god mode.</summary>
    public void Kill()
    {
        GodMode = false;
        _iframes = 0f;
        TakeDamage(Health + Stats.Armor + 99999f);
    }

    public void AddMoney(int amount)
    {
        Money = Mathf.Max(0, Money + amount);
        MoneyChanged?.Invoke(Money);
    }

    /// <summary>Spend money if we have enough. Returns false (and spends nothing) otherwise.</summary>
    public bool Spend(int amount)
    {
        if (amount > Money) return false;
        AddMoney(-amount);
        return true;
    }

    /// <summary>Brief invulnerability, e.g. after closing the trader's shop.</summary>
    public void GrantInvulnerability(float seconds) => _iframes = Mathf.Max(_iframes, seconds);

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
        weapon.Equip();
    }
}
