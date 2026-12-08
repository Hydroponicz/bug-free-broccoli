using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Builds the walkable, full-size train from the campaign's car levels: locomotive (with the cab
/// where the stoker works), coal tender, then every built car (bunk, armory, infirmary, saloon)
/// and a rear platform. The locomotive is at the front (+X); cars follow along -X.
/// Returns a <see cref="Layout"/> saying where each car is, where crew can stand and where the
/// usable things (gun rack, workbench...) are, plus the parts to hide for the cutaway view.
/// </summary>
public static class TrainInterior
{
    public const float Deck = 1.3f;        // floor height of the cars
    public const float HalfWidth = 1.75f;  // walls at z = +-HalfWidth
    public const float WallHeight = 2.8f;
    public const float CarLength = 10f, TenderLength = 7f, Gap = 1f;
    private const float CutHeight = 1.05f; // the camera-side wall is cut away above this (walking view)

    private static readonly Color Iron = new(0.16f, 0.16f, 0.18f);
    private static readonly Color Brass = new(0.85f, 0.65f, 0.25f);
    private static readonly Color EngineRed = new(0.5f, 0.12f, 0.1f);
    private static readonly Color Lamp = new(1f, 0.78f, 0.45f);

    public class CarSpan
    {
        public string Id;
        public float Front, Back;
        public float Center => (Front + Back) / 2f;
        public bool Contains(float x) => x <= Front + Gap / 2f && x >= Back - Gap / 2f;
    }

    public class Spot
    {
        public Vector3 Pos;
        public float Yaw;
        public Spot(float x, float z, float yaw) { Pos = new Vector3(x, Deck, z); Yaw = yaw; }
    }

    public class Layout
    {
        public readonly List<CarSpan> Cars = new();
        /// <summary>Where crew stand, by car id.</summary>
        public readonly Dictionary<string, List<Spot>> Spots = new();
        /// <summary>Usable things by key (gunrack, wanted, workbench, coal, armsbench, medicine, bar, piano, logbook, firebox).</summary>
        public readonly Dictionary<string, Vector3> Stations = new();
        public Spot Stoker;
        public Vector3 Spawn;
        public Vector3 SmokeStack;
        public float Front, Back;
        /// <summary>Roofs and the camera-side upper walls: hidden while walking around inside.</summary>
        public readonly List<Node3D> Cutaway = new();
        public readonly List<Node3D> Wheels = new();
        public readonly List<(OmniLight3D Light, float Base)> Flicker = new();

        public CarSpan Car(string id) => Cars.Find(c => c.Id == id);
        public CarSpan CarAt(float x) => Cars.Find(c => c.Contains(x));
    }

    public static Layout Build(Node3D root)
    {
        var L = new Layout();
        var body = new StaticBody3D { Name = "TrainCollision", CollisionLayer = Layers.World, CollisionMask = 0 };
        root.AddChild(body);

        L.Front = 1.4f;
        Locomotive(root, body, L);
        float x = -13f;
        Plate(root, body, x, x - Gap);
        x -= Gap;
        Tender(root, body, L, x, x - TenderLength);
        x -= TenderLength;
        foreach (var car in TrainCarDef.All)
        {
            if (car == TrainCarDef.Locomotive || car == TrainCarDef.Tender || Campaign.Car(car.Id) <= 0) continue;
            Plate(root, body, x, x - Gap);
            x -= Gap;
            PassengerCar(root, body, L, car.Id, x, x - CarLength, Campaign.Car(car.Id));
            x -= CarLength;
        }
        RearPlatform(root, body, L, x);
        L.Back = x - 1.6f;

        var bunk = L.Car("bunk") ?? L.Car("tender");
        L.Spawn = new Vector3(bunk.Center + (bunk.Id == "bunk" ? -1.2f : 0f), Deck + 0.1f, 0.8f);
        return L;
    }

