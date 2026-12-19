using System;
using UnityEngine;

[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public static partial class DialogueSession
{
    public static bool Active { get; private set; }
    public static GameObject Speaker { get; private set; }     // who is being talked to
    public static GameObject Listener { get; private set; }    // who started it

    public static event Action<GameObject, GameObject> Started;
    public static event Action Ended;

    public static void Begin(GameObject speaker, GameObject listener)
    {
        if (Active) return;
        Active = true;
        Speaker = speaker;
        Listener = listener;
        InputManager.SetMode(InputMode.Dialogue);
        Started?.Invoke(speaker, listener);
    }

    public static void End()
    {
        if (!Active) return;
        Active = false;
        Speaker = Listener = null;
        InputManager.SetMode(InputMode.Player);
        Ended?.Invoke();
    }
}