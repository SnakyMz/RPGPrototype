using UnityEngine;

public class Npc : MonoBehaviour, IInteractable
{
    [SerializeField] string displayName = "Npc";

    public string Prompt => $"Talk to {displayName}";

    public void Interact(GameObject who)
    {
        Debug.Log($"{who.name} is talking to {displayName}");
        DialogueSession.Begin(gameObject, who);
    }
}