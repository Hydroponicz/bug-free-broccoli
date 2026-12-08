using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// The desert rolling past the train. The train stands still; the ground texture, sleepers, cacti,
/// rocks, telegraph poles and far-off mesas slide backwards (-X) and wrap around.
/// Also sets up the dusk sky and sun for the train (as the camera's environment).
/// </summary>
public partial class Scenery : Node3D
{
    /// <summary>Metres per second the train appears to travel.</summary>
    public float Speed = 14f;
    public float TargetSpeed = 14f;
    public Godot.Environment Environment { get; private set; }

    private const float Span = 320f;          // props wrap within [-Span/2, Span/2] around the train
    private const float SleeperGap = 1.1f;
    private readonly List<(Node3D Node, float Parallax)> _props = new();
    private readonly List<Node3D> _sleepers = new();
    private StandardMaterial3D _groundMat;
    private float _groundOffset;
    private readonly RandomNumberGenerator _rng = new();

    public float TrainMid;

    public override void _Ready()
    {
        _rng.Seed = 1881;
        BuildSky();
        BuildGround();
        BuildTrack();
        for (int i = 0; i < 70; i++) AddProp(near: true);
        for (int i = 0; i < 26; i++) AddProp(near: false);
        for (float x = -Span / 2; x < Span / 2; x += 32f) AddPole(x);
        for (int i = 0; i < 14; i++) AddMesa(i);
    }

