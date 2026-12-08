using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// An enterable frontier building: four walls with a door gap in the front (+Z), a wooden floor,
/// a tin roof, a false front with a painted sign, a porch, and a furnished interior.
/// Walls fade and the roof hides when the building blocks the camera's view of the player, or
/// when the player is inside. Walls block the player, bullets and zombies (which path in through the door).
/// </summary>
public partial class Building : Node3D
{
    public enum Kind { Saloon, Bank, GeneralStore, Sheriff, Undertaker, Hotel }

    public Kind Type;
    public float Width = 9f, Depth = 7f, Height = 4.6f;
    public const float DoorWidth = 3f, DoorHeight = 2.9f, Wall = 0.25f;
    public string Sign;

    private Arena _arena;
    private readonly List<MeshInstance3D> _walls = new();
    private readonly Dictionary<MeshInstance3D, Material> _wallMats = new();
    private readonly List<Node3D> _roofs = new();
    private bool _faded;
    private Node3D _batwingL, _batwingR;
    private float _batwingAngle;

    public static readonly Color WarmLight = new(1f, 0.65f, 0.32f);

    public void Init(Arena arena, Kind kind, string sign, float width, float depth, float height)
    {
        _arena = arena;
        Type = kind;
        Sign = sign;
        Width = width;
        Depth = depth;
        Height = height;
    }

    public override void _Ready()
    {
        BuildShell();
        switch (Type)
        {
            case Kind.Saloon: FurnishSaloon(); break;
            case Kind.Bank: FurnishBank(); break;
            case Kind.GeneralStore: FurnishStore(); break;
            case Kind.Sheriff: FurnishSheriff(); break;
            case Kind.Undertaker: FurnishUndertaker(); break;
            case Kind.Hotel: FurnishHotel(); break;
        }
    }

    // ------------------------------------------------------------------ Shell
    private void BuildShell()
    {
        float w = Width, d = Depth, h = Height;
        float side = (w - DoorWidth) / 2f;

        AddWall(new Vector3(0, h / 2, -d / 2), new Vector3(w, h, Wall));                              // back
        AddWall(new Vector3(-w / 2, h / 2, 0), new Vector3(Wall, h, d));                              // left
        AddWall(new Vector3(w / 2, h / 2, 0), new Vector3(Wall, h, d));                               // right
        AddWall(new Vector3(-w / 2 + side / 2, h / 2, d / 2), new Vector3(side, h, Wall));            // front left
        AddWall(new Vector3(w / 2 - side / 2, h / 2, d / 2), new Vector3(side, h, Wall));             // front right
        AddWall(new Vector3(0, DoorHeight + (h - DoorHeight) / 2, d / 2), new Vector3(DoorWidth, h - DoorHeight, Wall), obstacle: false); // lintel
        AddWall(new Vector3(0, h + 1.1f, d / 2), new Vector3(w + 0.4f, 2.2f, Wall), obstacle: false, collide: false); // false front

        // Floor + boardwalk (visual only; flush with the ground)
        Art.Add(this, Art.BoxMesh(new Vector3(w - Wall, 0.04f, d - Wall)), Art.Tex("floor", new Color(0.9f, 0.8f, 0.7f), 0.6f), new Vector3(0, 0.02f, 0), shadows: false);
        Art.Add(this, Art.BoxMesh(new Vector3(w, 0.06f, 2.2f)), Art.Tex("darkwood", Colors.White, 0.6f), new Vector3(0, 0.03f, d / 2 + 1.1f), shadows: false);

        // Roof, porch roof, posts
        var roof = Art.Add(this, Art.BoxMesh(new Vector3(w + 0.5f, 0.2f, d + 0.5f)), Art.Tex("tin", new Color(0.7f, 0.65f, 0.6f), 0.4f), new Vector3(0, h + 0.1f, 0));
        _roofs.Add(roof);
        var porch = new Node3D();
        AddChild(porch);
        Art.Add(porch, Art.BoxMesh(new Vector3(w, 0.15f, 2.3f)), Art.Tex("darkwood", Colors.White, 0.6f), new Vector3(0, 3.25f, d / 2 + 1.15f));
        _roofs.Add(porch);
        foreach (float x in new[] { -w / 2 + 0.3f, w / 2 - 0.3f })
            Art.Add(this, Art.BoxMesh(new Vector3(0.2f, 3.25f, 0.2f)), Art.Tex("darkwood", Colors.White, 0.6f), new Vector3(x, 1.62f, d / 2 + 2.15f));

        // Lit windows on the front and sides
        var glow = Art.Mat(new Color(1f, 0.65f, 0.3f), true, 1.4f);
        foreach (float x in new[] { -(DoorWidth / 2 + side / 2), DoorWidth / 2 + side / 2 })
            Art.Add(this, Art.BoxMesh(new Vector3(Mathf.Min(1.4f, side - 0.6f), 1.0f, Wall + 0.06f)), glow, new Vector3(x, 1.9f, d / 2), shadows: false);
        foreach (float x in new[] { -w / 2, w / 2 })
            Art.Add(this, Art.BoxMesh(new Vector3(Wall + 0.06f, 1.0f, 1.4f)), glow, new Vector3(x, 1.9f, 0), shadows: false);

        // Painted sign on the false front
        AddChild(new Label3D
        {
            Text = Sign,
            FontSize = 96,
            OutlineSize = 12,
            Modulate = new Color(0.95f, 0.85f, 0.6f),
            OutlineModulate = Art.Black,
            Position = new Vector3(0, h + 1.1f, d / 2 + Wall / 2 + 0.03f),
            PixelSize = 0.01f,
        });

        // Warm interior + porch lights
        AddChild(new OmniLight3D { Position = new Vector3(0, h - 0.7f, 0), LightColor = WarmLight, LightEnergy = 1.6f, OmniRange = Mathf.Max(w, d) });
        AddChild(new OmniLight3D { Position = new Vector3(0, 2.8f, d / 2 + 1.4f), LightColor = WarmLight, LightEnergy = 1.0f, OmniRange = 6f });
    }

