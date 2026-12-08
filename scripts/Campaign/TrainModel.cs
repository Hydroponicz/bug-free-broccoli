using Godot;

namespace GravedustGulch;

/// <summary>Builds the player's train out of boxes: locomotive, tender and every car that's been built.</summary>
public static class TrainModel
{
    private static readonly Color Iron = new(0.16f, 0.16f, 0.18f);
    private static readonly Color Brass = new(0.85f, 0.65f, 0.25f);
    private static readonly Color Red = new(0.5f, 0.12f, 0.1f);

    /// <summary>Build along -X from the origin (locomotive at the front, +X).</summary>
    public static void Build(Node3D root)
    {
        float x = 0f;
        Locomotive(root, x, Campaign.Car("locomotive"));
        x -= 4.6f;
        Tender(root, x, Campaign.Car("tender"));
        x -= 3.4f;
        foreach (var car in TrainCarDef.All)
        {
            if (car == TrainCarDef.Locomotive || car == TrainCarDef.Tender) continue;
            int level = Campaign.Car(car.Id);
            if (level <= 0) continue;
            Car(root, x, car.Id, level);
            x -= 4.4f;
        }
        // Track
        float len = -x + 6f;
        Art.Box(root, new Vector3(len, 0.08f, 0.12f), Art.WoodDark, new Vector3(x / 2f + 1.5f, 0.04f, 0.6f));
        Art.Box(root, new Vector3(len, 0.08f, 0.12f), Art.WoodDark, new Vector3(x / 2f + 1.5f, 0.04f, -0.6f));
    }

    private static void Wheels(Node3D root, float x, float spread, int pairs, float r = 0.38f)
    {
        for (int i = 0; i < pairs; i++)
        {
            float wx = x - spread / 2f + spread * (pairs == 1 ? 0.5f : i / (float)(pairs - 1));
            Art.Cyl(root, r, r, 0.12f, Iron, new Vector3(wx, r + 0.05f, 0.62f), new Vector3(90, 0, 0));
            Art.Cyl(root, r, r, 0.12f, Iron, new Vector3(wx, r + 0.05f, -0.62f), new Vector3(90, 0, 0));
        }
    }

    private static void Locomotive(Node3D root, float x, int level)
    {
        Wheels(root, x, 2.6f, 3, 0.5f);
        Art.Box(root, new Vector3(4.2f, 0.25f, 1.4f), Iron, new Vector3(x, 1.0f, 0));                               // frame
        Art.Cyl(root, 0.62f, 0.62f, 2.6f, level >= 3 ? Red : Iron, new Vector3(x + 0.5f, 1.75f, 0), new Vector3(0, 0, 90)); // boiler
        Art.Box(root, new Vector3(1.3f, 1.7f, 1.5f), Red, new Vector3(x - 1.4f, 2.0f, 0));                           // cab
        Art.Box(root, new Vector3(1.5f, 0.12f, 1.7f), Iron, new Vector3(x - 1.4f, 2.9f, 0));                        // cab roof
        Art.Cyl(root, 0.22f, 0.35f, 1.1f, Iron, new Vector3(x + 1.4f, 2.7f, 0));                                    // stack
        Art.Cyl(root, 0.18f, 0.18f, 0.3f, Brass, new Vector3(x + 0.6f, 2.45f, 0));                                  // dome
        Art.Box(root, new Vector3(0.6f, 0.5f, 1.3f), Brass, new Vector3(x + 2.2f, 0.55f, 0), new Vector3(0, 0, 35));  // cowcatcher
        Art.Glow(root, 0.16f, new Color(1f, 0.85f, 0.5f), new Vector3(x + 1.85f, 2.0f, 0), 3f);                     // headlamp
        if (level >= 2) Art.Box(root, new Vector3(2.4f, 0.08f, 1.32f), Brass, new Vector3(x + 0.5f, 1.75f, 0));     // brass band
        if (level >= 4) Art.Cyl(root, 0.12f, 0.12f, 0.5f, Brass, new Vector3(x - 0.2f, 2.5f, 0));                  // whistle
    }

    private static void Tender(Node3D root, float x, int level)
    {
        Wheels(root, x, 1.8f, 2);
        float h = 0.8f + level * 0.15f;
        Art.Box(root, new Vector3(2.8f, h, 1.5f), Iron, new Vector3(x, 1.0f + h / 2f, 0));
        Art.Box(root, new Vector3(2.6f, 0.3f, 1.3f), new Color(0.06f, 0.06f, 0.07f), new Vector3(x, 1.05f + h, 0)); // coal heap
    }

    private static void Car(Node3D root, float x, string id, int level)
    {
        Wheels(root, x, 2.4f, 2);
        var body = id switch
        {
            "bunk" => new Color(0.45f, 0.32f, 0.2f),
            "armory" => new Color(0.3f, 0.32f, 0.28f),
            "infirmary" => new Color(0.82f, 0.8f, 0.72f),
            "saloon" => new Color(0.5f, 0.15f, 0.12f),
            _ => Art.Wood,
        };
        Art.Box(root, new Vector3(3.8f, 0.2f, 1.5f), Iron, new Vector3(x, 0.95f, 0));
        Art.Box(root, new Vector3(3.6f, 1.6f, 1.45f), body, new Vector3(x, 1.85f, 0));
        Art.Box(root, new Vector3(3.9f, 0.14f, 1.65f), Art.WoodDark, new Vector3(x, 2.72f, 0));
        for (int i = 0; i < 3; i++)
            Art.Glow(root, 0.12f, new Color(1f, 0.8f, 0.45f), new Vector3(x - 1.1f + i * 1.1f, 2.0f, 0.74f), 1.2f + level * 0.4f);
        if (id == "infirmary") Art.Box(root, new Vector3(0.5f, 0.15f, 0.02f), Red, new Vector3(x, 2.35f, 0.74f));
        if (id == "armory") Art.Box(root, new Vector3(0.12f, 0.12f, 1.0f), Iron, new Vector3(x, 2.85f, 0), new Vector3(0, 30, 0));
        if (id == "saloon") Art.Box(root, new Vector3(1.2f, 0.3f, 0.02f), Brass, new Vector3(x, 2.4f, 0.74f));
        for (int i = 1; i < level; i++)
            Art.Box(root, new Vector3(0.5f, 0.3f, 0.4f), Art.Wood, new Vector3(x - 1.4f + i * 0.9f, 2.95f, 0.3f)); // crates on the roof = upgrades
    }
}
