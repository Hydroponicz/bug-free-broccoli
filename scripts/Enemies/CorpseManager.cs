using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Keeps the lingering corpses in check: sinks them when their lifetime runs out (Options →
/// Corpse lifetime, 0 = forever) and sinks the oldest when there are more than Options → Max corpses.
/// </summary>
public partial class CorpseManager : Node3D
{
    private readonly List<Corpse> _corpses = new();
    public int Count => _corpses.Count;
    public int Spawned { get; private set; }

    public void Add(Corpse c)
    {
        _corpses.Add(c);
        Spawned++;
        Trim();
    }

    public override void _PhysicsProcess(double delta)
    {
        _corpses.RemoveAll(c => !IsInstanceValid(c) || c.Sinking);
        if (Settings.CorpseLifetime > 0f)
            foreach (var c in _corpses.ToArray())
                if (c.Age > Settings.CorpseLifetime) c.Sink();
        Trim();
    }

    private void Trim()
    {
        _corpses.RemoveAll(c => !IsInstanceValid(c) || c.Sinking);
        while (_corpses.Count > Mathf.Max(Settings.MaxCorpses, 0))
        {
            _corpses[0].Sink();
            _corpses.RemoveAt(0);
        }
    }

    /// <summary>Debug: lay every corpse that isn't lying down flat. Returns how many.</summary>
    public int LayDownAll()
    {
        int n = 0;
        foreach (var c in _corpses) if (IsInstanceValid(c) && !c.Sinking) { c.LayDown(); n++; }
        return n;
    }

    /// <summary>Sink every corpse. Returns how many.</summary>
    public int ClearAll()
    {
        int n = 0;
        foreach (var c in _corpses) if (IsInstanceValid(c)) { c.Sink(); n++; }
        _corpses.Clear();
        return n;
    }
}