    private void AddWall(Vector3 pos, Vector3 size, bool obstacle = true, bool collide = true)
    {
        var mesh = Art.Add(this, Art.BoxMesh(size), Art.Tex("siding", new Color(0.95f, 0.85f, 0.75f), 0.45f), pos);
        _walls.Add(mesh);
        _wallMats[mesh] = mesh.MaterialOverride;
        if (collide)
        {
            var body = new StaticBody3D { CollisionLayer = Layers.Buildings, CollisionMask = 0, Position = pos };
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
            AddChild(body);
            if (obstacle) _arena?.Map.AddBox(body.GlobalTransform, size);
        }
    }

    /// <summary>Solid furniture: blocks the player, bullets and zombies.</summary>
    private MeshInstance3D Solid(Vector3 pos, Vector3 size, Material mat)
    {
        var mesh = Art.Add(this, Art.BoxMesh(size), mat, pos);
        var body = new StaticBody3D { CollisionLayer = Layers.Buildings, CollisionMask = 0, Position = pos };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        AddChild(body);
        _arena?.Map.AddBox(body.GlobalTransform, size);
        return mesh;
    }

    private Material Wood => Art.Tex("darkwood", Colors.White, 0.8f);
    private Material Floorboards => Art.Tex("floor", Colors.White, 0.8f);
    private Material Steel => Art.Tex("metal", new Color(0.45f, 0.45f, 0.5f), 1f);

