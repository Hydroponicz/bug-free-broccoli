using System;
using Godot;

namespace GravedustGulch;

/// <summary>Static description of a zombie type. Add new types here.</summary>
public class EnemyDef
{
    public string Key;   // short id for the debug console, e.g. "spawn miner 5"
    public string Name;
    /// <summary>Flavour text shown in the Almanac.</summary>
    public string Description = "";
    public float MaxHp;
    public float Speed;
    public float Damage;
    public float Radius;
    public float Height = 1.9f;
    public float Xp;
    public float KnockbackResist; // 0..1
    /// <summary>How hard this zombie shoves the player when they bump (0 = not at all, 1 = player gets all of it).</summary>
    public float PushStrength = 0.35f;
    /// <summary>Chance to drop silver dollars, and how many.</summary>
    public float DollarChance = 0.1f;
    public int Dollars = 1;
    /// <summary>Colour this zombie glows in debug x-ray mode.</summary>
    public Godot.Color XrayColor = new(1f, 0.2f, 0.2f);
    public bool IsBoss;
    public Action<Node3D> BuildModel;

    /// <summary>Every zombie type. Add new types here so the spawner and debug console can find them.</summary>
    public static EnemyDef[] All => new[] { Cowpoke, Coyote, Miner, Undertaker };

    public static EnemyDef Find(string key) =>
        System.Array.Find(All, d => string.Equals(d.Key, key, System.StringComparison.OrdinalIgnoreCase));

    public static readonly EnemyDef Cowpoke = new()
    {
        Key = "cowpoke", Name = "Zombie Cowpoke", Description = "Used to herd cattle. Now herds itself toward you. Slow, dumb, and there are a lot of them.", MaxHp = 14, Speed = 2.6f, Damage = 8, Radius = 0.45f, Xp = 1,
        BuildModel = m =>
        {
            // Legs
            Art.Box(m, new Vector3(0.2f, 0.8f, 0.22f), Art.Denim.Darkened(0.3f), new Vector3(-0.14f, 0.4f, 0));
            Art.Box(m, new Vector3(0.2f, 0.8f, 0.22f), Art.Denim.Darkened(0.3f), new Vector3(0.14f, 0.4f, 0.05f), new Vector3(15, 0, 0));
            // Torso (tattered shirt), hunched forward
            Art.Box(m, new Vector3(0.56f, 0.72f, 0.32f), Art.Rag, new Vector3(0, 1.15f, 0.05f), new Vector3(12, 0, 0));
            // Arms stretched forward - the classic zombie reach
            Art.Box(m, new Vector3(0.14f, 0.14f, 0.65f), Art.ZombieSkin, new Vector3(-0.32f, 1.38f, 0.38f), new Vector3(-8, 4, 0));
            Art.Box(m, new Vector3(0.14f, 0.14f, 0.65f), Art.ZombieSkin, new Vector3(0.32f, 1.33f, 0.38f), new Vector3(6, -6, 0));
            // Head, tilted
            Art.Sphere(m, 0.2f, Art.ZombieSkin, new Vector3(0.04f, 1.7f, 0.12f));
            Art.Glow(m, 0.04f, Art.EyeGlow, new Vector3(-0.04f, 1.73f, 0.3f));
            Art.Glow(m, 0.04f, Art.EyeGlow, new Vector3(0.11f, 1.73f, 0.29f));
            Art.Hat(m, new Vector3(0.04f, 1.84f, 0.1f), Art.Leather.Darkened(0.3f), 0.95f, new Vector3(-10, 0, 14));
        },
    };

    public static readonly EnemyDef Coyote = new()
    {
        Key = "coyote", Name = "Rotting Coyote", Description = "Fast and fragile. Comes in packs and nips at your heels.", MaxHp = 8, Speed = 5.2f, Damage = 6, Radius = 0.4f, Height = 1.0f, Xp = 1, PushStrength = 0.2f, DollarChance = 0.08f, XrayColor = new Color(1f, 0.6f, 0.1f),
        BuildModel = m =>
        {
            var fur = new Color(0.45f, 0.38f, 0.30f);
            Art.Box(m, new Vector3(0.36f, 0.36f, 0.95f), fur, new Vector3(0, 0.62f, 0));
            Art.Box(m, new Vector3(0.18f, 0.2f, 0.3f), Art.ZombieSkinDark, new Vector3(0.1f, 0.66f, 0.1f)); // exposed ribs
            Art.Box(m, new Vector3(0.28f, 0.26f, 0.38f), fur, new Vector3(0, 0.82f, 0.6f));
            Art.Box(m, new Vector3(0.14f, 0.12f, 0.2f), fur.Darkened(0.2f), new Vector3(0, 0.76f, 0.86f));
            Art.Box(m, new Vector3(0.07f, 0.16f, 0.05f), fur, new Vector3(-0.09f, 1.02f, 0.55f));
            Art.Box(m, new Vector3(0.07f, 0.16f, 0.05f), fur, new Vector3(0.09f, 1.02f, 0.55f));
            Art.Glow(m, 0.035f, Art.EyeGlow, new Vector3(-0.08f, 0.88f, 0.79f));
            Art.Glow(m, 0.035f, Art.EyeGlow, new Vector3(0.08f, 0.88f, 0.79f));
            foreach (var (x, z) in new[] { (-0.12f, 0.35f), (0.12f, 0.35f), (-0.12f, -0.35f), (0.12f, -0.35f) })
                Art.Box(m, new Vector3(0.09f, 0.45f, 0.09f), fur.Darkened(0.2f), new Vector3(x, 0.22f, z));
            Art.Box(m, new Vector3(0.08f, 0.08f, 0.4f), fur, new Vector3(0, 0.72f, -0.62f), new Vector3(25, 0, 0));
        },
    };

