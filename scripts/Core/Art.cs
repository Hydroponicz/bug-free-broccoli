using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Placeholder art built from primitive meshes. Meshes and materials are cached and shared so
/// hundreds of zombies stay cheap to render. Swap these for real models (.glb) later.
/// </summary>
public static class Art
{
    // Palette
    public static readonly Color Sand = new(0.76f, 0.60f, 0.42f);
    public static readonly Color SandDark = new(0.62f, 0.47f, 0.32f);
    public static readonly Color Wood = new(0.45f, 0.30f, 0.18f);
    public static readonly Color WoodDark = new(0.30f, 0.19f, 0.11f);
    public static readonly Color Leather = new(0.42f, 0.27f, 0.15f);
    public static readonly Color Denim = new(0.22f, 0.27f, 0.38f);
    public static readonly Color ShirtRed = new(0.55f, 0.18f, 0.14f);
    public static readonly Color Skin = new(0.86f, 0.66f, 0.50f);
    public static readonly Color ZombieSkin = new(0.48f, 0.58f, 0.40f);
    public static readonly Color ZombieSkinDark = new(0.36f, 0.44f, 0.31f);
    public static readonly Color Rag = new(0.40f, 0.33f, 0.27f);
    public static readonly Color Cactus = new(0.24f, 0.45f, 0.24f);
    public static readonly Color Rock = new(0.50f, 0.42f, 0.36f);
    public static readonly Color Stone = new(0.55f, 0.55f, 0.55f);
    public static readonly Color Black = new(0.08f, 0.07f, 0.07f);
    public static readonly Color Gold = new(1.00f, 0.78f, 0.25f);
    public static readonly Color EyeGlow = new(1.00f, 0.25f, 0.10f);
    public static readonly Color HolyGlow = new(1.00f, 0.88f, 0.55f);

    private static readonly Dictionary<(Color, bool, float), StandardMaterial3D> Materials = new();
    private static readonly Dictionary<(string, Color, float), StandardMaterial3D> TexturedMaterials = new();
    private static readonly Dictionary<Material, StandardMaterial3D> FadedMaterials = new();

    /// <summary>Global switch (debug "textures off") to compare against flat colours.</summary>
    public static bool TexturesEnabled = true;

    /// <summary>
    /// A PBR material using CC0 textures from assets/textures/{name}_albedo/_normal/_rough.jpg
    /// (see assets/LICENSES.md). Uses world-space triplanar mapping so it tiles correctly on any
    /// primitive without UVs. scale = texture repeats per metre. Falls back to a flat colour if missing.
    /// </summary>
    public static StandardMaterial3D Tex(string name, Color tint, float scale = 0.5f)
    {
        var key = (name, tint, scale);
        if (TexturedMaterials.TryGetValue(key, out var mat)) return mat;

        string basePath = $"res://assets/textures/{name}";
        if (!TexturesEnabled || !ResourceLoader.Exists(basePath + "_albedo.jpg"))
            return Mat(tint);

        mat = new StandardMaterial3D
        {
            AlbedoColor = tint,
            AlbedoTexture = GD.Load<Texture2D>(basePath + "_albedo.jpg"),
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
            Uv1Scale = Vector3.One * scale,
            Uv1TriplanarSharpness = 4f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };
        if (ResourceLoader.Exists(basePath + "_normal.jpg"))
        {
            mat.NormalEnabled = true;
            mat.NormalTexture = GD.Load<Texture2D>(basePath + "_normal.jpg");
        }
        if (ResourceLoader.Exists(basePath + "_rough.jpg"))
        {
            mat.RoughnessTexture = GD.Load<Texture2D>(basePath + "_rough.jpg");
            mat.RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Green;
            mat.Roughness = 1f;
        }
        TexturedMaterials[key] = mat;
        return mat;
    }

    /// <summary>Forget cached textured materials (used by the debug "textures" toggle before a restart).</summary>
    public static void ClearTextureCache()
    {
        TexturedMaterials.Clear();
        FadedMaterials.Clear();
    }

    /// <summary>See-through copy of a material, used when a building wall blocks the camera.</summary>
    public static StandardMaterial3D Faded(Material source)
    {
        if (FadedMaterials.TryGetValue(source, out var faded)) return faded;
        faded = source is StandardMaterial3D sm ? (StandardMaterial3D)sm.Duplicate() : new StandardMaterial3D();
        var c = faded.AlbedoColor;
        faded.AlbedoColor = new Color(c.R, c.G, c.B, 0.18f);
        faded.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        faded.CullMode = BaseMaterial3D.CullModeEnum.Back;
        faded.ShadowToOpacity = false;
        FadedMaterials[source] = faded;
        return faded;
    }

