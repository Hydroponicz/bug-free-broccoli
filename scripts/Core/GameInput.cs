using Godot;

namespace GravedustGulch;

/// <summary>
/// Registers input actions in code so the project works without hand-editing the Input Map.
/// Keyboard + mouse and gamepad (Steam Deck friendly) are both supported.
/// </summary>
public static class GameInput
{
    public const string MoveForward = "move_forward";
    public const string MoveBack = "move_back";
    public const string MoveLeft = "move_left";
    public const string MoveRight = "move_right";
    public const string Jump = "jump";
    public const string Pause = "pause_game";
    public const string Interact = "interact";
    public const string SwapShoulder = "swap_shoulder";

    private static bool _registered;

    public static void Register()
    {
        if (_registered) return;
        _registered = true;

        AddKeys(MoveForward, Key.W, Key.Up);
        AddKeys(MoveBack, Key.S, Key.Down);
        AddKeys(MoveLeft, Key.A, Key.Left);
        AddKeys(MoveRight, Key.D, Key.Right);
        AddKeys(Jump, Key.Space);
        AddKeys(Pause, Key.Escape, Key.P);
        AddKeys(Interact, Key.E, Key.F);

        AddAxis(MoveForward, JoyAxis.LeftY, -1f);
        AddAxis(MoveBack, JoyAxis.LeftY, 1f);
        AddAxis(MoveLeft, JoyAxis.LeftX, -1f);
        AddAxis(MoveRight, JoyAxis.LeftX, 1f);
        AddButton(Jump, JoyButton.A);
        AddButton(Pause, JoyButton.Start);
        AddButton(Interact, JoyButton.X);
        AddKeys(SwapShoulder, Key.Q);
        AddButton(SwapShoulder, JoyButton.RightStick);
    }

    private static void Ensure(string action)
    {
        if (!InputMap.HasAction(action))
            InputMap.AddAction(action, 0.2f);
    }

    private static void AddKeys(string action, params Key[] keys)
    {
        Ensure(action);
        foreach (var key in keys)
            InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
    }

    private static void AddAxis(string action, JoyAxis axis, float value)
    {
        Ensure(action);
        InputMap.ActionAddEvent(action, new InputEventJoypadMotion { Axis = axis, AxisValue = value });
    }

    private static void AddButton(string action, JoyButton button)
    {
        Ensure(action);
        InputMap.ActionAddEvent(action, new InputEventJoypadButton { ButtonIndex = button });
    }
}