    private void Table(Vector3 pos, float radius, Color top)
    {
        Art.Add(this, Art.CylMesh(radius, radius, 0.08f, 16), Art.Mat(top), pos + new Vector3(0, 0.8f, 0));
        Art.Add(this, Art.CylMesh(0.06f, 0.1f, 0.8f), Wood, pos + new Vector3(0, 0.4f, 0));
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.Pi / 2 + 0.4f;
            var c = pos + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (radius + 0.35f);
            Art.Add(this, Art.BoxMesh(new Vector3(0.4f, 0.06f, 0.4f)), Wood, c + new Vector3(0, 0.45f, 0));
            Art.Add(this, Art.BoxMesh(new Vector3(0.4f, 0.5f, 0.06f)), Wood, c + new Vector3(0, 0.7f, 0) + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.2f,
                new Vector3(0, -Mathf.RadToDeg(a) + 90, 0));
        }
    }

    private void Bottles(Vector3 start, int count, float spacing)
    {
        Color[] colors = { new(0.5f, 0.3f, 0.1f), new(0.2f, 0.45f, 0.2f), new(0.6f, 0.55f, 0.4f), new(0.35f, 0.15f, 0.1f) };
        for (int i = 0; i < count; i++)
            Art.Add(this, Art.CylMesh(0.05f, 0.06f, 0.3f), Art.Mat(colors[i % colors.Length], true, 0.5f), start + new Vector3(0, 0, i * spacing), shadows: false);
    }

    // ------------------------------------------------------------------ Interiors
    private void FurnishSaloon()
    {
        float w = Width, d = Depth;
        // Long bar along the left wall, back shelves full of bottles, a mirror
        Solid(new Vector3(-w / 2 + 2.0f, 0.55f, -0.8f), new Vector3(0.9f, 1.1f, d * 0.55f), Wood);
        Art.Add(this, Art.BoxMesh(new Vector3(1.1f, 0.08f, d * 0.55f + 0.2f)), Art.Tex("floor", new Color(0.7f, 0.5f, 0.35f), 0.8f), new Vector3(-w / 2 + 2.0f, 1.12f, -0.8f));
        for (int s = 0; s < 3; s++)
        {
            Art.Add(this, Art.BoxMesh(new Vector3(0.4f, 0.06f, d * 0.55f)), Wood, new Vector3(-w / 2 + 0.4f, 1.2f + s * 0.55f, -0.8f));
            Bottles(new Vector3(-w / 2 + 0.4f, 1.4f + s * 0.55f, -0.8f - d * 0.25f), 14, d * 0.5f / 14f);
        }
        Art.Add(this, Art.BoxMesh(new Vector3(0.04f, 1.2f, 2.4f)), Art.Mat(new Color(0.75f, 0.8f, 0.85f), true, 0.3f), new Vector3(-w / 2 + 0.16f, 3.3f, -0.8f));
        // Tables and a poker table
        Table(new Vector3(1.5f, 0, -2.0f), 0.6f, new Color(0.35f, 0.2f, 0.1f));
        Table(new Vector3(3.3f, 0, 0.6f), 0.6f, new Color(0.35f, 0.2f, 0.1f));
        Table(new Vector3(0.6f, 0, 1.7f), 0.75f, new Color(0.1f, 0.35f, 0.15f));
        // Upright piano against the back wall
        Solid(new Vector3(w / 2 - 2.0f, 0.7f, -d / 2 + 0.55f), new Vector3(1.9f, 1.4f, 0.7f), Art.Mat(new Color(0.12f, 0.06f, 0.04f)));
        Art.Box(this, new Vector3(1.7f, 0.06f, 0.25f), new Color(0.95f, 0.93f, 0.85f), new Vector3(w / 2 - 2.0f, 0.95f, -d / 2 + 0.95f));
        // Chandelier
        Art.Add(this, Art.CylMesh(0.6f, 0.6f, 0.08f, 16), Wood, new Vector3(0.5f, Height - 1.0f, -0.5f));
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.Tau / 6;
            Art.Glow(this, 0.07f, new Color(1f, 0.8f, 0.45f), new Vector3(0.5f + Mathf.Cos(a) * 0.55f, Height - 0.9f, -0.5f + Mathf.Sin(a) * 0.55f), 4f);
        }
        AddChild(new OmniLight3D { Position = new Vector3(0.5f, Height - 1.2f, -0.5f), LightColor = WarmLight, LightEnergy = 2.2f, OmniRange = 9f });

        // Swinging batwing doors
        _batwingL = new Node3D { Position = new Vector3(-DoorWidth / 2, 0, d / 2) };
        _batwingR = new Node3D { Position = new Vector3(DoorWidth / 2, 0, d / 2) };
        AddChild(_batwingL);
        AddChild(_batwingR);
        var doorMat = Art.Tex("darkwood", new Color(0.9f, 0.75f, 0.6f), 1f);
        Art.Add(_batwingL, Art.BoxMesh(new Vector3(DoorWidth / 2 - 0.08f, 1.1f, 0.06f)), doorMat, new Vector3(DoorWidth / 4, 1.35f, 0));
        Art.Add(_batwingR, Art.BoxMesh(new Vector3(DoorWidth / 2 - 0.08f, 1.1f, 0.06f)), doorMat, new Vector3(-DoorWidth / 4, 1.35f, 0));
    }

    private void FurnishBank()
    {
        float w = Width, d = Depth;
        // Teller counter across the room with bars, a gap on the right to walk through
        Solid(new Vector3(-1.0f, 0.55f, 0.6f), new Vector3(w - 3.5f, 1.1f, 0.6f), Wood);
        for (float x = -w / 2 + 0.6f; x < w / 2 - 3.0f; x += 0.3f)
            Art.Add(this, Art.BoxMesh(new Vector3(0.04f, 1.2f, 0.04f)), Steel, new Vector3(x, 1.7f, 0.6f), shadows: false);
        // Vault in the back
        Solid(new Vector3(0, 1.3f, -d / 2 + 0.9f), new Vector3(3.2f, 2.6f, 1.4f), Steel);
        Art.Add(this, Art.CylMesh(0.8f, 0.8f, 0.12f, 24), Art.Tex("metal", new Color(0.6f, 0.55f, 0.4f), 1f), new Vector3(0, 1.3f, -d / 2 + 1.65f), new Vector3(90, 0, 0));
        // Money bags
        for (int i = 0; i < 4; i++)
            Art.Add(this, Art.SphereMesh(0.25f, 10), Art.Mat(new Color(0.6f, 0.5f, 0.3f)), new Vector3(-w / 2 + 0.8f + i * 0.5f, 0.25f, -d / 2 + 0.6f), null, new Vector3(1, 1.2f, 1));
    }

    private void FurnishStore()
    {
        float w = Width, d = Depth;
        // Shelves along both side walls, a counter, crates and sacks
        foreach (float x in new[] { -w / 2 + 0.45f, w / 2 - 0.45f })
        {
            Solid(new Vector3(x, 1.2f, -0.5f), new Vector3(0.6f, 2.4f, d - 2.5f), Wood);
            for (int s = 0; s < 3; s++)
                for (int i = 0; i < 6; i++)
                    Art.Box(this, new Vector3(0.3f, 0.3f, 0.3f), new Color(0.6f + (i % 3) * 0.1f, 0.4f, 0.25f + s * 0.1f), new Vector3(x, 0.5f + s * 0.75f + 0.2f, -d / 2 + 1.3f + i * 0.7f), null, false);
        }
        Solid(new Vector3(0, 0.55f, -d / 2 + 1.2f), new Vector3(3.5f, 1.1f, 0.7f), Wood);
        for (int i = 0; i < 3; i++)
        {
            Art.Add(this, Art.BoxMesh(Vector3.One * 0.7f), Wood, new Vector3(1.6f + (i % 2) * 0.3f, 0.35f + (i == 2 ? 0.7f : 0), 1.5f));
            Art.Add(this, Art.SphereMesh(0.35f, 10), Art.Mat(new Color(0.75f, 0.68f, 0.5f)), new Vector3(-1.8f + i * 0.5f, 0.3f, 1.8f), null, new Vector3(1, 0.8f, 0.8f));
        }
    }

    private void FurnishSheriff()
    {
        float w = Width, d = Depth;
        // Desk + chair, wanted posters, two jail cells at the back
        Solid(new Vector3(-1.5f, 0.45f, 0.8f), new Vector3(2.0f, 0.9f, 1.0f), Wood);
        Art.Add(this, Art.BoxMesh(new Vector3(0.5f, 0.06f, 0.5f)), Wood, new Vector3(-1.5f, 0.5f, -0.2f));
        for (int i = 0; i < 3; i++)
            Art.Box(this, new Vector3(0.5f, 0.7f, 0.02f), new Color(0.9f, 0.82f, 0.62f), new Vector3(-w / 2 + 1.2f + i * 0.8f, 2.0f, d / 2 - Wall / 2 - 0.02f), null, false);
        float cellZ = -d / 2 + 1.4f;
        Art.Add(this, Art.BoxMesh(new Vector3(0.06f, 2.6f, 2.8f)), Steel, new Vector3(0, 1.3f, -d / 2 + 1.4f));
        for (float x = -w / 2 + 0.3f; x < w / 2 - 0.2f; x += 0.25f)
        {
            if (Mathf.Abs(x - (-2.0f)) < 0.5f || Mathf.Abs(x - 2.0f) < 0.5f) continue; // open cell doors
            Art.Add(this, Art.BoxMesh(new Vector3(0.05f, 2.6f, 0.05f)), Steel, new Vector3(x, 1.3f, cellZ + 1.4f), shadows: false);
        }
        Art.Add(this, Art.BoxMesh(new Vector3(w - 0.4f, 0.08f, 0.08f)), Steel, new Vector3(0, 2.6f, cellZ + 1.4f));
        foreach (float x in new[] { -w / 4 - 0.5f, w / 4 + 0.5f })
            Art.Box(this, new Vector3(1.8f, 0.4f, 0.8f), new Color(0.4f, 0.35f, 0.3f), new Vector3(x, 0.2f, -d / 2 + 0.6f));
    }

    private void FurnishUndertaker()
    {
        float w = Width, d = Depth;
        // Coffins: some standing against the walls, some on trestles, candles
        for (int i = 0; i < 4; i++)
            Art.Add(this, Art.BoxMesh(new Vector3(0.7f, 2.0f, 0.35f)), Wood, new Vector3(-w / 2 + 1.0f + i * 1.0f, 1.0f, -d / 2 + 0.35f), new Vector3(-6, 0, 0));
        foreach (float x in new[] { -1.6f, 1.6f })
        {
            Solid(new Vector3(x, 0.75f, 0.3f), new Vector3(0.8f, 0.5f, 2.1f), Wood);
            Art.Add(this, Art.BoxMesh(new Vector3(0.1f, 0.5f, 0.1f)), Wood, new Vector3(x, 0.25f, -0.5f));
            Art.Add(this, Art.BoxMesh(new Vector3(0.1f, 0.5f, 0.1f)), Wood, new Vector3(x, 0.25f, 1.1f));
        }
        for (int i = 0; i < 5; i++)
        {
            var p = new Vector3(w / 2 - 0.5f, 1.0f, -d / 2 + 1f + i * 0.6f);
            Art.Box(this, new Vector3(0.08f, 0.25f, 0.08f), new Color(0.95f, 0.92f, 0.85f), p, null, false);
            Art.Glow(this, 0.04f, new Color(1f, 0.75f, 0.35f), p + new Vector3(0, 0.17f, 0), 5f);
        }
        Art.Add(this, Art.BoxMesh(new Vector3(0.5f, 1.0f, d - 2f)), Wood, new Vector3(w / 2 - 0.5f, 0.5f, -0.3f));
        AddChild(new OmniLight3D { Position = new Vector3(w / 2 - 1f, 1.6f, 0), LightColor = new Color(0.5f, 1f, 0.6f), LightEnergy = 1.2f, OmniRange = 5f });
    }

    private void FurnishHotel()
    {
        float w = Width, d = Depth;
        // Front desk with a bell and key board, a sofa, and a staircase up to a landing
        Solid(new Vector3(-w / 2 + 1.6f, 0.55f, 0.5f), new Vector3(0.8f, 1.1f, 2.6f), Wood);
        Art.Glow(this, 0.06f, new Color(1f, 0.85f, 0.4f), new Vector3(-w / 2 + 1.6f, 1.18f, 0.2f), 2f);
        Art.Add(this, Art.BoxMesh(new Vector3(0.06f, 0.8f, 1.6f)), Wood, new Vector3(-w / 2 + 0.16f, 1.9f, 0.5f));
        Art.Box(this, new Vector3(2.0f, 0.5f, 0.8f), new Color(0.45f, 0.12f, 0.12f), new Vector3(1.5f, 0.25f, 1.6f));
        Art.Box(this, new Vector3(2.0f, 0.6f, 0.2f), new Color(0.45f, 0.12f, 0.12f), new Vector3(1.5f, 0.6f, 2.0f));
        for (int i = 0; i < 8; i++)
            Solid(new Vector3(w / 2 - 0.8f, 0.15f + i * 0.3f, -d / 2 + 4.2f - i * 0.4f), new Vector3(1.2f, 0.3f, 0.4f), Floorboards);
    }

    // ------------------------------------------------------------------ Fading & doors
    /// <summary>Called every frame by Arena with the camera and player positions.</summary>
    public void UpdateView(Vector3 camera, Vector3 playerChest, float dt)
    {
        var inv = GlobalTransform.AffineInverse();
        var p = inv * playerChest;
        var c = inv * camera;
        bool inside = Mathf.Abs(p.X) < Width / 2 && Mathf.Abs(p.Z) < Depth / 2 && p.Y < Height;
        var min = new Vector3(-Width / 2 - 0.3f, 0f, -Depth / 2 - 0.3f);
        var max = new Vector3(Width / 2 + 0.3f, Height + 2.4f, Depth / 2 + 2.4f);
        bool fade = inside || SegmentHitsBox(c, p, min, max);
        if (fade != _faded) SetFaded(fade);

        if (_batwingL != null)
        {
            // Swing open toward whichever side the player is walking from
            var door = new Vector3(0, 1, Depth / 2);
            float dist = new Vector2(p.X - door.X, p.Z - door.Z).Length();
            float target = dist < 2.2f ? (p.Z > door.Z ? -75f : 75f) : 0f;
            _batwingAngle = Mathf.Lerp(_batwingAngle, target, 1f - Mathf.Exp(-(target == 0 ? 3f : 12f) * dt));
            float wobble = target == 0 ? Mathf.Sin(Time.GetTicksMsec() * 0.012f) * Mathf.Abs(_batwingAngle) * 0.15f : 0f;
            _batwingL.RotationDegrees = new Vector3(0, _batwingAngle + wobble, 0);
            _batwingR.RotationDegrees = new Vector3(0, -_batwingAngle - wobble, 0);
        }
    }

    private void SetFaded(bool faded)
    {
        _faded = faded;
        foreach (var w in _walls)
        {
            var baseMat = _wallMats[w];
            w.MaterialOverride = faded ? Art.Faded(baseMat) : baseMat;
            w.CastShadow = faded ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
        }
        foreach (var r in _roofs) r.Visible = !faded;
    }

    /// <summary>Slab test: does the segment a→b pass through the axis-aligned box?</summary>
    private static bool SegmentHitsBox(Vector3 a, Vector3 b, Vector3 min, Vector3 max)
    {
        var d = b - a;
        float t0 = 0f, t1 = 1f;
        for (int i = 0; i < 3; i++)
        {
            float da = d[i], aa = a[i];
            if (Mathf.Abs(da) < 1e-6f)
            {
                if (aa < min[i] || aa > max[i]) return false;
                continue;
            }
            float ta = (min[i] - aa) / da, tb = (max[i] - aa) / da;
            if (ta > tb) (ta, tb) = (tb, ta);
            t0 = Mathf.Max(t0, ta);
            t1 = Mathf.Min(t1, tb);
            if (t0 > t1) return false;
        }
        return true;
    }
}
