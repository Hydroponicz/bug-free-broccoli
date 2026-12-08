using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Debug x-ray: tints zombies (and the trader's wagon) with a colour that draws through walls.
/// Toggled with the "xray" console command. Labels add a name + HP readout above each zombie.
/// </summary>
public static class XRay
{
    public static bool Enabled;
    public static bool Labels;

    private static readonly Dictionary<Color, StandardMaterial3D> Materials = new();

    public static StandardMaterial3D Material(Color color)
    {
        if (Materials.TryGetValue(color, out var m)) return m;
        m = new StandardMaterial3D
        {
            AlbedoColor = new Color(color.R, color.G, color.B, 0.55f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            NoDepthTest = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            RenderPriority = 10,
        };
        Materials[color] = m;
        return m;
    }

    /// <summary>Add/remove the x-ray overlay on every mesh under root.</summary>
    public static void Apply(Node root, Color color, bool on)
    {
        if (root == null) return;
        var mat = on ? Material(color) : null;
        foreach (var node in root.FindChildren("*", "MeshInstance3D", true, false))
            if (node is MeshInstance3D mi) mi.MaterialOverlay = mat;
    }

    public static Label3D MakeLabel(Color color) => new()
    {
        FontSize = 40,
        OutlineSize = 8,
        Modulate = color.Lightened(0.3f),
        OutlineModulate = new Color(0, 0, 0),
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        NoDepthTest = true,
        PixelSize = 0.006f,
        RenderPriority = 11,
    };
}
