using UnityEngine;
using UnityEngine.InputSystem;

public class SaveTester : MonoBehaviour
{
    void Update()
    {
        var k = Keyboard.current;
        if (k == null) return;
        if (k.f5Key.wasPressedThisFrame) SaveManager.Save(0);
        if (k.f9Key.wasPressedThisFrame) SaveManager.Load(0);
        if (k.escapeKey.wasPressedThisFrame && DialogueSession.Active) DialogueSession.End();
    }
}