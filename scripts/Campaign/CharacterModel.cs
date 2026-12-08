using Godot;

namespace GravedustGulch;

/// <summary>
/// A crew member's body built from boxes (faces +Z), with a simple walk cycle, idle sway and a
/// "talking" gesture. Used on the train (the walker and the crew) and in the Almanac.
/// The in-run <see cref="Player"/> builds its own, armed version with the same proportions.
/// </summary>
public partial class CharacterModel : Node3D
{
    public CharacterDef Def { get; private set; }

    private Node3D _body, _legL, _legR, _armL, _armR, _head;
    private float _phase, _idle, _talk;

    /// <summary>Half the shoulder width for a girth (also used by Player).</summary>
    public static float ShoulderX(float girth) => 0.31f * girth + 0.09f;

    public static CharacterModel Create(CharacterDef def)
    {
        var m = new CharacterModel { Name = "Model_" + def.Id };
        m.Build(def);
        return m;
    }

    private void Build(CharacterDef c)
    {
        Def = c;
        float g = c.Girth;
        _body = new Node3D { Name = "Body" };
        AddChild(_body);
        float legX = 0.15f * Mathf.Sqrt(g);
        _legL = new Node3D { Position = new Vector3(-legX, 0.8f, 0) };
        _legR = new Node3D { Position = new Vector3(legX, 0.8f, 0) };
        _body.AddChild(_legL); _body.AddChild(_legR);
        var legSize = new Vector3(0.22f * Mathf.Sqrt(g), 0.8f, 0.24f * Mathf.Sqrt(g));
        foreach (var leg in new[] { _legL, _legR })
        {
            Art.Box(leg, legSize, c.Pants, new Vector3(0, -0.4f, 0));
            Art.Box(leg, new Vector3(legSize.X + 0.02f, 0.18f, 0.34f), Art.Black, new Vector3(0, -0.75f, 0.05f));
        }

        BuildTorso(_body, c);

        float sx = ShoulderX(g);
        _armL = new Node3D { Position = new Vector3(sx, 1.45f, 0) };
        _armR = new Node3D { Position = new Vector3(-sx, 1.45f, 0) };
        _body.AddChild(_armL); _body.AddChild(_armR);
        foreach (var arm in new[] { _armL, _armR })
        {
            Art.Box(arm, new Vector3(0.16f * Mathf.Sqrt(g), 0.58f, 0.16f * Mathf.Sqrt(g)), c.Coat, new Vector3(0, -0.28f, 0));
            Art.Sphere(arm, 0.08f, c.Skin, new Vector3(0, -0.6f, 0));
        }

        _head = new Node3D { Name = "Head", Position = new Vector3(0, 1.74f, 0) };
        _body.AddChild(_head);
        Art.Sphere(_head, 0.2f, c.Skin, Vector3.Zero);
        Art.Box(_head, new Vector3(0.05f, 0.04f, 0.02f), Art.Black, new Vector3(-0.07f, 0.03f, 0.18f), null, false); // eyes
        Art.Box(_head, new Vector3(0.05f, 0.04f, 0.02f), Art.Black, new Vector3(0.07f, 0.03f, 0.18f), null, false);
        Art.Hat(_head, new Vector3(0, 0.14f, 0), c.HatColor, 1f, new Vector3(-6, 0, 0));
    }

    /// <summary>Coat, shirt, belt (and a belly for the stout ones). Shared with Player.</summary>
    public static void BuildTorso(Node3D parent, CharacterDef c)
    {
        float g = c.Girth;
        Art.Box(parent, new Vector3(0.62f * g, 0.75f, 0.36f * Mathf.Max(1f, g * 0.85f)), c.Coat, new Vector3(0, 1.17f, 0));
        float front = 0.18f * Mathf.Max(1f, g * 0.85f) + 0.01f;
        if (g > 1.2f)
        {
            // A proper belly, with the shirt stretched over it.
            float r = 0.3f * g * 0.62f;
            Art.Sphere(parent, r, c.Shirt, new Vector3(0, 1.08f, front - r * 0.55f), new Vector3(1.15f, 1f, 0.9f));
            front += r * 0.3f;
        }
        else
        {
            Art.Box(parent, new Vector3(0.3f, 0.55f, 0.02f), c.Shirt, new Vector3(0, 1.25f, front));
        }
        Art.Box(parent, new Vector3(0.64f * g, 0.1f, 0.38f * Mathf.Max(1f, g * 0.85f)), Art.Black, new Vector3(0, 0.85f, 0));
        Art.Box(parent, new Vector3(0.1f, 0.08f, 0.02f), Art.Gold, new Vector3(0, 0.85f, 0.19f * Mathf.Max(1f, g * 0.85f) + 0.01f));
        Art.Box(parent, new Vector3(0.36f, 0.14f, 0.1f), c.Shirt, new Vector3(0, 1.6f, 0.14f)); // bandana / collar
    }

    /// <summary>Walk cycle at <paramref name="speed"/> m/s (0 = idle sway). Call every frame.</summary>
    public void Animate(float dt, float speed)
    {
        _phase += dt * speed * 1.6f;
        _idle += dt;
        float walk = Mathf.Clamp(speed / 4f, 0f, 1f);
        float swing = Mathf.Sin(_phase) * walk * 0.7f;
        _legL.Rotation = new Vector3(swing, 0, 0);
        _legR.Rotation = new Vector3(-swing, 0, 0);
        _armL.Rotation = new Vector3(-swing * 0.6f, 0, 0.06f);
        _armR.Rotation = new Vector3(swing * 0.6f, 0, -0.06f);
        float breathe = Mathf.Sin(_idle * 1.8f) * 0.012f * (1f - walk);
        _body.Position = new Vector3(0, Mathf.Abs(Mathf.Sin(_phase)) * 0.06f * walk + breathe, 0);

        if (_talk > 0f)
        {
            _talk -= dt;
            float t = Mathf.Sin(_idle * 9f);
            _armR.Rotation = new Vector3(-0.9f + t * 0.25f, 0, -0.2f);
            _head.Rotation = new Vector3(t * 0.05f, 0, 0);
        }
        else _head.Rotation = new Vector3(0, Mathf.Sin(_idle * 0.4f) * 0.15f * (1f - walk), 0);
    }

    /// <summary>Gesture for a few seconds (while speaking).</summary>
    public void Talk(float seconds = 2.5f) => _talk = seconds;
}