    // ---------------------------------------------------------------- helpers
    private static void Solid(StaticBody3D body, Vector3 size, Vector3 center) =>
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = center });

    private static Node3D Group(Node3D root, string name)
    {
        var n = new Node3D { Name = name };
        root.AddChild(n);
        return n;
    }

    private static void Light(Node3D root, Layout L, Vector3 pos, Color color, float energy = 1.3f, float range = 6.5f, bool flicker = false)
    {
        var l = new OmniLight3D { Position = pos, LightColor = color, LightEnergy = energy, OmniRange = range, ShadowEnabled = false };
        root.AddChild(l);
        Art.Glow(root, 0.09f, color, pos + new Vector3(0, 0.08f, 0), 3f);
        if (flicker) L.Flicker.Add((l, energy));
    }

    private static void Wheel(Node3D root, Layout L, float x, float z, float r)
    {
        var pivot = new Node3D { Position = new Vector3(x, 0.45f + r, z) };
        root.AddChild(pivot);
        Art.Cyl(pivot, r, r, 0.14f, Iron, Vector3.Zero, new Vector3(90, 0, 0));
        Art.Box(pivot, new Vector3(r * 1.7f, 0.08f, 0.16f), Brass.Darkened(0.4f), Vector3.Zero, null, false); // spoke, so you can see it turn
        Art.Box(pivot, new Vector3(0.08f, r * 1.7f, 0.16f), Brass.Darkened(0.4f), Vector3.Zero, null, false);
        L.Wheels.Add(pivot);
    }

    private static void Bogie(Node3D root, Layout L, float x)
    {
        foreach (float dx in new[] { -0.65f, 0.65f })
        foreach (float z in new[] { -0.82f, 0.82f })
            Wheel(root, L, x + dx, z, 0.42f);
        Art.Box(root, new Vector3(2.0f, 0.25f, 1.9f), Iron, new Vector3(x, 0.95f, 0));
    }

    private static void Floor(Node3D root, StaticBody3D body, float front, float back, string tex = "floor")
    {
        float len = front - back;
        Art.TexBox(root, new Vector3(len, 0.14f, HalfWidth * 2f), tex, new Color(0.95f, 0.85f, 0.75f), new Vector3((front + back) / 2f, Deck - 0.07f, 0), null, 0.6f);
        Art.Box(root, new Vector3(len, 0.35f, 3.0f), Iron, new Vector3((front + back) / 2f, Deck - 0.32f, 0));
        Solid(body, new Vector3(len, 0.4f, HalfWidth * 2f), new Vector3((front + back) / 2f, Deck - 0.2f, 0));
    }

    /// <summary>A side wall with window openings. The camera-side (+Z) wall's upper half goes in Cutaway.</summary>
    private static void SideWall(Node3D root, Layout L, float front, float back, float z, Color color, int windows, float height = WallHeight)
    {
        float len = front - back;
        float cx = (front + back) / 2f;
        bool near = z > 0;
        var upper = near ? Group(root, "CutawayWall") : root;
        if (near) L.Cutaway.Add(upper);
        float sill = near ? CutHeight : 1.0f;
        const float t = 0.12f;
        Art.Box(root, new Vector3(len, sill, t), color, new Vector3(cx, Deck + sill / 2f, z));
        Art.Box(root, new Vector3(len + 0.02f, 0.06f, t + 0.04f), color.Darkened(0.35f), new Vector3(cx, Deck + sill, z)); // sill trim
        float winTop = Mathf.Min(2.2f, height - 0.3f);
        if (windows <= 0 || height <= sill + 0.4f)
        {
            if (height > sill) Art.Box(upper, new Vector3(len, height - sill, t), color, new Vector3(cx, Deck + sill + (height - sill) / 2f, z));
            return;
        }
        Art.Box(upper, new Vector3(len, height - winTop, t), color, new Vector3(cx, Deck + winTop + (height - winTop) / 2f, z));
        float win = 1.15f;
        float post = (len - windows * win) / (windows + 1);
        float h = winTop - sill;
        for (int i = 0; i <= windows; i++)
        {
            float px = front - post / 2f - i * (post + win);
            Art.Box(upper, new Vector3(post, h, t), color, new Vector3(px, Deck + sill + h / 2f, z));
        }
    }

    /// <summary>End wall across the car with a doorway in the middle.</summary>
    private static void EndWall(Node3D root, StaticBody3D body, float x, Color color)
    {
        const float door = 0.75f, t = 0.12f;
        float side = HalfWidth - door;
        foreach (float s in new[] { -1f, 1f })
        {
            Art.Box(root, new Vector3(t, WallHeight, side), color, new Vector3(x, Deck + WallHeight / 2f, s * (door + side / 2f)));
            Solid(body, new Vector3(t + 0.1f, 3f, side), new Vector3(x, Deck + 1.5f, s * (door + side / 2f)));
        }
        Art.Box(root, new Vector3(t, WallHeight - 2.2f, door * 2f), color, new Vector3(x, Deck + 2.2f + (WallHeight - 2.2f) / 2f, 0));
        Art.Box(root, new Vector3(t + 0.04f, 2.2f, 0.06f), color.Darkened(0.4f), new Vector3(x, Deck + 1.1f, door)); // door frame
        Art.Box(root, new Vector3(t + 0.04f, 2.2f, 0.06f), color.Darkened(0.4f), new Vector3(x, Deck + 1.1f, -door));
    }

    private static void Roof(Node3D root, Layout L, float front, float back, Color trim)
    {
        var roof = Group(root, "Roof");
        L.Cutaway.Add(roof);
        float len = front - back;
        float cx = (front + back) / 2f;
        Art.TexBox(roof, new Vector3(len + 0.3f, 0.16f, HalfWidth * 2f + 0.35f), "tin", new Color(0.55f, 0.5f, 0.45f), new Vector3(cx, Deck + WallHeight + 0.08f, 0));
        Art.Box(roof, new Vector3(len * 0.8f, 0.35f, 1.6f), trim, new Vector3(cx, Deck + WallHeight + 0.3f, 0));
    }

    private static void Plate(Node3D root, StaticBody3D body, float front, float back)
    {
        float cx = (front + back) / 2f;
        float len = front - back + 0.4f;
        Art.TexBox(root, new Vector3(len, 0.1f, 2.4f), "metal", new Color(0.5f, 0.48f, 0.45f), new Vector3(cx, Deck - 0.05f, 0), null, 1f);
        Solid(body, new Vector3(len, 0.4f, 2.4f), new Vector3(cx, Deck - 0.2f, 0));
        foreach (float z in new[] { -1.15f, 1.15f })
        {
            Art.Box(root, new Vector3(len - 0.3f, 0.05f, 0.05f), Iron, new Vector3(cx, Deck + 1.0f, z));
            Art.Box(root, new Vector3(0.05f, 1.0f, 0.05f), Iron, new Vector3(cx, Deck + 0.5f, z));
            Solid(body, new Vector3(len, 1.2f, 0.1f), new Vector3(cx, Deck + 0.6f, z));
        }
        Art.Box(root, new Vector3(0.6f, 0.3f, 0.3f), Iron, new Vector3(cx, Deck - 0.45f, 0)); // coupler
    }

    // ---------------------------------------------------------------- the cars
    private static void Locomotive(Node3D root, StaticBody3D body, Layout L)
    {
        int level = Campaign.Car("locomotive");
        var boilerColor = level >= 3 ? EngineRed : Iron;
        float by = Deck + 1.25f;
        // Running gear: big driving wheels and a pilot truck.
        foreach (float wx in new[] { -2.9f, -4.7f, -6.5f })
        foreach (float z in new[] { -0.95f, 0.95f })
            Wheel(root, L, wx, z, 0.8f);
        foreach (float z in new[] { -0.85f, 0.85f }) Wheel(root, L, -0.9f, z, 0.42f);
        foreach (float z in new[] { -1.1f, 1.1f })
            Art.Box(root, new Vector3(3.8f, 0.12f, 0.08f), new Color(0.6f, 0.6f, 0.62f), new Vector3(-4.7f, 1.25f, z)); // side rods
        Art.Box(root, new Vector3(9.6f, 0.4f, 2.0f), Iron, new Vector3(-4.0f, Deck - 0.35f, 0)); // frame
        Art.Box(root, new Vector3(8.6f, 0.08f, 3.2f), Iron.Lightened(0.1f), new Vector3(-4.3f, Deck - 0.1f, 0)); // running boards

        // Boiler, smokebox, stack, domes, headlamp, cowcatcher
        Art.Cyl(root, 1.05f, 1.05f, 7.6f, boilerColor, new Vector3(-4.7f, by, 0), new Vector3(0, 0, 90));
        Art.Cyl(root, 1.12f, 1.12f, 1.0f, new Color(0.1f, 0.1f, 0.11f), new Vector3(-0.4f, by, 0), new Vector3(0, 0, 90));
        Art.Cyl(root, 0.85f, 0.85f, 0.1f, new Color(0.12f, 0.12f, 0.13f), new Vector3(0.12f, by, 0), new Vector3(0, 0, 90));
        for (int i = 0; i < (level >= 2 ? 4 : 2); i++)
            Art.Cyl(root, 1.08f, 1.08f, 0.1f, Brass, new Vector3(-1.8f - i * 1.6f, by, 0), new Vector3(0, 0, 90)); // brass bands
        Art.Cyl(root, 0.32f, 0.3f, 1.4f, Iron, new Vector3(-1.1f, by + 1.6f, 0));
        Art.Cyl(root, 0.6f, 0.34f, 0.7f, Iron, new Vector3(-1.1f, by + 2.55f, 0));      // funnel
        Art.Cyl(root, 0.38f, 0.45f, 0.6f, Brass, new Vector3(-4.4f, by + 1.15f, 0));     // steam dome
        Art.Cyl(root, 0.3f, 0.36f, 0.45f, boilerColor, new Vector3(-6.4f, by + 1.1f, 0)); // sand dome
        if (level >= 4) Art.Cyl(root, 0.08f, 0.08f, 0.5f, Brass, new Vector3(-7.6f, by + 1.25f, 0.3f)); // whistle
        Art.Box(root, new Vector3(0.6f, 0.5f, 0.5f), Iron, new Vector3(0.05f, by + 1.25f, 0));
        Art.Glow(root, 0.2f, new Color(1f, 0.9f, 0.6f), new Vector3(0.38f, by + 1.25f, 0), 4f);
        root.AddChild(new SpotLight3D { Position = new Vector3(0.5f, by + 1.25f, 0), RotationDegrees = new Vector3(-8, -90, 0), LightColor = new Color(1f, 0.85f, 0.6f), LightEnergy = 4f, SpotRange = 40f, SpotAngle = 22f });
        for (int i = 0; i < 6; i++)
            Art.Box(root, new Vector3(1.3f, 0.12f, 0.12f), Brass.Darkened(0.2f), new Vector3(0.95f, 0.95f, -1f + i * 0.4f), new Vector3(0, 0, -35)); // cowcatcher bars
        L.SmokeStack = new Vector3(-1.1f, by + 2.95f, 0);
        Solid(body, new Vector3(10.2f, 5f, 3.2f), new Vector3(-3.4f, Deck + 2.5f, 0)); // can't walk onto the boiler

        // The cab: floor, backhead with the firebox, low side walls with big windows, roof.
        const float front = -8.5f, back = -13f;
        float cx = (front + back) / 2f;
        Floor(root, body, front, back, "metal");
        Art.Box(root, new Vector3(0.3f, 2.8f, HalfWidth * 2f), EngineRed, new Vector3(front + 0.15f, Deck + 1.4f, 0)); // backhead plate
        Art.Box(root, new Vector3(0.12f, 0.75f, 0.9f), Iron, new Vector3(front - 0.05f, Deck + 0.85f, 0));            // firebox door
        Art.Glow(root, 0.28f, new Color(1f, 0.45f, 0.1f), new Vector3(front - 0.1f, Deck + 0.85f, 0), 5f);
        Light(root, L, new Vector3(front - 0.6f, Deck + 0.9f, 0), new Color(1f, 0.5f, 0.2f), 2.2f, 6f, flicker: true);
        foreach (float z in new[] { -0.6f, -0.2f, 0.25f })
            Art.Cyl(root, 0.13f, 0.13f, 0.06f, Brass, new Vector3(front - 0.05f, Deck + 2.0f, z), new Vector3(0, 0, 90)); // gauges
        Art.Box(root, new Vector3(0.06f, 0.7f, 0.06f), Brass, new Vector3(front - 0.4f, Deck + 1.4f, -1.1f), new Vector3(0, 0, -25)); // throttle lever
        Art.Box(root, new Vector3(0.5f, 0.05f, 0.22f), Iron, new Vector3(front - 0.9f, Deck + 0.03f, 1.1f), new Vector3(0, 20, 0));   // coal shovel
        L.Stations["firebox"] = new Vector3(front - 0.3f, Deck, 0);
        foreach (float z in new[] { -HalfWidth, HalfWidth })
        {
            SideWall(root, L, front, back, z, EngineRed, 2);
            Solid(body, new Vector3(front - back, 3f, 0.2f), new Vector3(cx, Deck + 1.5f, z));
        }
        foreach (float z in new[] { -1.6f, 1.6f }) Art.Box(root, new Vector3(0.12f, WallHeight, 0.12f), EngineRed, new Vector3(back + 0.06f, Deck + WallHeight / 2f, z));
        Roof(root, L, front + 0.2f, back - 0.2f, EngineRed.Darkened(0.3f));
        L.Stoker = new Spot(front - 1.0f, 0.55f, Mathf.Pi / 2f); // facing the firebox
        L.Cars.Add(new CarSpan { Id = "locomotive", Front = front, Back = back });
        L.Spots["locomotive"] = new() { new Spot(cx - 0.8f, -0.9f, Mathf.Pi / 2f) };
    }

    private static void Tender(Node3D root, StaticBody3D body, Layout L, float front, float back)
    {
        int level = Campaign.Car("tender");
        float cx = (front + back) / 2f;
        float len = front - back;
        Bogie(root, L, front - 1.4f);
        Bogie(root, L, back + 1.4f);
        Floor(root, body, front, back, "metal");
        float wallH = 1.1f + level * 0.1f;
        foreach (float z in new[] { -HalfWidth, HalfWidth })
        {
            Art.Box(root, new Vector3(len, wallH, 0.12f), Iron, new Vector3(cx, Deck + wallH / 2f, z));
            Solid(body, new Vector3(len, 3f, 0.2f), new Vector3(cx, Deck + 1.5f, z));
        }
        foreach (float x in new[] { front, back })
        {
            Art.Box(root, new Vector3(0.12f, wallH, HalfWidth - 0.1f), Iron, new Vector3(x, Deck + wallH / 2f, -(HalfWidth + 0.1f) / 2f));
            Solid(body, new Vector3(0.2f, 3f, HalfWidth - 0.1f), new Vector3(x, Deck + 1.5f, -(HalfWidth + 0.1f) / 2f));
        }
        // The coal heap on the far side (bigger tender, bigger heap); the walkway runs along the near side.
        var coal = new Color(0.07f, 0.07f, 0.08f);
        float heap = 0.7f + 0.15f * level * Mathf.Clamp(Campaign.Coal / (float)Mathf.Max(1, Campaign.CoalCap), 0.2f, 1f) * 2f;
        Art.Box(root, new Vector3(len - 0.4f, heap, 1.55f), coal, new Vector3(cx, Deck + heap / 2f, -0.9f));
        var rng = new RandomNumberGenerator { Seed = 7 };
        for (int i = 0; i < 14; i++)
            Art.Sphere(root, rng.RandfRange(0.25f, 0.5f), coal.Lightened(0.05f), new Vector3(cx + rng.RandfRange(-len / 2 + 0.6f, len / 2 - 0.6f), Deck + heap, rng.RandfRange(-1.5f, -0.4f)), new Vector3(1.3f, 0.6f, 1f), false);
        Solid(body, new Vector3(len - 1.0f, 3f, 1.6f), new Vector3(cx, Deck + 1.5f, -0.9f)); // room to turn at each end
        Art.Box(root, new Vector3(0.08f, 1.3f, 0.08f), Art.Wood, new Vector3(cx + 2f, Deck + heap + 0.2f, -0.35f), new Vector3(20, 0, 15)); // shovel in the heap
        Art.Box(root, new Vector3(0.35f, 0.05f, 0.3f), Iron, new Vector3(cx + 1.8f, Deck + heap - 0.35f, -0.45f), new Vector3(20, 0, 15));
        L.Stations["coal"] = new Vector3(cx + 2f, Deck, -0.2f);

        // The workbench: where you plan the train's upgrades.
        float wbx = cx - 1.6f;
        Art.TexBox(root, new Vector3(1.8f, 0.1f, 0.6f), "darkwood", Colors.White, new Vector3(wbx, Deck + 0.9f, 0.1f));
        foreach (float dx in new[] { -0.8f, 0.8f }) Art.Box(root, new Vector3(0.08f, 0.9f, 0.5f), Art.WoodDark, new Vector3(wbx + dx, Deck + 0.45f, 0.1f));
        Art.Box(root, new Vector3(0.5f, 0.02f, 0.4f), new Color(0.75f, 0.8f, 0.95f), new Vector3(wbx - 0.2f, Deck + 0.96f, 0.1f), new Vector3(0, 12, 0)); // blueprints
        Art.Box(root, new Vector3(0.3f, 0.08f, 0.08f), Iron, new Vector3(wbx + 0.5f, Deck + 0.99f, 0.15f), new Vector3(0, 40, 0));        // wrench
        Art.Cyl(root, 0.1f, 0.12f, 0.25f, Brass, new Vector3(wbx + 0.65f, Deck + 1.07f, 0.0f));                                          // oil can
        Solid(body, new Vector3(1.8f, 1.0f, 0.6f), new Vector3(wbx, Deck + 0.5f, 0.1f));
        L.Stations["workbench"] = new Vector3(wbx, Deck, 0.1f);
        Art.Box(root, new Vector3(0.08f, 2.2f, 0.08f), Art.WoodDark, new Vector3(back + 0.5f, Deck + 1.1f, 1.5f));
        Light(root, L, new Vector3(back + 0.5f, Deck + 2.3f, 1.5f), Lamp, 1.1f, 6f, flicker: true);

        L.Cars.Add(new CarSpan { Id = "tender", Front = front, Back = back });
        L.Spots["tender"] = new() { new Spot(cx + 0.6f, 1.0f, Mathf.Pi), new Spot(cx - 2.8f, 0.9f, Mathf.Pi * 0.75f) };
    }

    private static void PassengerCar(Node3D root, StaticBody3D body, Layout L, string id, float front, float back, int level)
    {
        float cx = (front + back) / 2f;
        var color = id switch
        {
            "bunk" => new Color(0.45f, 0.32f, 0.2f),
            "armory" => new Color(0.32f, 0.34f, 0.3f),
            "infirmary" => new Color(0.82f, 0.8f, 0.72f),
            "saloon" => new Color(0.5f, 0.15f, 0.12f),
            _ => Art.Wood,
        };
        Bogie(root, L, front - 1.8f);
        Bogie(root, L, back + 1.8f);
        Floor(root, body, front, back);
        foreach (float z in new[] { -HalfWidth, HalfWidth })
        {
            SideWall(root, L, front, back, z, color, 4);
            Solid(body, new Vector3(front - back, 3f, 0.2f), new Vector3(cx, Deck + 1.5f, z));
        }
        EndWall(root, body, front - 0.06f, color.Darkened(0.15f));
        EndWall(root, body, back + 0.06f, color.Darkened(0.15f));
        Roof(root, L, front, back, color.Darkened(0.35f));
        // More lamps as the car is upgraded.
        for (int i = 0; i < 2 + (level >= 2 ? 1 : 0); i++)
            Light(root, L, new Vector3(front - 2.5f - i * (level >= 2 ? 2.5f : 5f), Deck + 2.45f, 0), Lamp, 0.9f + level * 0.15f, 6f, flicker: true);
        for (int i = 1; i < level; i++)
            Art.Box(root, new Vector3(0.7f, 0.4f, 0.5f), Art.Wood, new Vector3(front - 2f - i * 1.8f, Deck + WallHeight + 0.35f, 1.0f)); // crates on the roof = upgrades

        var spots = new List<Spot>();
        L.Spots[id] = spots;
        L.Cars.Add(new CarSpan { Id = id, Front = front, Back = back });
        switch (id)
        {
            case "bunk": BunkCar(root, body, L, cx, spots); break;
            case "armory": Armory(root, body, L, cx, spots, level); break;
            case "infirmary": Infirmary(root, body, L, cx, spots); break;
            case "saloon": Saloon(root, body, L, cx, spots, level); break;
        }
    }

    private static void Bunk(Node3D root, StaticBody3D body, float x, Color blanket)
    {
        const float z = -1.25f;
        foreach (float h in new[] { 0.45f, 1.5f })
        {
            Art.Box(root, new Vector3(2.0f, 0.12f, 0.85f), Art.WoodDark, new Vector3(x, Deck + h, z));
            Art.Box(root, new Vector3(1.5f, 0.1f, 0.8f), blanket, new Vector3(x - 0.2f, Deck + h + 0.1f, z));
            Art.Box(root, new Vector3(0.4f, 0.12f, 0.6f), new Color(0.9f, 0.88f, 0.8f), new Vector3(x + 0.72f, Deck + h + 0.12f, z));
        }
        foreach (float dx in new[] { -0.95f, 0.95f }) Art.Box(root, new Vector3(0.08f, 2.0f, 0.08f), Art.WoodDark, new Vector3(x + dx, Deck + 1.0f, -0.85f));
        Solid(body, new Vector3(2.0f, 2.0f, 0.95f), new Vector3(x, Deck + 1.0f, -1.25f));
    }

    private static void Table(Node3D root, StaticBody3D body, float x, float z)
    {
        Art.Cyl(root, 0.5f, 0.5f, 0.06f, Art.Wood, new Vector3(x, Deck + 0.78f, z));
        Art.Cyl(root, 0.06f, 0.1f, 0.75f, Art.WoodDark, new Vector3(x, Deck + 0.38f, z));
        foreach (float a in new[] { 0.6f, 2.6f })
            Art.Cyl(root, 0.2f, 0.2f, 0.45f, Art.WoodDark, new Vector3(x + Mathf.Cos(a) * 0.75f, Deck + 0.23f, z + Mathf.Sin(a) * 0.75f));
        Solid(body, new Vector3(1.0f, 0.9f, 1.0f), new Vector3(x, Deck + 0.45f, z));
    }

    private static void BunkCar(Node3D root, StaticBody3D body, Layout L, float cx, List<Spot> spots)
    {
        Bunk(root, body, cx - 3.4f, new Color(0.55f, 0.15f, 0.12f));
        Bunk(root, body, cx + 0.4f, new Color(0.2f, 0.3f, 0.45f));
        // Gun rack between the bunks: pick your starting gun here.
        float gx = cx - 1.5f;
        Art.TexBox(root, new Vector3(1.2f, 1.4f, 0.08f), "darkwood", Colors.White, new Vector3(gx, Deck + 1.4f, -1.62f));
        for (int i = 0; i < 4; i++)
        {
            float px = gx - 0.42f + i * 0.28f;
            Art.Box(root, new Vector3(0.06f, 1.05f, 0.06f), i % 2 == 0 ? Art.Wood : new Color(0.25f, 0.25f, 0.27f), new Vector3(px, Deck + 1.35f, -1.5f), new Vector3(0, 0, 4));
        }
        Art.Box(root, new Vector3(1.2f, 0.08f, 0.25f), Art.WoodDark, new Vector3(gx, Deck + 0.82f, -1.5f));
        L.Stations["gunrack"] = new Vector3(gx, Deck, -1.3f);
        // Help-wanted board: hire new crew.
        float bx = cx + 2.9f;
        Art.Box(root, new Vector3(1.3f, 0.95f, 0.06f), new Color(0.6f, 0.45f, 0.3f), new Vector3(bx, Deck + 1.6f, -1.64f));
        var rng = new RandomNumberGenerator { Seed = 3 };
        for (int i = 0; i < 5; i++)
            Art.Box(root, new Vector3(0.28f, 0.36f, 0.02f), new Color(0.92f, 0.86f, 0.7f), new Vector3(bx - 0.45f + i * 0.22f, Deck + 1.55f + rng.RandfRange(-0.2f, 0.2f), -1.6f), new Vector3(0, 0, rng.RandfRange(-8, 8)));
        L.Stations["wanted"] = new Vector3(bx, Deck, -1.3f);
        // Logbook on a little desk by the stove.
        Art.Box(root, new Vector3(0.7f, 0.8f, 0.55f), Art.WoodDark, new Vector3(cx + 4.25f, Deck + 0.4f, -1.3f));
        Art.Box(root, new Vector3(0.35f, 0.05f, 0.45f), new Color(0.45f, 0.15f, 0.1f), new Vector3(cx + 4.2f, Deck + 0.83f, -1.3f), new Vector3(0, 15, 0));
        Solid(body, new Vector3(0.7f, 0.8f, 0.6f), new Vector3(cx + 4.25f, Deck + 0.4f, -1.3f));
        L.Stations["logbook"] = new Vector3(cx + 4.2f, Deck, -1.3f);
        Table(root, body, cx + 1.9f, 0.9f);
        spots.Add(new Spot(cx - 3.4f, -0.35f, 0f));
        spots.Add(new Spot(cx + 0.4f, -0.35f, 0.3f));
        spots.Add(new Spot(cx + 1.0f, 0.95f, Mathf.Pi / 2f));
        spots.Add(new Spot(cx - 4.2f, 0.8f, Mathf.Pi * 0.6f));
        spots.Add(new Spot(cx + 3.3f, 0.6f, -Mathf.Pi / 2f));
    }

    private static void Armory(Node3D root, StaticBody3D body, Layout L, float cx, List<Spot> spots, int level)
    {
        foreach (float rx in new[] { cx - 3.2f, cx - 0.8f })
        {
            Art.TexBox(root, new Vector3(1.8f, 1.5f, 0.08f), "darkwood", Colors.White, new Vector3(rx, Deck + 1.45f, -1.62f));
            for (int i = 0; i < 2 + level; i++)
                Art.Box(root, new Vector3(0.07f, 1.2f, 0.07f), new Color(0.22f, 0.22f, 0.24f), new Vector3(rx - 0.7f + i * 0.28f, Deck + 1.4f, -1.52f), new Vector3(0, 0, 6));
        }
        for (int i = 0; i < 2 + level; i++)
            Art.Box(root, new Vector3(0.6f, 0.4f, 0.45f), new Color(0.35f, 0.4f, 0.25f), new Vector3(cx + 3.9f - (i % 2) * 0.65f, Deck + 0.2f + (i / 2) * 0.42f, -1.3f));
        Solid(body, new Vector3(1.4f, 1.2f, 0.6f), new Vector3(cx + 3.6f, Deck + 0.6f, -1.3f));
        float wx = cx + 1.6f;
        Art.TexBox(root, new Vector3(1.6f, 0.1f, 0.65f), "darkwood", Colors.White, new Vector3(wx, Deck + 0.9f, -1.25f));
        foreach (float dx in new[] { -0.7f, 0.7f }) Art.Box(root, new Vector3(0.08f, 0.9f, 0.55f), Art.WoodDark, new Vector3(wx + dx, Deck + 0.45f, -1.25f));
        Revolver.BuildGun(Attach(root, new Vector3(wx - 0.3f, Deck + 0.98f, -1.2f), new Vector3(90, 70, 0)));
        Solid(body, new Vector3(1.6f, 1.0f, 0.7f), new Vector3(wx, Deck + 0.5f, -1.25f));
        L.Stations["armsbench"] = new Vector3(wx, Deck, -1.2f);
        // A straw target dummy at the far end.
        Art.Cyl(root, 0.05f, 0.05f, 1.6f, Art.WoodDark, new Vector3(cx - 4.2f, Deck + 0.8f, 0.9f));
        Art.Sphere(root, 0.35f, new Color(0.8f, 0.7f, 0.4f), new Vector3(cx - 4.2f, Deck + 1.3f, 0.9f), new Vector3(1f, 1.4f, 0.7f));
        spots.Add(new Spot(cx - 3.2f, -0.45f, Mathf.Pi));
        spots.Add(new Spot(cx + 0.4f, 0.4f, 0.4f));
        spots.Add(new Spot(cx - 1.6f, 0.9f, -0.8f));
    }

    private static Node3D Attach(Node3D root, Vector3 pos, Vector3 rotDeg)
    {
        var n = new Node3D { Position = pos, RotationDegrees = rotDeg, Scale = Vector3.One * 1.3f };
        root.AddChild(n);
        return n;
    }

    private static void Infirmary(Node3D root, StaticBody3D body, Layout L, float cx, List<Spot> spots)
    {
        var sheet = new Color(0.92f, 0.92f, 0.88f);
        foreach (float x in new[] { cx - 3.2f, cx + 0.2f })
        {
            Art.Box(root, new Vector3(2.0f, 0.1f, 0.85f), new Color(0.5f, 0.5f, 0.52f), new Vector3(x, Deck + 0.55f, -1.2f));
            Art.Box(root, new Vector3(1.9f, 0.12f, 0.8f), sheet, new Vector3(x, Deck + 0.65f, -1.2f));
            foreach (float dx in new[] { -0.9f, 0.9f }) Art.Box(root, new Vector3(0.06f, 0.55f, 0.75f), new Color(0.5f, 0.5f, 0.52f), new Vector3(x + dx, Deck + 0.28f, -1.2f));
            Solid(body, new Vector3(2.0f, 0.8f, 0.9f), new Vector3(x, Deck + 0.4f, -1.2f));
        }
        float mx = cx + 3.3f;
        Art.Box(root, new Vector3(1.1f, 2.0f, 0.45f), sheet, new Vector3(mx, Deck + 1.0f, -1.45f));
        Art.Box(root, new Vector3(0.36f, 0.1f, 0.02f), EngineRed, new Vector3(mx, Deck + 1.5f, -1.21f));
        Art.Box(root, new Vector3(0.1f, 0.36f, 0.02f), EngineRed, new Vector3(mx, Deck + 1.5f, -1.21f));
        Solid(body, new Vector3(1.1f, 2.0f, 0.5f), new Vector3(mx, Deck + 1.0f, -1.45f));
        L.Stations["medicine"] = new Vector3(mx, Deck, -1.2f);
        Art.Box(root, new Vector3(0.7f, 0.18f, 0.02f), EngineRed, new Vector3(cx - 1.5f, Deck + 2.0f, -1.67f));
        Art.Box(root, new Vector3(0.18f, 0.7f, 0.02f), EngineRed, new Vector3(cx - 1.5f, Deck + 2.0f, -1.67f));
        spots.Add(new Spot(cx + 1.6f, -0.3f, Mathf.Pi * 0.8f));
        spots.Add(new Spot(cx - 1.6f, 0.4f, -0.4f));
        spots.Add(new Spot(cx - 4.2f, 0.6f, 0.8f));
    }

    private static void Saloon(Node3D root, StaticBody3D body, Layout L, float cx, List<Spot> spots, int level)
    {
        // Bar along the far wall, bottles on the shelf behind it.
        float barX = cx - 2.4f;
        Art.TexBox(root, new Vector3(3.6f, 1.1f, 0.55f), "darkwood", new Color(1f, 0.9f, 0.8f), new Vector3(barX, Deck + 0.55f, -0.95f));
        Art.Box(root, new Vector3(3.7f, 0.06f, 0.65f), Brass.Darkened(0.2f), new Vector3(barX, Deck + 1.12f, -0.95f));
        Art.Box(root, new Vector3(3.6f, 0.05f, 0.25f), Art.WoodDark, new Vector3(barX, Deck + 1.6f, -1.6f));
        var rng = new RandomNumberGenerator { Seed = 11 };
        for (int i = 0; i < 8 + level * 2; i++)
        {
            var c = new Color(rng.RandfRange(0.2f, 0.6f), rng.RandfRange(0.25f, 0.5f), rng.RandfRange(0.1f, 0.3f));
            Art.Cyl(root, 0.05f, 0.06f, 0.28f, c, new Vector3(barX - 1.6f + i * (3.2f / (8 + level * 2)), Deck + 1.77f, -1.6f), null, false);
        }
        Solid(body, new Vector3(3.6f, 1.2f, 0.6f), new Vector3(barX, Deck + 0.6f, -0.95f));
        L.Stations["bar"] = new Vector3(barX + 0.6f, Deck, -0.8f);
        // Upright piano.
        float px = cx + 3.6f;
        Art.TexBox(root, new Vector3(1.5f, 1.3f, 0.6f), "darkwood", new Color(0.7f, 0.55f, 0.45f), new Vector3(px, Deck + 0.65f, -1.35f));
        Art.Box(root, new Vector3(1.3f, 0.06f, 0.25f), new Color(0.95f, 0.93f, 0.85f), new Vector3(px, Deck + 0.78f, -1.0f));
        Solid(body, new Vector3(1.5f, 1.3f, 0.8f), new Vector3(px, Deck + 0.65f, -1.3f));
        L.Stations["piano"] = new Vector3(px, Deck, -1.0f);
        Table(root, body, cx + 0.9f, 0.6f);
        spots.Add(new Spot(barX - 0.6f, -1.45f, 0f));        // behind the bar
        spots.Add(new Spot(cx - 0.2f, 0.7f, Mathf.Pi / 2f)); // at the table
        spots.Add(new Spot(cx + 2.0f, 0.9f, -Mathf.Pi / 2f));
        spots.Add(new Spot(cx + 3.6f, -0.45f, Mathf.Pi));    // at the piano
    }

    private static void RearPlatform(Node3D root, StaticBody3D body, Layout L, float x)
    {
        const float depth = 1.4f;
        float cx = x - depth / 2f;
        Art.TexBox(root, new Vector3(depth, 0.12f, 3.0f), "metal", new Color(0.5f, 0.48f, 0.45f), new Vector3(cx, Deck - 0.06f, 0));
        Solid(body, new Vector3(depth, 0.4f, 3.0f), new Vector3(cx, Deck - 0.2f, 0));
        Art.Box(root, new Vector3(0.06f, 0.06f, 3.0f), Iron, new Vector3(x - depth + 0.05f, Deck + 1.0f, 0));
        foreach (float z in new[] { -1.45f, 1.45f }) Art.Box(root, new Vector3(depth, 0.06f, 0.06f), Iron, new Vector3(cx, Deck + 1.0f, z));
        for (int i = 0; i < 7; i++) Art.Box(root, new Vector3(0.04f, 1.0f, 0.04f), Iron, new Vector3(x - depth + 0.05f, Deck + 0.5f, -1.4f + i * 0.47f));
        Solid(body, new Vector3(0.2f, 1.4f, 3.0f), new Vector3(x - depth, Deck + 0.7f, 0));
        foreach (float z in new[] { -1.5f, 1.5f }) Solid(body, new Vector3(depth, 1.4f, 0.2f), new Vector3(cx, Deck + 0.7f, z));
        Light(root, L, new Vector3(x - depth + 0.1f, Deck + 1.3f, 1.3f), new Color(1f, 0.25f, 0.15f), 1.2f, 4f);
    }
}
