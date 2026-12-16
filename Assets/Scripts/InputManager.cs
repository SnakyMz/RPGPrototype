public enum InputMode { None, Player, UI }

[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public static partial class InputManager
{
    public static Inputs Inputs { get; private set; } = new Inputs();
    public static InputMode Mode { get; private set; } = InputMode.None;

    public static void SetMode(InputMode mode)
    {
        if (mode == Mode) return;

        Inputs.Player.Disable();
        Inputs.UI.Disable();

        switch (mode)
        {
            case InputMode.Player: Inputs.Player.Enable(); break;
            case InputMode.UI: Inputs.UI.Enable(); break;
        }
        Mode = mode;
    }
}