using Godot;

namespace GravedustGulch;

/// <summary>
/// A single zombie. Not a physics body: zombies are moved by EnemyManager each physics frame,
/// which is much cheaper than hundreds of CharacterBody3Ds and keeps the horde smooth.
/// </summary>
public partial class Enemy : Node3D
{
    public EnemyDef Def { get; private set; }
    public float Hp { get; private set; }
    public float MaxHp { get; private set; }
    public float Speed { get; private set; }
    public float Damage { get; private set; }
    public float Radius => Def.Radius;
    public bool IsDead { get; private set; }
    public bool IsRising => _riseTimer > 0f;

    /// <summary>Extra push applied by separation and knockback; decays over time.</summary>
    public Vector3 Push;

    private Node3D _model;
    private float _riseTimer;
    private float _phase;
    private float _hitPunch;
    private Label3D _xrayLabel;
    private Vector3 _moveDir;     // smoothed walking direction
    private Vector3 _pathDir;     // latest pathfinding answer
    private bool _pathDirect = true;
    private float _pathTimer;
    private float _xrayLabelTimer;
    private HealthBar _bar;
    private Vector3 _lastHitDir;
    private float _lastKnock;
    private const float RiseTime = 0.7f;

    public void Setup(EnemyDef def, float hpMult, float speedMult)
    {
        Def = def;
        MaxHp = def.MaxHp * hpMult;
        Hp = MaxHp;
        Speed = def.Speed * speedMult;
        Damage = def.Damage * (1f + (hpMult - 1f) * 0.3f);
        _phase = GD.Randf() * 10f;
        _riseTimer = RiseTime;

        _model = new Node3D();
        AddChild(_model);
        def.BuildModel(_model);
        _model.Position = new Vector3(0, -Def.Height, 0);
        _bar = HealthBar.Create(def.IsBoss);
        _bar.Position = new Vector3(0, def.Height + (def.IsBoss ? 0.5f : 0.35f), 0);
        AddChild(_bar);
        if (XRay.Enabled) SetXray(true, XRay.Labels);
    }

    /// <summary>Debug x-ray: glow through walls, optionally with a name/HP label.</summary>
    public void SetXray(bool on, bool labels)
    {
        XRay.Apply(_model, Def.XrayColor, on);
        bool wantLabel = on && labels;
        if (wantLabel && _xrayLabel == null)
        {
            _xrayLabel = XRay.MakeLabel(Def.XrayColor);
            _xrayLabel.Position = new Vector3(0, Def.Height + 0.9f, 0);
            AddChild(_xrayLabel);
            UpdateXrayLabel();
        }
        else if (!wantLabel && _xrayLabel != null)
        {
            _xrayLabel.QueueFree();
            _xrayLabel = null;
        }
    }

    private void UpdateXrayLabel()
    {
        if (_xrayLabel != null) _xrayLabel.Text = $"{Def.Name}\n{Mathf.CeilToInt(Mathf.Max(Hp, 0))}/{Mathf.CeilToInt(MaxHp)}";
    }