    public static readonly EnemyDef Miner = new()
    {
        Key = "miner", Name = "Zombie Miner", Description = "Big, tough and hard to knock back. Shoves you around. Often carries silver.", MaxHp = 70, Speed = 1.9f, Damage = 16, Radius = 0.7f, Height = 2.4f, Xp = 5, KnockbackResist = 0.7f, PushStrength = 0.6f, DollarChance = 0.45f, Dollars = 3, XrayColor = new Color(0.75f, 0.3f, 1f),
        BuildModel = m =>
        {
            m.Scale = Vector3.One * 1.35f;
            Art.Box(m, new Vector3(0.26f, 0.75f, 0.26f), Art.WoodDark, new Vector3(-0.18f, 0.38f, 0));
            Art.Box(m, new Vector3(0.26f, 0.75f, 0.26f), Art.WoodDark, new Vector3(0.18f, 0.38f, 0));
            Art.Box(m, new Vector3(0.8f, 0.8f, 0.5f), new Color(0.35f, 0.30f, 0.38f), new Vector3(0, 1.15f, 0), new Vector3(15, 0, 0));
            Art.Box(m, new Vector3(0.2f, 0.7f, 0.2f), Art.ZombieSkinDark, new Vector3(-0.5f, 1.05f, 0.15f), new Vector3(-20, 0, 0));
            Art.Box(m, new Vector3(0.2f, 0.7f, 0.2f), Art.ZombieSkinDark, new Vector3(0.5f, 1.05f, 0.15f), new Vector3(-30, 0, 0));
            // Pickaxe
            Art.Box(m, new Vector3(0.06f, 0.06f, 1.0f), Art.Wood, new Vector3(0.52f, 0.75f, 0.45f), new Vector3(-30, 0, 0));
            Art.Box(m, new Vector3(0.08f, 0.6f, 0.08f), Art.Stone, new Vector3(0.52f, 0.5f, 0.88f), new Vector3(-30, 0, 0));
            Art.Sphere(m, 0.24f, Art.ZombieSkinDark, new Vector3(0, 1.72f, 0.18f));
            // Hard hat + candle lamp
            Art.Add(m, Art.SphereMesh(0.27f), Art.Mat(new Color(0.65f, 0.55f, 0.2f)), new Vector3(0, 1.82f, 0.16f), null, new Vector3(1, 0.6f, 1));
            Art.Glow(m, 0.07f, new Color(1f, 0.8f, 0.4f), new Vector3(0, 1.88f, 0.42f), 4f);
            Art.Glow(m, 0.045f, Art.EyeGlow, new Vector3(-0.08f, 1.74f, 0.4f));
            Art.Glow(m, 0.045f, Art.EyeGlow, new Vector3(0.08f, 1.74f, 0.4f));
        },
    };

    public static readonly EnemyDef Undertaker = new()
    {
        Key = "undertaker", Name = "The Undertaker", Description = "Boss. Rises every few minutes to measure you for a coffin. Pays out a fortune in silver.", MaxHp = 900, Speed = 2.4f, Damage = 30, Radius = 1.2f, Height = 4.5f, Xp = 60, KnockbackResist = 0.95f, IsBoss = true, PushStrength = 0.85f, DollarChance = 1f, Dollars = 25, XrayColor = new Color(0.3f, 1f, 0.4f),
        BuildModel = m =>
        {
            m.Scale = Vector3.One * 2.2f;
            var coat = new Color(0.1f, 0.09f, 0.1f);
            Art.Box(m, new Vector3(0.2f, 0.85f, 0.22f), coat, new Vector3(-0.14f, 0.43f, 0));
            Art.Box(m, new Vector3(0.2f, 0.85f, 0.22f), coat, new Vector3(0.14f, 0.43f, 0));
            Art.Cyl(m, 0.3f, 0.45f, 1.1f, coat, new Vector3(0, 1.2f, 0));
            Art.Box(m, new Vector3(0.12f, 0.75f, 0.14f), coat, new Vector3(-0.36f, 1.25f, 0.2f), new Vector3(-50, 0, 0));
            Art.Box(m, new Vector3(0.12f, 0.75f, 0.14f), coat, new Vector3(0.36f, 1.25f, 0.2f), new Vector3(-50, 0, 0));
            // Shovel
            Art.Box(m, new Vector3(0.05f, 1.4f, 0.05f), Art.Wood, new Vector3(0.45f, 1.0f, 0.5f), new Vector3(-15, 0, 0));
            Art.Box(m, new Vector3(0.25f, 0.32f, 0.03f), Art.Stone, new Vector3(0.45f, 0.3f, 0.32f), new Vector3(-15, 0, 0));
            Art.Sphere(m, 0.19f, new Color(0.75f, 0.78f, 0.7f), new Vector3(0, 1.92f, 0)); // pale skull face
            Art.Glow(m, 0.045f, new Color(0.4f, 1f, 0.5f), new Vector3(-0.07f, 1.95f, 0.16f), 5f);
            Art.Glow(m, 0.045f, new Color(0.4f, 1f, 0.5f), new Vector3(0.07f, 1.95f, 0.16f), 5f);
            // Tall stovepipe hat
            Art.Cyl(m, 0.3f, 0.3f, 0.04f, coat, new Vector3(0, 2.08f, 0));
            Art.Cyl(m, 0.17f, 0.17f, 0.5f, coat, new Vector3(0, 2.33f, 0));
        },
    };
}
