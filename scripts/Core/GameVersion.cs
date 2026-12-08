using Godot;

namespace GravedustGulch;

/// <summary>Game version, read from Project Settings → Application → Config → Version.</summary>
public static class GameVersion
{
    public static string Current => ProjectSettings.GetSetting("application/config/version", "0.0.0").AsString();
}
