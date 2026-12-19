using System;
using UnityEngine;

[Serializable]
public struct ChestData { public bool opened; }

[RequireComponent(typeof(UniqueId))]
public class Chest : MonoBehaviour, IInteractable, ISaveable
{
    [SerializeField] Animator animator;     // optional

    bool opened;

    public string Prompt => opened ? string.Empty : "Open chest";

    public void Interact(GameObject who)
    {
        if (opened) return;
        SetOpened(true);
        Debug.Log($"{who.name} opened {name}");   // loot comes with the inventory
    }

    void SetOpened(bool value)
    {
        opened = value;
        if (animator != null) animator.SetBool("Open", opened);
    }

    // ISaveable
    public string SaveKey => "chest";
    public string CaptureState() => JsonUtility.ToJson(new ChestData { opened = opened });
    public void RestoreState(string json) => SetOpened(JsonUtility.FromJson<ChestData>(json).opened);
}