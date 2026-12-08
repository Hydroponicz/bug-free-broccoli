using System;
using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Doc Pettigrew's barred stagecoach. Drives in from off-map, parks near the player, sells wares
/// for a while, then rides off. Zombies ignore it (the bars are just for show... and peace of mind).
/// The model faces +Z: horses at the front.
/// </summary>
public partial class Trader : Node3D
{
    public enum Phase { Arriving, Parked, Leaving }

    public const float InteractRange = 5.5f;
    public const float StayDuration = 60f;
    private const float ArriveDuration = 6f;
    private const float LeaveDuration = 7f;

    public Phase State { get; private set; } = Phase.Arriving;
    public int Visit { get; private set; }
    public float TimeLeft { get; private set; }
    public List<ShopItem> Stock { get; set; } = new();
    public int Rerolls { get; set; }
    /// <summary>The run's purchase history (shared by every visit; set by TraderManager).</summary>
    public TraderLedger Ledger { get; set; }

    public event Action Parked;
    public event Action Departed;
    public event Action<string> Announce;

    private Arena _arena;
    private Vector3 _from, _park, _exit;
    private float _t;
    private bool _warned;
    private Node3D _model;
    private readonly List<Node3D> _wheels = new();
    private readonly List<(Node3D Leg, float Phase)> _horseLegs = new();
    private Node3D _horses;
    private StaticBody3D _body;
    private float _anim, _dustTimer;
    private readonly List<ObstacleMap.Obstacle> _obstacles = new();
    private AudioStreamPlayer3D _rolling;

    public void Setup(Arena arena, Vector3 from, Vector3 park, Vector3 exit, int visit)
    {
        _arena = arena;
        _from = from;
        _park = park;
        _exit = exit;
        Visit = visit;
    }

    /// <summary>Skip the drive-in and appear parked (debug "trader here").</summary>
    public void ParkImmediately()
    {
        _t = 1f;
        GlobalPosition = _park;
        Park();
    }

    public override void _Ready()
    {
        BuildModel();
        _rolling = new AudioStreamPlayer3D { Stream = Sfx.Loop("wagon_loop"), Bus = Sfx.BusSfx, VolumeDb = Sfx.Catalog["wagon_loop"].VolumeDb, UnitSize = 10f, MaxDistance = 80f };
        AddChild(_rolling);
        if (!Sfx.Muted && _rolling.Stream != null && State != Phase.Parked) _rolling.Play();
        GlobalPosition = _from;
        FaceToward(_park - _from);
        if (XRay.Enabled) SetXray(true);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _anim += dt;
        switch (State)
        {
            case Phase.Arriving:
            {
                _t = Mathf.Min(1f, _t + dt / ArriveDuration);
                float e = 1f - Mathf.Pow(1f - _t, 3f); // ease out: rolls in, slows to a stop
                var prev = GlobalPosition;
                GlobalPosition = _from.Lerp(_park, e);
                AnimateDriving(dt, prev.DistanceTo(GlobalPosition) / dt);
                if (_t >= 1f) Park();
                break;
            }
            case Phase.Parked:
                TimeLeft -= dt;
                AnimateIdle();
                if (!_warned && TimeLeft <= 10f)
                {
                    _warned = true;
                    Announce?.Invoke("DOC IS PACKIN' UP - 10 SECONDS!");
                }
                if (TimeLeft <= 0f) Leave();
                break;
            case Phase.Leaving:
            {
                _t = Mathf.Min(1f, _t + dt / LeaveDuration);
                float e = _t * _t; // ease in: whip crack and away
                var prev = GlobalPosition;
                GlobalPosition = _park.Lerp(_exit, e);
                AnimateDriving(dt, prev.DistanceTo(GlobalPosition) / dt);
                if (_t >= 1f)
                {
                    Departed?.Invoke();
                    QueueFree();
                }
                break;
            }
        }
    }

    private void Park()
    {
        State = Phase.Parked;
        TimeLeft = StayDuration;
        _rolling?.Stop();
        Sfx.At("horse_whinny", GlobalPosition + new Vector3(0, 1.5f, 0));
        SetSolid(true);
        Parked?.Invoke();
    }

