using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// All game sounds. Every sound is listed in <see cref="Catalog"/> by a short name (the debug
/// console's "sound play &lt;name&gt;" uses these). Files live in assets/sounds/ (CC0, see
/// assets/LICENSES.md); a name with variants picks one at random (e.g. revolver_shot_1/_2).
///
/// Call Sfx.At(name, position) for a sound in the world, Sfx.Ui(name) for menus. Busy sounds are
/// rate-limited so a horde doesn't turn into noise. Volumes go through the SFX / UI / Ambience
/// buses, set from Options.
/// </summary>
public static class Sfx
{
    public const string BusSfx = "SFX", BusUi = "UI", BusAmbience = "Ambience";

    /// <param name="Variants">How many numbered files (name_1.ogg, name_2.ogg...); 0 = a single name.ogg.</param>
    /// <param name="VolumeDb">Mix level.</param>
    /// <param name="PitchVar">Random pitch +- this much, so repeats don't sound copy-pasted.</param>
    /// <param name="MinGap">Seconds before this sound may play again.</param>
    /// <param name="MaxVoices">How many may play at once.</param>
    public record Sound(int Variants = 0, float VolumeDb = 0f, float PitchVar = 0.06f, float MinGap = 0f, int MaxVoices = 4, string Bus = BusSfx, string What = "");

    public static readonly Dictionary<string, Sound> Catalog = new()
    {
        // Weapons
        ["revolver_shot"] = new(2, -2f, 0.07f, 0.02f, 6, What: "Peacemaker shot"),
        ["revolver_cock"] = new(0, -8f, 0.05f, 0.05f, 2, What: "Hammer click (fanning)"),
        ["gun_draw"] = new(0, -7f, 0.05f, 1.2f, 1, What: "Peacemaker drawn from leather"),
        ["gun_spin_holster"] = new(0, -10f, 0.05f, 3.5f, 1, What: "Twirl back into the holster"),
        ["gatling"] = new(2, -8f, 0.1f, 0.045f, 4, What: "Gatling gun burst (Tiny)"),
        ["scattergun"] = new(2, -1f, 0.06f, 0.05f, 3, What: "Scattergun blast"),
        ["throw"] = new(0, -6f, 0.1f, 0.05f, 3, What: "Dynamite thrown"),
        ["fuse"] = new(0, -14f, 0.1f, 0.1f, 3, What: "Fuse sizzle"),
        ["explosion"] = new(2, 0f, 0.08f, 0.06f, 4, What: "Dynamite blast"),
        ["lantern_sizzle"] = new(0, -16f, 0.15f, 0.12f, 2, What: "Holy light burning a zombie"),
        ["lantern_chime"] = new(0, -10f, 0.03f, 0.5f, 1, What: "Lantern lit"),
        // Zombies
        ["zombie_hit"] = new(2, -7f, 0.12f, 0.035f, 5, What: "Bullet into rotten flesh"),
        ["zombie_groan"] = new(4, -9f, 0.12f, 0.6f, 3, What: "Ambient zombie groans"),
        ["zombie_death"] = new(2, -6f, 0.12f, 0.06f, 4, What: "Zombie dies"),
        ["coyote_yelp"] = new(0, -8f, 0.12f, 0.08f, 3, What: "Coyote dies"),
        ["body_fall"] = new(0, -10f, 0.12f, 0.07f, 4, What: "Corpse hits the dirt"),
        ["boss_roar"] = new(0, 0f, 0.04f, 1f, 1, What: "The Undertaker"),
        ["horde_rise"] = new(0, -4f, 0.02f, 2f, 1, Bus: BusSfx, What: "The dead are rising"),
        // Player & pickups
        ["nugget"] = new(0, -12f, 0.15f, 0.04f, 4, What: "Gold nugget"),
        ["coin"] = new(0, -7f, 0.1f, 0.05f, 3, What: "Silver dollar"),
        ["whiskey"] = new(0, -4f, 0.05f, 0.2f, 1, What: "Whiskey gulp"),
        ["horseshoe"] = new(0, -4f, 0.02f, 0.3f, 1, What: "Lucky horseshoe magnet"),
        ["player_hurt"] = new(2, -4f, 0.08f, 0.3f, 1, What: "Gunslinger hurt"),
        ["player_death"] = new(0, -1f, 0.02f, 1f, 1, What: "Gunslinger dies"),
        // Trader
        ["horse_whinny"] = new(0, -6f, 0.05f, 1f, 1, What: "Doc's horses arrive"),
        ["wagon_loop"] = new(0, -8f, 0f, 0f, 1, What: "Stagecoach rolling (loop)"),
        ["cash_register"] = new(0, -6f, 0.03f, 0.1f, 1, BusUi, "Bought something"),
        // UI
        ["level_up"] = new(0, -5f, 0f, 0.2f, 1, BusUi, "Level up"),
        ["ui_click"] = new(0, -10f, 0.05f, 0.04f, 2, BusUi, "Button click"),
        // Ambience (loops)
        ["amb_crickets"] = new(0, -6f, 0f, 0f, 1, BusAmbience, "Night crickets (loop)"),
        ["amb_wind"] = new(0, -14f, 0f, 0f, 1, BusAmbience, "Desert wind (loop)"),
    };