    public static MeshInstance3D TexBox(Node3D p, Vector3 size, string tex, Color tint, Vector3 pos, Vector3? rot = null, float scale = 0.5f, bool shadows = true) =>
        Add(p, BoxMesh(size), Tex(tex, tint, scale), pos, rot, null, shadows);
    private static readonly Dictionary<string, Mesh> Meshes = new();

    public static StandardMaterial3D Mat(Color color, bool emissive = false, float emissionEnergy = 2f)
    {
        var key = (color, emissive, emissive ? emissionEnergy : 0f);
        if (Materials.TryGetValue(key, out var mat)) return mat;

        mat = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.9f };
        if (emissive)
        {
            mat.EmissionEnabled = true;
            mat.Emission = color;
            mat.EmissionEnergyMultiplier = emissionEnergy;
        }
        if (color.A < 0.999f)
        {
            mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            mat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        }
        Materials[key] = mat;
        return mat;
    }

    /// <summary>Unshared transparent unshaded material (for effects that fade individually).</summary>
    public static StandardMaterial3D FxMat(Color color) => new()
    {
        AlbedoColor = color,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    private static Mesh CachedMesh(string key, System.Func<Mesh> make)
    {
        if (!Meshes.TryGetValue(key, out var mesh))
        {
            mesh = make();
            Meshes[key] = mesh;
        }
        return mesh;
    }

    public static Mesh BoxMesh(Vector3 size) =>
        CachedMesh($"box{size}", () => new BoxMesh { Size = size });

    public static Mesh CylMesh(float top, float bottom, float height, int segments = 12) =>
        CachedMesh($"cyl{top}/{bottom}/{height}/{segments}", () => new CylinderMesh
        { TopRadius = top, BottomRadius = bottom, Height = height, RadialSegments = segments, Rings = 1 });

    public static Mesh SphereMesh(float radius, int segments = 12) =>
        CachedMesh($"sph{radius}/{segments}", () => new SphereMesh
        { Radius = radius, Height = radius * 2f, RadialSegments = segments, Rings = segments / 2 });

    public static Mesh CapsuleMesh(float radius, float height) =>
        CachedMesh($"cap{radius}/{height}", () => new CapsuleMesh
        { Radius = radius, Height = height, RadialSegments = 12, Rings = 4 });

    public static MeshInstance3D Add(Node3D parent, Mesh mesh, Material mat, Vector3 pos,
        Vector3? rotDeg = null, Vector3? scale = null, bool shadows = true)
    {
        var mi = new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = mat,
            Position = pos,
            CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        };
        if (rotDeg.HasValue) mi.RotationDegrees = rotDeg.Value;
        if (scale.HasValue) mi.Scale = scale.Value;
        parent.AddChild(mi);
        return mi;
    }

    public static MeshInstance3D Box(Node3D p, Vector3 size, Color c, Vector3 pos, Vector3? rot = null, bool shadows = true) =>
        Add(p, BoxMesh(size), Mat(c), pos, rot, null, shadows);

    public static MeshInstance3D Cyl(Node3D p, float top, float bottom, float h, Color c, Vector3 pos, Vector3? rot = null, bool shadows = true) =>
        Add(p, CylMesh(top, bottom, h), Mat(c), pos, rot, null, shadows);

    public static MeshInstance3D Sphere(Node3D p, float r, Color c, Vector3 pos, Vector3? scale = null, bool shadows = true) =>
        Add(p, SphereMesh(r), Mat(c), pos, null, scale, shadows);

    public static MeshInstance3D Glow(Node3D p, float r, Color c, Vector3 pos, float energy = 3f) =>
        Add(p, SphereMesh(r, 6), Mat(c, true, energy), pos, null, null, false);

    /// <summary>A cowboy hat: brim + crown.</summary>
    public static void Hat(Node3D p, Vector3 pos, Color c, float size = 1f, Vector3? tiltDeg = null)
    {
        var hat = new Node3D { Name = "Hat", Position = pos, Scale = Vector3.One * size };
        if (tiltDeg.HasValue) hat.RotationDegrees = tiltDeg.Value;
        p.AddChild(hat);
        Cyl(hat, 0.42f, 0.42f, 0.05f, c, Vector3.Zero);
        Cyl(hat, 0.20f, 0.24f, 0.26f, c, new Vector3(0, 0.15f, 0));
        Cyl(hat, 0.245f, 0.245f, 0.06f, Black, new Vector3(0, 0.05f, 0), null, false);
    }
}
