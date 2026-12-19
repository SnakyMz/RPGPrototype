public enum InputMode { None, Player, UI, Dialogue }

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
            case InputMode.Dialogue: Inputs.UI.Enable(); break;
        }
        Mode = mode;
    }
}