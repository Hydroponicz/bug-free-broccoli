using System;
using Godot;

namespace GravedustGulch;

public enum HealthBarMode { OnDamage, Always, Off }

/// <summary>
/// Player options, saved to user://settings.cfg. Edited in the Options menu (and the debug console).
/// To add a setting: add a field, load/save it below, apply it in Apply(), and add a row in OptionsMenu.
/// </summary>
public static class Settings
{
    private const string FilePath = "user://settings.cfg";

    // Controls
    public static float MouseSensitivity = 1f;   // multiplier
    public static bool InvertY;
    // Camera on stops
    public static bool ShoulderCamera = true;     // false = classic high orbit
    public static bool LeftShoulder;
    public static float CameraDistance = 3.6f;    // over-the-shoulder distance, metres
    public static float CameraFov = 72f;
    // Video
    public static bool Fullscreen;
    public static bool VSync = true;
    // Audio: Master plus the SFX / UI / Ambience buses (see Sfx)
    public static float MasterVolume = 0.8f;
    public static float EffectsVolume = 1f;
    public static float MenuVolume = 0.8f;
    public static float AmbienceVolume = 0.6f;
    // Gameplay / feedback
    public static bool DamageNumbers = true;
    public static HealthBarMode HealthBars = HealthBarMode.OnDamage;
    // Corpses
    public static bool Ragdolls = true;
    public static float CorpseLifetime = 30f;      // seconds; 0 = never disappear
    public static int MaxCorpses = 60;

    public static event Action Changed;
    private static bool _loaded;

    public static void LoadOnce()
    {
        if (_loaded) return;
        _loaded = true;
        var cfg = new ConfigFile();
        if (cfg.Load(FilePath) == Error.Ok)
        {
            MouseSensitivity = (float)cfg.GetValue("controls", "mouse_sensitivity", MouseSensitivity);
            InvertY = (bool)cfg.GetValue("controls", "invert_y", InvertY);
            ShoulderCamera = (bool)cfg.GetValue("camera", "shoulder", ShoulderCamera);
            LeftShoulder = (bool)cfg.GetValue("camera", "left_shoulder", LeftShoulder);
            CameraDistance = (float)cfg.GetValue("camera", "distance", CameraDistance);
            CameraFov = (float)cfg.GetValue("camera", "fov", CameraFov);
            Fullscreen = (bool)cfg.GetValue("video", "fullscreen", Fullscreen);
            VSync = (bool)cfg.GetValue("video", "vsync", VSync);
            MasterVolume = (float)cfg.GetValue("audio", "master_volume", MasterVolume);
            EffectsVolume = (float)cfg.GetValue("audio", "effects_volume", EffectsVolume);
            MenuVolume = (float)cfg.GetValue("audio", "menu_volume", MenuVolume);
            AmbienceVolume = (float)cfg.GetValue("audio", "ambience_volume", AmbienceVolume);
            DamageNumbers = (bool)cfg.GetValue("gameplay", "damage_numbers", DamageNumbers);
            HealthBars = (HealthBarMode)(int)cfg.GetValue("gameplay", "health_bars", (int)HealthBars);
            Ragdolls = (bool)cfg.GetValue("corpses", "ragdolls", Ragdolls);
            CorpseLifetime = (float)cfg.GetValue("corpses", "lifetime", CorpseLifetime);
            MaxCorpses = (int)cfg.GetValue("corpses", "max", MaxCorpses);
        }
        Apply();
    }

    public static void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue("controls", "mouse_sensitivity", MouseSensitivity);
        cfg.SetValue("controls", "invert_y", InvertY);
        cfg.SetValue("camera", "shoulder", ShoulderCamera);
        cfg.SetValue("camera", "left_shoulder", LeftShoulder);
        cfg.SetValue("camera", "distance", CameraDistance);
        cfg.SetValue("camera", "fov", CameraFov);
        cfg.SetValue("video", "fullscreen", Fullscreen);
        cfg.SetValue("video", "vsync", VSync);
        cfg.SetValue("audio", "master_volume", MasterVolume);
        cfg.SetValue("audio", "effects_volume", EffectsVolume);
        cfg.SetValue("audio", "menu_volume", MenuVolume);
        cfg.SetValue("audio", "ambience_volume", AmbienceVolume);
        cfg.SetValue("gameplay", "damage_numbers", DamageNumbers);
        cfg.SetValue("gameplay", "health_bars", (int)HealthBars);
        cfg.SetValue("corpses", "ragdolls", Ragdolls);
        cfg.SetValue("corpses", "lifetime", CorpseLifetime);
        cfg.SetValue("corpses", "max", MaxCorpses);
        cfg.Save(FilePath);
    }

    /// <summary>Push the current values into the engine and game systems, then save.</summary>
    public static void ApplyAndSave()
    {
        Apply();
        Save();
    }

    public static void Apply()
    {
        CameraRig.MouseSensitivity = 0.0025f * MouseSensitivity;
        CameraRig.InvertY = InvertY;
        CameraRig.Shoulder = ShoulderCamera;
        CameraRig.ShoulderSide = LeftShoulder ? -1f : 1f;
        CameraRig.ShoulderDistance = CameraDistance;
        CameraRig.ShoulderFov = CameraFov;
        DamageNumber.Enabled = DamageNumbers;

        var wantMode = Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed;
        if (DisplayServer.WindowGetMode() != wantMode &&
            !(wantMode == DisplayServer.WindowMode.Windowed && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Maximized))
            DisplayServer.WindowSetMode(wantMode);
        DisplayServer.WindowSetVsyncMode(VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);

        Sfx.EnsureBuses();
        Sfx.SetBusVolume("Master", MasterVolume);
        Sfx.SetBusVolume(Sfx.BusSfx, EffectsVolume);
        Sfx.SetBusVolume(Sfx.BusUi, MenuVolume);
        Sfx.SetBusVolume(Sfx.BusAmbience, AmbienceVolume);

        Changed?.Invoke();
    }

    public static void ResetToDefaults()
    {
        MouseSensitivity = 1f; InvertY = false;
        ShoulderCamera = true; LeftShoulder = false; CameraDistance = 3.6f; CameraFov = 72f; Fullscreen = false; VSync = true; MasterVolume = 0.8f;
        EffectsVolume = 1f; MenuVolume = 0.8f; AmbienceVolume = 0.6f;
        DamageNumbers = true; HealthBars = HealthBarMode.OnDamage;
        Ragdolls = true; CorpseLifetime = 30f; MaxCorpses = 60;
        ApplyAndSave();
    }
}
