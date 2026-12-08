using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Owns the pools of audio players behind <see cref="Sfx"/>, plus the night ambience loops.
/// Created by Main. World sounds pause with the game; UI sounds and ambience keep going.
/// </summary>
public partial class SfxPlayer : Node
{
    private const int Pool3D = 40;
    private const int Pool2D = 10;

    private readonly List<AudioStreamPlayer3D> _players3D = new();
    private readonly List<AudioStreamPlayer> _players2D = new();
    private readonly Dictionary<AudioStreamPlayer3D, string> _playing3D = new();
    private readonly Dictionary<AudioStreamPlayer, string> _playing2D = new();
    private AudioStreamPlayer _crickets, _wind;
    private Node3D _worldRoot;

    /// <summary>World sounds go under this node so they pause with the game.</summary>
    public void Init(Node3D world) => _worldRoot = world;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Sfx.EnsureBuses();
        Sfx.Register(this);
        for (int i = 0; i < Pool3D; i++)
        {
            var p = new AudioStreamPlayer3D
            {
                Bus = Sfx.BusSfx,
                UnitSize = 9f,
                MaxDistance = 70f,
                AttenuationFilterCutoffHz = 9000f,
                AttenuationFilterDb = -12f,
                DopplerTracking = AudioStreamPlayer3D.DopplerTrackingEnum.Disabled,
            };
            (_worldRoot ?? (Node)this).AddChild(p);
            _players3D.Add(p);
        }
        for (int i = 0; i < Pool2D; i++)
        {
            var p = new AudioStreamPlayer { Bus = Sfx.BusUi };
            AddChild(p);
            _players2D.Add(p);
        }
        _crickets = MakeLoop("amb_crickets");
        _wind = MakeLoop("amb_wind");
        SetAmbience(true);
    }

    private AudioStreamPlayer MakeLoop(string name)
    {
        var p = new AudioStreamPlayer { Bus = Sfx.BusAmbience, Stream = Sfx.Loop(name), VolumeDb = Sfx.Catalog[name].VolumeDb };
        AddChild(p);
        return p;
    }

    public bool AmbienceOn => _crickets?.Playing == true || _wind?.Playing == true;

    public void SetAmbience(bool on)
    {
        foreach (var p in new[] { _crickets, _wind })
        {
            if (p?.Stream == null) continue;
            if (on && !p.Playing) p.Play((float)GD.RandRange(0.0, 10.0));
            else if (!on) p.Stop();
        }
    }

    internal bool Play(string name, AudioStream stream, Sfx.Sound def, Vector3 pos, bool positional, float extraDb, float pitch)
    {
        float vol = def.VolumeDb + extraDb;
        float pitchScale = pitch * (1f + (float)GD.RandRange(-def.PitchVar, def.PitchVar));
        if (positional && def.Bus != Sfx.BusUi)
        {
            var p = Pick(_players3D, _playing3D, name, def.MaxVoices);
            if (p == null) return false;
            p.Stream = stream;
            p.VolumeDb = vol;
            p.PitchScale = pitchScale;
            p.GlobalPosition = pos;
            p.Play();
            _playing3D[p] = name;
        }
        else
        {
            var p = Pick(_players2D, _playing2D, name, def.MaxVoices);
            if (p == null) return false;
            p.Stream = stream;
            p.VolumeDb = vol;
            p.PitchScale = pitchScale;
            p.Bus = def.Bus;
            p.Play();
            _playing2D[p] = name;
        }
        return true;
    }

    /// <summary>A free player, unless this sound already has MaxVoices playing.</summary>
    private static T Pick<T>(List<T> pool, Dictionary<T, string> playing, string name, int maxVoices) where T : Node
    {
        int voices = 0;
        T free = null;
        foreach (var p in pool)
        {
            bool busy = p switch { AudioStreamPlayer3D a => a.Playing, AudioStreamPlayer b => b.Playing, _ => false };
            if (busy) { if (playing.TryGetValue(p, out var n) && n == name) voices++; }
            else free ??= p;
        }
        return voices >= maxVoices ? null : free;
    }

    public int Busy3D => _players3D.FindAll(p => p.Playing).Count;
}
