using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Builds the play space: a desert frontier town at night with a graveyard the dead crawl out of.
/// Everything is procedural placeholder geometry so the game runs with zero imported assets.
/// </summary>
public partial class Arena : Node3D
{
    public const float HalfSize = 90f;

    /// <summary>Circular obstacles (XZ position, radius) that zombies are pushed out of.</summary>
    public readonly List<(Vector2 Pos, float Radius)> Obstacles = new();

    private DirectionalLight3D _sun;
    private Godot.Environment _env;
    private ProceduralSkyMaterial _sky;
    private readonly RandomNumberGenerator _rng = new() { Seed = 1873 };

    // Night -> dawn colours, blended by SetTimeOfDay(0..1).
    private static readonly Color NightSun = new(0.55f, 0.62f, 0.95f);
    private static readonly Color DawnSun = new(1.00f, 0.72f, 0.45f);
    private static readonly Color NightTop = new(0.05f, 0.04f, 0.12f);
    private static readonly Color DawnTop = new(0.32f, 0.42f, 0.70f);
    private static readonly Color NightHorizon = new(0.42f, 0.20f, 0.18f);
    private static readonly Color DawnHorizon = new(1.00f, 0.62f, 0.38f);

    public override void _Ready()
    {
        BuildEnvironment();
        BuildGround();
        BuildBorder();
        BuildTown();
        BuildGraveyard(new Vector3(-45, 0, -40));
        BuildGraveyard(new Vector3(50, 0, 45));
        ScatterProps();
        SetTimeOfDay(0f);
    }

    private void BuildEnvironment()
    {
        _sky = new ProceduralSkyMaterial
        {
            GroundBottomColor = new Color(0.12f, 0.08f, 0.06f),
            GroundHorizonColor = NightHorizon,
        };
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = 0.9f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            GlowEnabled = true,
            FogEnabled = true,
            FogDensity = 0.012f,
        };
        AddChild(new WorldEnvironment { Environment = _env });

