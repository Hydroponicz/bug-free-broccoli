using Godot;

namespace GravedustGulch;

/// <summary>
/// A crewmate (or the stoker) standing somewhere on the train. Idles, turns to look at you when
/// you come close, and gestures while talking. Talking is handled by <see cref="TrainWorld"/>
/// through the child <see cref="Interactable"/>.
/// </summary>
public partial class CrewNpc : Node3D
{
    public CharacterDef Def;
    /// <summary>Which way they face when nobody's around (yaw, radians).</summary>
    public float RestYaw;
    public Node3D Watch;
    public CharacterModel Model { get; private set; }
    public Interactable Interact { get; private set; }

    private float _yaw;

    public override void _Ready()
    {
        Model = CharacterModel.Create(Def);
        AddChild(Model);
        _yaw = RestYaw;
        Model.Rotation = new Vector3(0, _yaw, 0);
        Interact = new Interactable { Name = "Talk", Prompt = $"Talk to {Def.Name}", Key = Def.Id, Reach = 1.9f };
        AddChild(Interact);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        float target = RestYaw;
        if (Watch != null)
        {
            var d = Watch.GlobalPosition - GlobalPosition;
            if (new Vector2(d.X, d.Z).Length() < 3.2f) target = Mathf.Atan2(d.X, d.Z);
        }
        _yaw = Mathf.LerpAngle(_yaw, target, 1f - Mathf.Exp(-5f * dt));
        Model.Rotation = new Vector3(0, _yaw, 0);
        Model.Animate(dt, 0f);
    }
}