    public void Tick(float dt, Player player, Arena arena, FlowField flow)
    {
        if (IsDead) return;
        _phase += dt * (Speed * 2.2f);
        if (_xrayLabel != null && (_xrayLabelTimer -= dt) <= 0f) { _xrayLabelTimer = 0.2f; UpdateXrayLabel(); }
        _bar.Tick(dt, Hp / MaxHp);

        if (_riseTimer > 0f)
        {
            // Clawing up out of the dirt
            _riseTimer -= dt;
            float t = 1f - Mathf.Max(_riseTimer, 0f) / RiseTime;
            _model.Position = new Vector3(Mathf.Sin(_phase * 6f) * 0.05f, Mathf.Lerp(-Def.Height, 0f, t), 0);
            return;
        }

        var toPlayer = player.GlobalPosition - GlobalPosition;
        toPlayer.Y = 0;
        float dist = toPlayer.Length();
        Vector3 dir = dist > 0.001f ? toPlayer / dist : Vector3.Zero;

        // Pathfinding: walk straight at the player when nothing's in the way, otherwise follow the
        // flow field around buildings / through doors. Re-checked a few times a second per zombie.
        _pathTimer -= dt;
        if (_pathTimer <= 0f)
        {
            _pathTimer = 0.15f + GD.Randf() * 0.1f;
            _pathDirect = flow == null || !flow.Enabled || dist < 2.5f || flow.LineClear(GlobalPosition, player.GlobalPosition);
            if (!_pathDirect)
            {
                _pathDir = flow.Direction(GlobalPosition);
                if (_pathDir == Vector3.Zero) _pathDirect = true;
            }
        }
        var want = _pathDirect || dist < 2.5f ? dir : _pathDir;
        _moveDir = _moveDir.Lerp(want, 1f - Mathf.Exp(-10f * dt));
        if (_moveDir.LengthSquared() > 0.0001f) _moveDir = _moveDir.Normalized();

        var pos = GlobalPosition + (_moveDir * Speed + Push) * dt;
        Push = Push.Lerp(Vector3.Zero, 1f - Mathf.Exp(-6f * dt));

        // Solid against the player: split the overlap between moving this zombie back and
        // shoving the player. Bigger zombies shove harder. Jumping over them avoids it.
        var pp = player.GlobalPosition;
        bool sameLevel = player.GlobalPosition.Y - GlobalPosition.Y < Def.Height * 0.8f;
        if (!player.IsDead && sameLevel)
        {
            var away = new Vector3(pos.X - pp.X, 0, pos.Z - pp.Z);
            float d = away.Length();
            float min = Radius + Player.Radius;
            if (d < min)
            {
                away = d > 0.001f ? away / d : -dir;
                float overlap = min - d;
                pos += away * overlap * (1f - Def.PushStrength);
                player.AddPush(-away * overlap * Def.PushStrength);
            }
        }

        pos = arena.ResolveObstacles(pos, Radius);
        pos.Y = 0;
        GlobalPosition = pos;
        dist = new Vector2(pos.X - pp.X, pos.Z - pp.Z).Length();

        var face = _moveDir.LengthSquared() > 0.01f ? _moveDir : dir;
        if (face != Vector3.Zero)
        {
            float yaw = Mathf.Atan2(face.X, face.Z);
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, yaw, 1f - Mathf.Exp(-8f * dt)), 0);
        }

        // Shambling sway + hit punch
        _hitPunch = Mathf.Max(0f, _hitPunch - dt * 6f);
        float s = 1f + _hitPunch * 0.25f;
        _model.Scale = new Vector3(s, 1f / s, s);
        _model.Rotation = new Vector3(0, 0, Mathf.Sin(_phase) * (Def.Speed > 4f ? 0.05f : 0.14f));
        _model.Position = new Vector3(0, Mathf.Abs(Mathf.Sin(_phase)) * 0.06f, 0);

        // Contact damage
        float reach = Radius + Player.Radius + 0.15f;
        if (dist < reach && sameLevel)
            player.TakeDamage(Damage);
    }

    /// <summary>Returns true if this hit killed the zombie.</summary>
    public bool TakeHit(float damage, Vector3 knockDir, float knockback)
    {
        if (IsDead) return false;
        Hp -= damage;
        _hitPunch = 1f;
        _bar.OnDamaged();
        _lastHitDir = knockDir;
        _lastKnock = knockback;
        if (knockback > 0f)
        {
            knockDir.Y = 0;
            Push += knockDir.Normalized() * knockback * (1f - Def.KnockbackResist);
        }
        DamageNumber.Spawn(GetParent<Node3D>(), GlobalPosition + new Vector3(0, Def.Height + 0.3f, 0), damage, Def.IsBoss);
        if (Hp <= 0f)
        {
            Die();
            return true;
        }
        Sfx.At("zombie_hit", GlobalPosition + new Vector3(0, Def.Height * 0.6f, 0));
        return false;
    }

    private void Die()
    {
        IsDead = true;
        _bar.Visible = false;
        var mouth = GlobalPosition + new Vector3(0, Def.Height * 0.8f, 0);
        if (Def.IsBoss) Sfx.At("boss_roar", mouth, 0f, 0.8f);
        else if (Def == EnemyDef.Coyote) Sfx.At("coyote_yelp", mouth);
        else Sfx.At("zombie_death", mouth);
        if (_xrayLabel != null) { _xrayLabel.QueueFree(); _xrayLabel = null; }

        // Ragdoll: hand the model to a tumbling corpse that lingers (Options → Corpses).
        var corpses = GetParent<EnemyManager>()?.Corpses;
        if (Settings.Ragdolls && corpses != null && Settings.MaxCorpses > 0 && _riseTimer <= 0f)
        {
            XRay.Apply(_model, Def.XrayColor, false);
            _model.Scale = Vector3.One;
            var corpse = Corpse.FromEnemy(corpses, _model, GlobalTransform, Def, _lastHitDir, 4f + _lastKnock * 0.8f);
            corpses.Add(corpse);
            _model = null;
            QueueFree();
            return;
        }

        // Sink back into the grave, then free
        var tw = CreateTween();
        tw.TweenProperty(_model, "rotation", new Vector3(-1.4f, 0, 0.3f), 0.2f);
        tw.TweenProperty(_model, "position", new Vector3(0, -Def.Height * 1.1f, 0), 0.5f);
        tw.TweenCallback(Callable.From(QueueFree));
    }
}
