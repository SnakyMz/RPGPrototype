using UnityEngine;

public static class InputManager
{
    public static Inputs Inputs { get; private set; }

    // Runs first, so static state is clean even with Domain Reload disabled
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Inputs = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        Inputs = new Inputs();
        Inputs.Player.Enable();
        Application.quitting += Shutdown;
    }

    static void Shutdown()
    {
        Application.quitting -= Shutdown;
        Inputs?.Dispose();
        Inputs = null;
    }
}