    private void BuildSky()
    {
        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.22f, 0.27f, 0.45f),
            SkyHorizonColor = new Color(0.95f, 0.55f, 0.3f),
            GroundHorizonColor = new Color(0.8f, 0.5f, 0.3f),
            GroundBottomColor = new Color(0.25f, 0.15f, 0.1f),
            SunAngleMax = 12f,
        };
        Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = 0.75f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            GlowEnabled = true,
            FogEnabled = true,
            FogDensity = 0.0035f,
            FogLightColor = new Color(0.85f, 0.55f, 0.38f),
        };
        AddChild(new DirectionalLight3D
        {
            LightColor = new Color(1f, 0.72f, 0.45f),
            LightEnergy = 1.15f,
            ShadowEnabled = true,
            DirectionalShadowMaxDistance = 60f,
            RotationDegrees = new Vector3(-18, -60, 0), // low sun ahead-left of the train
        });
    }

    private void BuildGround()
    {
        _groundMat = (StandardMaterial3D)Art.Tex("ground", new Color(1.15f, 0.88f, 0.66f), 0.2f).Duplicate();
        Art.Add(this, new PlaneMesh { Size = new Vector2(900, 900) }, _groundMat, Vector3.Zero, shadows: false);
        // Gravel bed under the track
        Art.Add(this, Art.BoxMesh(new Vector3(900, 0.25f, 4.2f)), Art.Tex("street", new Color(0.7f, 0.6f, 0.52f), 0.4f), new Vector3(0, 0.12f, 0), shadows: false);
    }

    private void BuildTrack()
    {
        var iron = new Color(0.35f, 0.33f, 0.32f);
        Art.Box(this, new Vector3(900, 0.14f, 0.1f), iron, new Vector3(0, 0.38f, 0.75f), null, false);
        Art.Box(this, new Vector3(900, 0.14f, 0.1f), iron, new Vector3(0, 0.38f, -0.75f), null, false);
        var mesh = Art.BoxMesh(new Vector3(0.26f, 0.12f, 2.4f));
        var mat = Art.Tex("darkwood", new Color(0.55f, 0.45f, 0.38f), 1f);
        for (float x = -90f; x < 90f; x += SleeperGap)
        {
            var s = new Node3D { Position = new Vector3(x, 0.27f, 0) };
            AddChild(s);
            Art.Add(s, mesh, mat, Vector3.Zero, shadows: false);
            _sleepers.Add(s);
        }
    }

    private void AddProp(bool near)
    {
        var n = new Node3D();
        AddChild(n);
        float side = _rng.Randf() < 0.75f ? -1f : 1f; // mostly behind the train (the camera sits on +Z)
        float z = near ? side * _rng.RandfRange(side < 0 ? 6f : 16f, 60f) : side * _rng.RandfRange(60f, 160f);
        n.Position = new Vector3(_rng.RandfRange(-Span / 2, Span / 2), 0, z);
        n.RotationDegrees = new Vector3(0, _rng.RandfRange(0, 360), 0);
        float roll = _rng.Randf();
        if (roll < 0.4f) Cactus(n);
        else if (roll < 0.75f) Rock(n);
        else if (roll < 0.9f) Brush(n);
        else Skull(n);
        _props.Add((n, 1f));
    }

    private void Cactus(Node3D n)
    {
        float h = _rng.RandfRange(1.6f, 3.6f);
        Art.Cyl(n, 0.22f, 0.26f, h, Art.Cactus, new Vector3(0, h / 2, 0));
        if (_rng.Randf() < 0.8f)
        {
            Art.Cyl(n, 0.14f, 0.14f, 0.7f, Art.Cactus, new Vector3(0.38f, h * 0.55f, 0), new Vector3(0, 0, -90));
            Art.Cyl(n, 0.14f, 0.14f, 0.8f, Art.Cactus, new Vector3(0.7f, h * 0.55f + 0.35f, 0));
        }
        if (_rng.Randf() < 0.5f)
        {
            Art.Cyl(n, 0.13f, 0.13f, 0.5f, Art.Cactus, new Vector3(-0.3f, h * 0.4f, 0), new Vector3(0, 0, 90));
            Art.Cyl(n, 0.13f, 0.13f, 0.6f, Art.Cactus, new Vector3(-0.55f, h * 0.4f + 0.25f, 0));
        }
    }

    private void Rock(Node3D n)
    {
        float s = _rng.RandfRange(0.5f, 2.2f);
        Art.Sphere(n, s, Art.Rock, new Vector3(0, s * 0.3f, 0), new Vector3(1.3f, 0.6f, 1f));
        if (_rng.Randf() < 0.5f) Art.Sphere(n, s * 0.5f, Art.Rock.Darkened(0.15f), new Vector3(s * 0.9f, s * 0.15f, 0.3f), new Vector3(1.2f, 0.7f, 1f));
    }

    private void Brush(Node3D n)
    {
        var c = new Color(0.45f, 0.42f, 0.25f);
        for (int i = 0; i < 4; i++)
            Art.Sphere(n, _rng.RandfRange(0.3f, 0.55f), c, new Vector3(_rng.RandfRange(-0.4f, 0.4f), 0.25f, _rng.RandfRange(-0.4f, 0.4f)), null, false);
    }

    private void Skull(Node3D n)
    {
        var bone = new Color(0.9f, 0.86f, 0.76f);
        Art.Box(n, new Vector3(0.4f, 0.3f, 0.55f), bone, new Vector3(0, 0.15f, 0));
        Art.Cyl(n, 0.04f, 0.07f, 0.6f, bone, new Vector3(0.35f, 0.35f, -0.1f), new Vector3(0, 0, -60));
        Art.Cyl(n, 0.04f, 0.07f, 0.6f, bone, new Vector3(-0.35f, 0.35f, -0.1f), new Vector3(0, 0, 60));
    }

    private void AddPole(float x)
    {
        var n = new Node3D { Position = new Vector3(x, 0, -5.5f) };
        AddChild(n);
        Art.Cyl(n, 0.1f, 0.13f, 6.5f, Art.WoodDark, new Vector3(0, 3.25f, 0));
        Art.Box(n, new Vector3(0.12f, 0.12f, 1.6f), Art.WoodDark, new Vector3(0, 6.0f, 0));
        Art.Box(n, new Vector3(0.08f, 0.08f, 32f), Art.Black, new Vector3(-16f, 5.85f, 0.6f), new Vector3(0, 90, 0), false); // wire
        _props.Add((n, 1f));
    }

    private void AddMesa(int i)
    {
        var n = new Node3D();
        AddChild(n);
        float w = _rng.RandfRange(30f, 80f), h = _rng.RandfRange(18f, 50f), d = _rng.RandfRange(20f, 40f);
        n.Position = new Vector3(-Span / 2 + i * Span / 14f + _rng.RandfRange(-8f, 8f), 0, -_rng.RandfRange(260f, 380f));
        var rock = new Color(0.72f, 0.42f, 0.28f).Lerp(new Color(0.55f, 0.35f, 0.3f), _rng.Randf());
        Art.Box(n, new Vector3(w, h, d), rock, new Vector3(0, h / 2, 0), null, false);
        Art.Box(n, new Vector3(w * 1.15f, h * 0.25f, d * 1.1f), rock.Darkened(0.12f), new Vector3(0, h * 0.12f, 0), null, false);
        Art.Box(n, new Vector3(w * 0.8f, 2f, d * 0.85f), rock.Lightened(0.1f), new Vector3(0, h + 1f, 0), null, false);
        _props.Add((n, 0.06f)); // far away: barely moves
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        Speed = Mathf.MoveToward(Speed, TargetSpeed, dt * 6f);
        float dx = Speed * dt;

        _groundOffset += dx * 0.2f; // texture repeats per metre (see BuildGround)
        _groundMat.Uv1Offset = new Vector3(_groundOffset % 1000f, 0, 0);

        foreach (var s in _sleepers)
        {
            var p = s.Position;
            p.X -= dx;
            if (p.X < -90f) p.X += 180f;
            s.Position = p;
        }
        foreach (var (node, parallax) in _props)
        {
            var p = node.Position;
            p.X -= dx * parallax;
            if (p.X < TrainMid - Span / 2) p.X += Span;
            node.Position = p;
        }
    }
}
