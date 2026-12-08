using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>The Preacher's Lantern: a consecrated aura that burns nearby undead.</summary>
public partial class HolyLantern : Weapon
{
    public override string DisplayName => "Preacher's Lantern";
    public override string Description => "Holy light burns zombies around you.";
    protected override float BaseCooldown => 0.55f;

    private float Damage => 4f + 2.5f * (Level - 1);
    private float Radius => (2.6f + 0.35f * Level) * Area;

    private Node3D _lantern;
    private MeshInstance3D _ring;
    private OmniLight3D _light;
    private float _bob;
    private readonly List<Enemy> _scratch = new();

    /// <summary>The lantern on its own (Almanac preview).</summary>
    public static void BuildPreview(Node3D p)
    {
        Art.Box(p, new Vector3(0.22f, 0.3f, 0.22f), Art.WoodDark, Vector3.Zero);
        Art.Glow(p, 0.12f, Art.HolyGlow, Vector3.Zero, 6f);
        Art.Box(p, new Vector3(0.26f, 0.04f, 0.26f), Art.WoodDark, new Vector3(0, 0.17f, 0));
        Art.Box(p, new Vector3(0.03f, 0.14f, 0.03f), new Color(0.3f, 0.3f, 0.3f), new Vector3(0, 0.26f, 0));
    }

    public override string NextLevelText() => "+2.5 damage, larger radius";

    public override void _Ready()
    {
        _lantern = new Node3D();
        AddChild(_lantern);
        Art.Box(_lantern, new Vector3(0.22f, 0.3f, 0.22f), Art.WoodDark, Vector3.Zero);
        Art.Glow(_lantern, 0.12f, Art.HolyGlow, Vector3.Zero, 6f);
        _light = new OmniLight3D { LightColor = Art.HolyGlow, LightEnergy = 2f, OmniRange = 6f };
        _lantern.AddChild(_light);
        Sfx.Ui("lantern_chime");

        _ring = Art.Add(this, Art.CylMesh(1f, 1f, 0.02f, 32), Art.Mat(new Color(1f, 0.9f, 0.5f, 0.18f)), new Vector3(0, 0.05f, 0), null, null, false);
    }

    public override void _Process(double delta)
    {
        _bob += (float)delta;
        _lantern.Position = new Vector3(Mathf.Cos(_bob * 1.5f) * 0.9f, 2.2f + Mathf.Sin(_bob * 3f) * 0.15f, Mathf.Sin(_bob * 1.5f) * 0.9f);
        float r = Radius * (1f + Mathf.Sin(_bob * 4f) * 0.03f);
        _ring.Scale = new Vector3(r, 1f, r);
        _light.OmniRange = Radius + 3f;
    }

    protected override bool Fire()
    {
        Enemies.Query(Player.GlobalPosition, Radius, _scratch);
        foreach (var e in _scratch)
            if (!e.IsRising) Enemies.Damage(e, Dmg(Damage), e.GlobalPosition - Player.GlobalPosition, 1.5f);
        if (_scratch.Count > 0) Sfx.At("lantern_sizzle", _scratch[0].GlobalPosition + Vector3.Up);
        return true;
    }
}
