namespace GravedustGulch;

/// <summary>Physics layer bits (names are set in project.godot → layer_names).</summary>
public static class Layers
{
    public const uint World = 1;      // layer 1: ground, props, fences, gravestones
    public const uint Player = 2;     // layer 2: the gunslinger
    public const uint Buildings = 4;  // layer 3: building walls & big furniture (camera ignores these)
    public const uint Corpses = 8;    // layer 4: ragdoll corpses (only collide with world/buildings/each other)

    /// <summary>What blocks bullets and line of sight.</summary>
    public const uint Solid = World | Buildings;
}