    public void Leave()
    {
        if (State == Phase.Leaving) return;
        if (State == Phase.Arriving) _park = GlobalPosition;
        State = Phase.Leaving;
        _t = 0f;
        if (_rolling?.Stream != null && !Sfx.Muted) _rolling.Play();
        Sfx.At("horse_whinny", GlobalPosition + new Vector3(0, 1.5f, 0), 0f, 1.1f);
        SetSolid(false);
        FaceToward(_exit - _park);
        Announce?.Invoke("DOC PETTIGREW RIDES OFF INTO THE NIGHT");
    }

    public bool PlayerInRange(Vector3 p)
    {
        if (State != Phase.Parked) return false;
        var d = p - GlobalPosition;
        d.Y = 0;
        return d.Length() < InteractRange;
    }

    private void FaceToward(Vector3 dir)
    {
        dir.Y = 0;
        if (dir.LengthSquared() < 0.001f) return;
        Rotation = new Vector3(0, Mathf.Atan2(dir.X, dir.Z), 0);
    }

    /// <summary>While parked the coach blocks the player and bullets; zombies walk around it.</summary>
    private void SetSolid(bool solid)
    {
        if (_body != null)
            foreach (var child in _body.GetChildren())
                if (child is CollisionShape3D cs) cs.Disabled = !solid;

        foreach (var o in _obstacles) _arena?.Map.Remove(o);
        _obstacles.Clear();
        if (!solid || _arena == null) return;
        var fwd = new Vector3(Mathf.Sin(Rotation.Y), 0, Mathf.Cos(Rotation.Y));
        var center = GlobalPosition - fwd * 0.3f;
        var horses = GlobalPosition + fwd * 3.3f;
        _obstacles.Add(_arena.Map.AddCircle(new Vector2(center.X, center.Z), 2.4f));
        _obstacles.Add(_arena.Map.AddCircle(new Vector2(horses.X, horses.Z), 1.4f));
    }

    public override void _ExitTree()
    {
        foreach (var o in _obstacles) _arena?.Map.Remove(o);
        _obstacles.Clear();
    }

    public void SetXray(bool on) => XRay.Apply(_model, new Color(0.3f, 0.9f, 1f), on);

    // ---------------------------------------------------------------- Animation
    private void AnimateDriving(float dt, float speed)
    {
        foreach (var w in _wheels) w.RotateX(speed * dt / 0.6f);
        foreach (var (leg, phase) in _horseLegs)
            leg.Rotation = new Vector3(Mathf.Sin(_anim * 12f + phase) * 0.6f * Mathf.Clamp(speed / 6f, 0f, 1f), 0, 0);
        _horses.Position = new Vector3(0, Mathf.Abs(Mathf.Sin(_anim * 12f)) * 0.08f * Mathf.Clamp(speed / 6f, 0f, 1f), 0);

        _dustTimer -= dt;
        if (speed > 1f && _dustTimer <= 0f && GetParent() is Node3D world)
        {
            _dustTimer = 0.07f;
            var back = -new Vector3(Mathf.Sin(Rotation.Y), 0, Mathf.Cos(Rotation.Y));
            var side = new Vector3(back.Z, 0, -back.X);
            var p = GlobalPosition + back * 1.8f + side * (GD.Randf() < 0.5f ? 1f : -1f) + new Vector3(0, 0.3f, 0);
            Fx.Puff(world, p, new Color(0.7f, 0.58f, 0.42f, 0.6f));
        }
    }

    private void AnimateIdle()
    {
        foreach (var (leg, _) in _horseLegs) leg.Rotation = Vector3.Zero;
        _horses.Position = new Vector3(0, Mathf.Sin(_anim * 1.5f) * 0.02f, 0);
    }

