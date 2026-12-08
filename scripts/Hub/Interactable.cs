using System;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Something on the train you can walk up to and use with E / X (pad): a crewmate, the stoker,
/// the gun rack, the workbench... <see cref="TrainWorld"/> picks the closest one in reach and shows
/// "[E] Prompt". A small marker bobs above it while it's the one in reach.
/// </summary>
public partial class Interactable : Node3D
{
    /// <summary>Shown after "[E] ", e.g. "Talk to Sister Mercy".</summary>
    public string Prompt = "Use";
    /// <summary>How close (metres, flat) the walker must be.</summary>
    public float Reach = 1.7f;
    public Action Use;
    /// <summary>Debug key for "hub use &lt;key&gt;" (e.g. "stoker", "gunrack", a crew id).</summary>
    public string Key = "";

    private Node3D _marker;
    private float _t;

    public bool Highlighted
    {
        get => _marker?.Visible == true;
        set { if (_marker != null) _marker.Visible = value; }
    }

    public override void _Ready()
    {
        _marker = new Node3D { Name = "Marker", Visible = false, Position = new Vector3(0, 2.45f, 0) };
        AddChild(_marker);
        Art.Box(_marker, new Vector3(0.14f, 0.14f, 0.14f), UiTheme.GoldText, Vector3.Zero, new Vector3(45, 0, 45), false);
        _marker.AddChild(new OmniLight3D { LightColor = UiTheme.GoldText, LightEnergy = 0.6f, OmniRange = 1.5f });
    }

    public override void _Process(double delta)
    {
        if (_marker == null || !_marker.Visible) return;
        _t += (float)delta;
        _marker.Position = new Vector3(0, MarkerHeight + Mathf.Sin(_t * 4f) * 0.08f, 0);
        _marker.Rotation = new Vector3(0, _t * 2f, 0);
    }

    /// <summary>Height of the bobbing marker above this node.</summary>
    public float MarkerHeight = 2.45f;
}
