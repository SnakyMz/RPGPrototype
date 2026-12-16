using UnityEngine;

public interface IInteractable
{
    string Prompt { get; }
    void Interact();
}

public interface IDamageable
{
    bool IsDead { get; }
    void TakeDamage(DamageInfo info);
}

public struct DamageInfo
{
    public float amount;
    public GameObject source;   // who did it, so NPCs can react and remember
    public Vector3 hitPoint;
}