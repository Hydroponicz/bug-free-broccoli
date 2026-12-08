using Godot;

namespace GravedustGulch;

/// <summary>
/// The train's camera. Two shots, blended smoothly:
///   Title - outside, drifting slowly along the train as it rolls through the desert (main menu).
///   Walk  - a cutaway looking down into the cars from the side, following the walker.
/// </summary>
public partial class HubCamera : Camera3D
{
    public Node3D Follow;
    /// <summary>Front and back of the train (local X), for the title shot.</summary>
    public float TrainFront, TrainBack;
    public float DeckY = 1.3f;
    /// <summary>0 = title shot, 1 = walking shot.</summary>
    public float Blend { get; private set; }

    private float _target;
    private float _t;
    private float _followX;
    private float _blendSpeed = 0.7f;

    public override void _Ready()
    {
        Fov = 58f;
        Far = 900f;
        Current = true;
    }

    public void ToWalk(bool instant)
    {
        _target = 1f;
        if (Follow != null) _followX = Follow.Position.X;
        if (instant) Blend = 1f;
    }

    public void ToTitle(bool instant)
    {
        _target = 0f;
        if (instant) Blend = 0f;
    }

    public bool Settled => Mathf.IsEqualApprox(Blend, _target);

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _t += dt;
        Blend = Mathf.MoveToward(Blend, _target, dt * _blendSpeed);
        float b = Mathf.SmoothStep(0f, 1f, Blend);

        if (Follow != null) _followX = Mathf.Lerp(_followX, Follow.Position.X, 1f - Mathf.Exp(-5f * dt));

        var title = TitleShot();
        var walk = WalkShot();
        var xf = title.InterpolateWith(walk, b);
        // The rails are never perfectly smooth.
        float shake = Mathf.Lerp(0.05f, 0.025f, b);
        xf.Origin += new Vector3(0, Mathf.Sin(_t * 9.1f) * shake * 0.5f + Mathf.Sin(_t * 2.3f) * shake, Mathf.Sin(_t * 1.7f) * shake * 0.4f);
        Transform = xf;
    }

    private Transform3D TitleShot()
    {
        float len = TrainFront - TrainBack;
        float mid = (TrainFront + TrainBack) / 2f;
        float x = mid + Mathf.Sin(_t * 0.06f) * len * 0.32f;
        var pos = new Vector3(x + 9f, 5.5f, 25f);
        var look = new Vector3(x - 2f, 3.2f, 0f);
        return new Transform3D(Basis.LookingAt(look - pos, Vector3.Up), pos);
    }

    private Transform3D WalkShot()
    {
        var pos = new Vector3(_followX, DeckY + 7.4f, 7.2f);
        var look = new Vector3(_followX, DeckY + 0.6f, -0.4f);
        return new Transform3D(Basis.LookingAt(look - pos, Vector3.Up), pos);
    }
}