    /// <summary>Debug: mute everything / count what played.</summary>
    public static bool Muted;
    public static int PlayedCount { get; private set; }
    public static int SkippedCount { get; private set; }

    private static SfxPlayer _player;
    private static readonly Dictionary<string, AudioStream[]> _streams = new();
    private static readonly Dictionary<string, double> _lastPlayed = new();

    internal static void Register(SfxPlayer p) => _player = p;

    /// <summary>Create the SFX / UI / Ambience buses (children of Master) if they don't exist.</summary>
    public static void EnsureBuses()
    {
        foreach (var name in new[] { BusSfx, BusUi, BusAmbience })
        {
            if (AudioServer.GetBusIndex(name) >= 0) continue;
            AudioServer.AddBus();
            int i = AudioServer.BusCount - 1;
            AudioServer.SetBusName(i, name);
            AudioServer.SetBusSend(i, "Master");
        }
    }

    public static void SetBusVolume(string bus, float linear)
    {
        int i = AudioServer.GetBusIndex(bus);
        if (i < 0) return;
        AudioServer.SetBusVolumeDb(i, Mathf.LinearToDb(Mathf.Max(linear, 0.0001f)));
        AudioServer.SetBusMute(i, linear <= 0.001f);
    }

    /// <summary>The audio file(s) for a sound name, loaded once. Empty if missing.</summary>
    public static AudioStream[] Streams(string name)
    {
        if (_streams.TryGetValue(name, out var s)) return s;
        var list = new List<AudioStream>();
        if (Catalog.TryGetValue(name, out var def))
        {
            if (def.Variants <= 0) TryLoad($"res://assets/sounds/{name}.ogg", list);
            else for (int i = 1; i <= def.Variants; i++) TryLoad($"res://assets/sounds/{name}_{i}.ogg", list);
        }
        if (list.Count == 0) GD.PushWarning($"Sfx: no audio for '{name}'");
        return _streams[name] = list.ToArray();
    }

    private static void TryLoad(string path, List<AudioStream> list)
    {
        if (ResourceLoader.Exists(path) && GD.Load<AudioStream>(path) is { } s) list.Add(s);
    }

    /// <summary>A looping copy of a sound's stream (for ambience, the wagon...).</summary>
    public static AudioStream Loop(string name)
    {
        var s = Streams(name);
        if (s.Length == 0) return null;
        if (s[0] is AudioStreamOggVorbis ogg)
        {
            var copy = (AudioStreamOggVorbis)ogg.Duplicate();
            copy.Loop = true;
            return copy;
        }
        return s[0];
    }

    /// <summary>Play a sound at a place in the world (3D, quieter with distance).</summary>
    public static void At(string name, Vector3 position, float extraDb = 0f, float pitch = 1f) =>
        Play(name, position, true, extraDb, pitch);

    /// <summary>Play a sound with no position (menus, level-up, things that happen "to you").</summary>
    public static void Ui(string name, float extraDb = 0f, float pitch = 1f) =>
        Play(name, Vector3.Zero, false, extraDb, pitch);

    private static void Play(string name, Vector3 pos, bool positional, float extraDb, float pitch)
    {
        if (Muted || _player == null || !GodotObject.IsInstanceValid(_player)) return;
        if (!Catalog.TryGetValue(name, out var def)) { GD.PushWarning($"Sfx: unknown sound '{name}'"); return; }
        double now = Time.GetTicksMsec() / 1000.0;
        if (def.MinGap > 0f && _lastPlayed.TryGetValue(name, out var last) && now - last < def.MinGap / Mathf.Max(Engine.TimeScale, 0.1))
        {
            SkippedCount++;
            return;
        }
        var streams = Streams(name);
        if (streams.Length == 0) return;
        if (!_player.Play(name, streams[GD.RandRange(0, streams.Length - 1)], def, pos, positional, extraDb, pitch))
        {
            SkippedCount++;
            return;
        }
        _lastPlayed[name] = now;
        PlayedCount++;
    }
}