        _sun = new DirectionalLight3D
        {
            ShadowEnabled = true,
            DirectionalShadowMaxDistance = 70f,
            RotationDegrees = new Vector3(-40, 35, 0),
        };
        AddChild(_sun);
    }

    /// <summary>0 = midnight-ish, 1 = sunrise. Called by Main as the run progresses.</summary>
    public void SetTimeOfDay(float t)
    {
        t = Mathf.Clamp(t, 0f, 1f);
        float eased = t * t; // stays dark for most of the night, brightens toward the end
        _sun.LightColor = NightSun.Lerp(DawnSun, eased);
        _sun.LightEnergy = Mathf.Lerp(0.45f, 1.3f, eased);
        _sun.RotationDegrees = new Vector3(Mathf.Lerp(-55f, -12f, eased), 35f, 0f);
        _sky.SkyTopColor = NightTop.Lerp(DawnTop, eased);
        _sky.SkyHorizonColor = NightHorizon.Lerp(DawnHorizon, eased);
        _sky.GroundHorizonColor = _sky.SkyHorizonColor;
        _env.FogLightColor = _sky.SkyHorizonColor.Darkened(0.3f);
        _env.AmbientLightEnergy = Mathf.Lerp(0.7f, 1.0f, eased);
    }

    private void BuildGround()
    {
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(HalfSize * 4, 1, HalfSize * 4) },
            Position = new Vector3(0, -0.5f, 0),
        });
        AddChild(body);

        Art.Add(this, new PlaneMesh { Size = new Vector2(HalfSize * 4, HalfSize * 4) }, Art.Mat(Art.Sand), Vector3.Zero, shadows: false);

        // Darker dirt patches for visual variety
        for (int i = 0; i < 40; i++)
        {
            var pos = new Vector3(_rng.RandfRange(-HalfSize, HalfSize), 0.015f, _rng.RandfRange(-HalfSize, HalfSize));
            float s = _rng.RandfRange(3f, 9f);
            Art.Add(this, Art.CylMesh(1f, 1f, 0.01f, 16), Art.Mat(Art.SandDark), pos, null, new Vector3(s, 1, s * _rng.RandfRange(0.5f, 1f)), false);
        }

        // Main street
        Art.Add(this, Art.BoxMesh(new Vector3(8, 0.02f, 70)), Art.Mat(Art.SandDark.Darkened(0.1f)), new Vector3(0, 0.01f, 0), shadows: false);
    }

    private void BuildBorder()
    {
        // Invisible walls
        float h = HalfSize;
        AddWall(new Vector3(0, 5, -h - 0.5f), new Vector3(h * 2 + 2, 10, 1));
        AddWall(new Vector3(0, 5, h + 0.5f), new Vector3(h * 2 + 2, 10, 1));
        AddWall(new Vector3(-h - 0.5f, 5, 0), new Vector3(1, 10, h * 2 + 2));
        AddWall(new Vector3(h + 0.5f, 5, 0), new Vector3(1, 10, h * 2 + 2));

        // Fence posts and rails so the edge reads visually
        for (float x = -h; x <= h; x += 6f)
        {
            FencePost(new Vector3(x, 0, -h)); FencePost(new Vector3(x, 0, h));
            FencePost(new Vector3(-h, 0, x)); FencePost(new Vector3(h, 0, x));
        }
        foreach (float y in new[] { 0.6f, 1.1f })
        {
            Art.Box(this, new Vector3(h * 2, 0.1f, 0.08f), Art.WoodDark, new Vector3(0, y, -h));
            Art.Box(this, new Vector3(h * 2, 0.1f, 0.08f), Art.WoodDark, new Vector3(0, y, h));
            Art.Box(this, new Vector3(0.08f, 0.1f, h * 2), Art.WoodDark, new Vector3(-h, y, 0));
            Art.Box(this, new Vector3(0.08f, 0.1f, h * 2), Art.WoodDark, new Vector3(h, y, 0));
        }
    }

    private void FencePost(Vector3 p) => Art.Box(this, new Vector3(0.18f, 1.5f, 0.18f), Art.WoodDark, p + new Vector3(0, 0.75f, 0));

    private void AddWall(Vector3 pos, Vector3 size)
    {
        var wall = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0, Position = pos };
        wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        AddChild(wall);
    }

    /// <summary>Adds a solid box the player collides with and zombies walk around.</summary>
    private Node3D Solid(Vector3 pos, Vector3 size, float yawDeg = 0f)
    {
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0, Position = pos, RotationDegrees = new Vector3(0, yawDeg, 0) };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = new Vector3(0, size.Y / 2, 0) });
        AddChild(body);
        Obstacles.Add((new Vector2(pos.X, pos.Z), Mathf.Max(size.X, size.Z) * 0.5f));
        return body;
    }

    private void BuildTown()
    {
        // Two rows of storefronts along the main street
        string[] signs = { "SALOON", "BANK", "GENERAL", "SHERIFF", "UNDERTAKER", "HOTEL" };
        for (int i = 0; i < 3; i++)
        {
            float z = -22 + i * 22;
            Building(new Vector3(-10, 0, z), 90, signs[i * 2]);
            Building(new Vector3(10, 0, z), -90, signs[i * 2 + 1]);
        }
        WaterTower(new Vector3(18, 0, -34));
        // Hitching rails and barrels
        for (int i = 0; i < 6; i++)
        {
            Barrel(new Vector3(i % 2 == 0 ? -5.5f : 5.5f, 0, -28 + i * 11));
        }
    }

    private void Building(Vector3 pos, float yaw, string sign)
    {
        var size = new Vector3(9, 5, 7);
        var b = Solid(pos, size, yaw);
        Art.Box(b, size, Art.Wood, new Vector3(0, size.Y / 2, 0));
        // False front
        Art.Box(b, new Vector3(9.4f, 2.2f, 0.3f), Art.WoodDark, new Vector3(0, size.Y + 1.0f, size.Z / 2));
        // Roof
        Art.Box(b, new Vector3(9.4f, 0.3f, 7.4f), Art.WoodDark, new Vector3(0, size.Y + 0.15f, 0));
        // Porch roof + posts
        Art.Box(b, new Vector3(9f, 0.15f, 2.2f), Art.WoodDark, new Vector3(0, 3.2f, size.Z / 2 + 1.1f));
        Art.Box(b, new Vector3(0.2f, 3.2f, 0.2f), Art.WoodDark, new Vector3(-4.3f, 1.6f, size.Z / 2 + 2.1f));
        Art.Box(b, new Vector3(0.2f, 3.2f, 0.2f), Art.WoodDark, new Vector3(4.3f, 1.6f, size.Z / 2 + 2.1f));
        // Door + windows with warm lamplight
        Art.Box(b, new Vector3(1.4f, 2.4f, 0.1f), Art.Black, new Vector3(0, 1.2f, size.Z / 2 + 0.05f));
        Art.Add(b, Art.BoxMesh(new Vector3(1.4f, 1.0f, 0.1f)), Art.Mat(new Color(1f, 0.65f, 0.3f), true, 1.5f), new Vector3(-2.8f, 2.0f, size.Z / 2 + 0.05f), shadows: false);
        Art.Add(b, Art.BoxMesh(new Vector3(1.4f, 1.0f, 0.1f)), Art.Mat(new Color(1f, 0.65f, 0.3f), true, 1.5f), new Vector3(2.8f, 2.0f, size.Z / 2 + 0.05f), shadows: false);
        b.AddChild(new OmniLight3D { Position = new Vector3(0, 2.5f, size.Z / 2 + 1.5f), LightColor = new Color(1f, 0.6f, 0.3f), LightEnergy = 1.2f, OmniRange = 7f });

        b.AddChild(new Label3D
        {
            Text = sign,
            FontSize = 96,
            OutlineSize = 12,
            Modulate = new Color(0.95f, 0.85f, 0.6f),
            OutlineModulate = Art.Black,
            Position = new Vector3(0, size.Y + 1.0f, size.Z / 2 + 0.2f),
            PixelSize = 0.01f,
        });
    }

    private void WaterTower(Vector3 pos)
    {
        var t = Solid(pos, new Vector3(4, 9, 4));
        foreach (var (x, z) in new[] { (-1.6f, -1.6f), (1.6f, -1.6f), (-1.6f, 1.6f), (1.6f, 1.6f) })
            Art.Box(t, new Vector3(0.3f, 7, 0.3f), Art.WoodDark, new Vector3(x, 3.5f, z));
        Art.Cyl(t, 2.4f, 2.4f, 3.5f, Art.Wood, new Vector3(0, 8.7f, 0));
        Art.Cyl(t, 0.2f, 2.7f, 1.4f, Art.WoodDark, new Vector3(0, 11.1f, 0));
    }

    private void Barrel(Vector3 pos)
    {
        var b = Solid(pos, new Vector3(1, 1.2f, 1));
        Art.Cyl(b, 0.45f, 0.45f, 1.2f, Art.Wood, new Vector3(0, 0.6f, 0));
    }

    private readonly List<Vector3> _graveyards = new();

    private void BuildGraveyard(Vector3 center)
    {
        _graveyards.Add(center);
        for (int x = -3; x <= 3; x++)
        for (int z = -2; z <= 2; z++)
        {
            if (_rng.Randf() < 0.25f) continue;
            var p = center + new Vector3(x * 3.2f + _rng.RandfRange(-0.4f, 0.4f), 0, z * 3.5f + _rng.RandfRange(-0.4f, 0.4f));
            // Solid: blocks the player and bullets; zombies walk around it.
            var grave = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0, Position = p, RotationDegrees = new Vector3(_rng.RandfRange(-8, 8), _rng.RandfRange(-15, 15), _rng.RandfRange(-8, 8)) };
            grave.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.9f, 1.4f, 0.3f) }, Position = new Vector3(0, 0.7f, 0) });
            AddChild(grave);
            Obstacles.Add((new Vector2(p.X, p.Z), 0.5f));
            if (_rng.Randf() < 0.5f)
            {
                Art.Box(grave, new Vector3(0.9f, 1.2f, 0.25f), Art.Stone, new Vector3(0, 0.6f, 0));
            }
            else
            {
                Art.Box(grave, new Vector3(0.15f, 1.4f, 0.15f), Art.WoodDark, new Vector3(0, 0.7f, 0));
                Art.Box(grave, new Vector3(0.8f, 0.15f, 0.15f), Art.WoodDark, new Vector3(0, 1.05f, 0));
            }
            // Disturbed dirt mound
            Art.Add(this, Art.SphereMesh(1f, 10), Art.Mat(Art.SandDark.Darkened(0.25f)), p + new Vector3(0, 0, 1.0f), null, new Vector3(0.6f, 0.15f, 1.0f));
        }
        // Eerie green glow over the graveyard
        AddChild(new OmniLight3D { Position = center + new Vector3(0, 3, 0), LightColor = new Color(0.4f, 1f, 0.5f), LightEnergy = 1.5f, OmniRange = 16f });
    }

    private void ScatterProps()
    {
        int placed = 0, attempts = 0;
        while (placed < 90 && attempts++ < 2000)
        {
            var p = new Vector3(_rng.RandfRange(-HalfSize + 4, HalfSize - 4), 0, _rng.RandfRange(-HalfSize + 4, HalfSize - 4));
            if (Mathf.Abs(p.X) < 18 && Mathf.Abs(p.Z) < 40) continue; // keep town clear
            bool nearGraveyard = false;
            foreach (var g in _graveyards) if (g.DistanceTo(p) < 16f) nearGraveyard = true;
            if (nearGraveyard) continue;
            if (!IsClear(new Vector2(p.X, p.Z), 4f)) continue;
            float roll = _rng.Randf();
            if (roll < 0.5f) Saguaro(p);
            else if (roll < 0.8f) RockPile(p);
            else DeadTree(p);
            placed++;
        }
    }

    public bool IsClear(Vector2 p, float radius)
    {
        foreach (var (pos, r) in Obstacles)
            if (pos.DistanceTo(p) < r + radius) return false;
        return true;
    }

    private void Saguaro(Vector3 pos)
    {
        float h = _rng.RandfRange(2.5f, 4.5f);
        var c = Solid(pos, new Vector3(0.9f, h, 0.9f), _rng.RandfRange(0, 360));
        Art.Cyl(c, 0.35f, 0.4f, h, Art.Cactus, new Vector3(0, h / 2, 0));
        Art.Sphere(c, 0.35f, Art.Cactus, new Vector3(0, h, 0));
        if (_rng.Randf() < 0.8f)
        {
            float ay = h * 0.45f;
            Art.Cyl(c, 0.22f, 0.22f, 0.9f, Art.Cactus, new Vector3(0.6f, ay, 0), new Vector3(0, 0, 90));
            Art.Cyl(c, 0.22f, 0.22f, 1.2f, Art.Cactus, new Vector3(1.05f, ay + 0.6f, 0));
            Art.Sphere(c, 0.22f, Art.Cactus, new Vector3(1.05f, ay + 1.2f, 0));
        }
        if (_rng.Randf() < 0.5f)
        {
            float ay = h * 0.6f;
            Art.Cyl(c, 0.2f, 0.2f, 0.7f, Art.Cactus, new Vector3(-0.5f, ay, 0), new Vector3(0, 0, 90));
            Art.Cyl(c, 0.2f, 0.2f, 0.9f, Art.Cactus, new Vector3(-0.85f, ay + 0.45f, 0));
            Art.Sphere(c, 0.2f, Art.Cactus, new Vector3(-0.85f, ay + 0.9f, 0));
        }
    }

    private void RockPile(Vector3 pos)
    {
        float s = _rng.RandfRange(1.2f, 3f);
        var r = Solid(pos, new Vector3(s * 1.6f, s * 0.8f, s * 1.6f), _rng.RandfRange(0, 360));
        Art.Add(r, Art.SphereMesh(1f, 8), Art.Mat(Art.Rock), new Vector3(0, s * 0.3f, 0), null, new Vector3(s, s * 0.6f, s * 0.8f));
        Art.Add(r, Art.SphereMesh(1f, 8), Art.Mat(Art.Rock.Darkened(0.15f)), new Vector3(s * 0.6f, s * 0.2f, s * 0.3f), null, new Vector3(s * 0.6f, s * 0.45f, s * 0.6f));
    }

    private void DeadTree(Vector3 pos)
    {
        var t = Solid(pos, new Vector3(0.8f, 4, 0.8f), _rng.RandfRange(0, 360));
        Art.Cyl(t, 0.15f, 0.3f, 3.5f, Art.WoodDark, new Vector3(0, 1.75f, 0));
        Art.Cyl(t, 0.06f, 0.12f, 1.6f, Art.WoodDark, new Vector3(0.5f, 2.8f, 0), new Vector3(0, 0, -45));
        Art.Cyl(t, 0.05f, 0.1f, 1.3f, Art.WoodDark, new Vector3(-0.4f, 3.0f, 0.2f), new Vector3(20, 0, 40));
    }

    /// <summary>Push a point (zombie) out of any obstacle it overlaps.</summary>
    public Vector3 ResolveObstacles(Vector3 p, float radius)
    {
        var flat = new Vector2(p.X, p.Z);
        foreach (var (pos, r) in Obstacles)
        {
            var d = flat - pos;
            float min = r + radius;
            float lenSq = d.LengthSquared();
            if (lenSq < min * min && lenSq > 0.0001f)
            {
                flat = pos + d / Mathf.Sqrt(lenSq) * min;
            }
        }
        float lim = HalfSize - 1f;
        return new Vector3(Mathf.Clamp(flat.X, -lim, lim), p.Y, Mathf.Clamp(flat.Y, -lim, lim));
    }
}