    // ---------------------------------------------------------------- Model
    private void BuildModel()
    {
        _model = new Node3D { Name = "Model" };
        AddChild(_model);
        var m = _model;
        var paint = new Color(0.42f, 0.10f, 0.10f);
        var trim = new Color(0.85f, 0.65f, 0.25f);
        var steel = new Color(0.3f, 0.3f, 0.33f);

        // Chassis, body, trim, roof
        Art.Box(m, new Vector3(1.6f, 0.2f, 3.8f), Art.WoodDark, new Vector3(0, 0.85f, -0.2f));
        Art.Box(m, new Vector3(2.0f, 1.9f, 3.0f), paint, new Vector3(0, 1.9f, -0.3f));
        Art.Box(m, new Vector3(2.05f, 0.1f, 3.05f), trim, new Vector3(0, 0.98f, -0.3f));
        Art.Box(m, new Vector3(2.05f, 0.1f, 3.05f), trim, new Vector3(0, 2.82f, -0.3f));
        Art.Box(m, new Vector3(2.2f, 0.15f, 3.3f), Art.WoodDark, new Vector3(0, 2.95f, -0.3f));

        // Barred windows on both sides, with glowing tonic bottles inside
        foreach (float side in new[] { -1f, 1f })
        {
            foreach (float z in new[] { 0.35f, -0.95f })
            {
                Art.Box(m, new Vector3(0.04f, 0.8f, 0.95f), new Color(0.05f, 0.03f, 0.02f), new Vector3(side * 1.01f, 2.15f, z));
                for (int b = 0; b < 5; b++)
                    Art.Box(m, new Vector3(0.05f, 0.9f, 0.05f), steel, new Vector3(side * 1.06f, 2.15f, z - 0.4f + b * 0.2f));
                Art.Box(m, new Vector3(0.06f, 0.06f, 1.0f), steel, new Vector3(side * 1.06f, 2.58f, z));
                Art.Box(m, new Vector3(0.06f, 0.06f, 1.0f), steel, new Vector3(side * 1.06f, 1.72f, z));
                var colors = new[] { new Color(0.3f, 1f, 0.4f), new Color(0.8f, 0.4f, 1f), new Color(1f, 0.7f, 0.2f) };
                for (int i = 0; i < 3; i++)
                    Art.Add(m, Art.CylMesh(0.06f, 0.07f, 0.22f), Art.Mat(colors[i], true, 2.5f), new Vector3(side * 0.93f, 1.95f, z - 0.25f + i * 0.25f), null, null, false);
            }

            // Painted sign along the side
            m.AddChild(new Label3D
            {
                Text = "DOC PETTIGREW'S\nMIRACLE TONICS",
                FontSize = 64,
                OutlineSize = 10,
                Modulate = trim,
                OutlineModulate = new Color(0.1f, 0.03f, 0.02f),
                PixelSize = 0.006f,
                Position = new Vector3(side * 1.03f, 1.35f, -0.3f),
                RotationDegrees = new Vector3(0, side * 90f, 0),
            });
        }

        // Doc himself, peering out from behind the bars (+X side)
        Art.Sphere(m, 0.17f, Art.Skin, new Vector3(0.72f, 2.2f, 0.35f));
        Art.Box(m, new Vector3(0.05f, 0.04f, 0.22f), new Color(0.25f, 0.18f, 0.12f), new Vector3(0.88f, 2.13f, 0.35f)); // mustache
        Art.Cyl(m, 0.26f, 0.26f, 0.03f, Art.Black, new Vector3(0.72f, 2.34f, 0.35f));
        Art.Cyl(m, 0.14f, 0.14f, 0.32f, Art.Black, new Vector3(0.72f, 2.5f, 0.35f)); // top hat

        // Cargo on the roof
        Art.Box(m, new Vector3(0.7f, 0.5f, 0.6f), Art.Wood, new Vector3(-0.4f, 3.28f, -0.9f));
        Art.Box(m, new Vector3(0.6f, 0.4f, 0.6f), Art.Wood, new Vector3(0.45f, 3.23f, -0.6f));
        Art.Cyl(m, 0.3f, 0.3f, 0.7f, Art.Wood, new Vector3(0.1f, 3.38f, 0.4f));
        // Lantern on a pole at the front corner
        Art.Box(m, new Vector3(0.06f, 0.8f, 0.06f), steel, new Vector3(0.95f, 3.3f, 1.1f));
        Art.Glow(m, 0.14f, new Color(1f, 0.75f, 0.35f), new Vector3(0.95f, 3.7f, 1.1f), 5f);
        m.AddChild(new OmniLight3D { Position = new Vector3(0.95f, 3.7f, 1.1f), LightColor = new Color(1f, 0.7f, 0.35f), LightEnergy = 2.5f, OmniRange = 12f });

        // Big billboard sign so the player can spot the wagon from afar
        m.AddChild(new Label3D
        {
            Text = "$  MIRACLE TONICS  $",
            FontSize = 72,
            OutlineSize = 12,
            Modulate = trim,
            OutlineModulate = new Color(0.1f, 0.03f, 0.02f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            PixelSize = 0.01f,
            Position = new Vector3(0, 4.6f, -0.3f),
        });

        // Wheels (spokes so the rotation reads)
        AddWheel(m, new Vector3(-1.08f, 0.65f, -1.3f), 0.65f);
        AddWheel(m, new Vector3(1.08f, 0.65f, -1.3f), 0.65f);
        AddWheel(m, new Vector3(-0.98f, 0.5f, 1.0f), 0.5f);
        AddWheel(m, new Vector3(0.98f, 0.5f, 1.0f), 0.5f);

        // Driver's bench, footboard and tongue
        Art.Box(m, new Vector3(1.8f, 0.15f, 0.6f), Art.WoodDark, new Vector3(0, 2.1f, 1.45f));
        Art.Box(m, new Vector3(1.8f, 0.1f, 0.5f), Art.WoodDark, new Vector3(0, 1.4f, 1.6f));
        Art.Box(m, new Vector3(0.12f, 0.12f, 2.4f), Art.WoodDark, new Vector3(0, 0.95f, 2.8f));

        // Two horses
        _horses = new Node3D { Name = "Horses" };
        m.AddChild(_horses);
        AddHorse(_horses, new Vector3(-0.55f, 0, 3.4f), new Color(0.35f, 0.22f, 0.13f), 0f);
        AddHorse(_horses, new Vector3(0.55f, 0, 3.4f), new Color(0.22f, 0.15f, 0.1f), 1.3f);

        // Collision (enabled only while parked)
        _body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        _body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.3f, 3.1f, 4.2f) }, Position = new Vector3(0, 1.55f, -0.2f), Disabled = true });
        _body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.0f, 2.0f, 2.4f) }, Position = new Vector3(0, 1.0f, 3.4f), Disabled = true });
        AddChild(_body);
    }

    private void AddWheel(Node3D parent, Vector3 pos, float r)
    {
        var w = new Node3D { Position = pos };
        parent.AddChild(w);
        Art.Cyl(w, r, r, 0.12f, Art.WoodDark, Vector3.Zero, new Vector3(0, 0, 90));
        Art.Box(w, new Vector3(0.14f, r * 1.9f, 0.08f), Art.Wood, Vector3.Zero);
        Art.Box(w, new Vector3(0.14f, 0.08f, r * 1.9f), Art.Wood, Vector3.Zero);
        _wheels.Add(w);
    }

    private void AddHorse(Node3D parent, Vector3 pos, Color coat, float phase)
    {
        var h = new Node3D { Position = pos };
        parent.AddChild(h);
        Art.Box(h, new Vector3(0.5f, 0.6f, 1.5f), coat, new Vector3(0, 1.35f, 0));
        Art.Box(h, new Vector3(0.28f, 0.7f, 0.35f), coat, new Vector3(0, 1.85f, 0.65f), new Vector3(-30, 0, 0));
        Art.Box(h, new Vector3(0.26f, 0.3f, 0.6f), coat, new Vector3(0, 2.2f, 0.95f), new Vector3(20, 0, 0));
        Art.Box(h, new Vector3(0.08f, 0.35f, 0.5f), Art.Black, new Vector3(0, 2.15f, 0.55f), new Vector3(-30, 0, 0)); // mane
        Art.Box(h, new Vector3(0.1f, 0.5f, 0.1f), Art.Black, new Vector3(0, 1.3f, -0.8f), new Vector3(25, 0, 0));   // tail
        Art.Box(h, new Vector3(0.55f, 0.08f, 0.5f), Art.Leather, new Vector3(0, 1.67f, 0.1f));                       // harness
        int i = 0;
        foreach (var (x, z) in new[] { (-0.17f, 0.55f), (0.17f, 0.55f), (-0.17f, -0.55f), (0.17f, -0.55f) })
        {
            var leg = new Node3D { Position = new Vector3(x, 1.1f, z) };
            h.AddChild(leg);
            Art.Box(leg, new Vector3(0.12f, 1.1f, 0.12f), coat.Darkened(0.15f), new Vector3(0, -0.55f, 0));
            Art.Box(leg, new Vector3(0.14f, 0.1f, 0.16f), Art.Black, new Vector3(0, -1.08f, 0.02f));
            _horseLegs.Add((leg, phase + (i % 2 == 0 ? 0f : Mathf.Pi) + (i >= 2 ? Mathf.Pi * 0.5f : 0f)));
            i++;
        }
    }
}
