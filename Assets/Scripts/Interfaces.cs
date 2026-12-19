using UnityEngine;

// Implement on any component with state worth saving.
public interface ISaveable
{
    string SaveKey { get; }      // unique per component type on one object, e.g. "vitals"
    string CaptureState();       // return JSON of plain data
    void RestoreState(string json);
}

// Optional. Called after EVERY object has been restored (pass 2),
// so it's safe to resolve references to other objects by ID here.
public interface ISaveablePostLoad
{
    void OnAfterLoad();
}

public interface IInteractable
{
    string Prompt { get; }
    void Interact(GameObject who);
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

// Other components (Memory, Reputation, Crime) implement this to adjust a stance.
public interface IStanceModifier
{
    void Modify(FactionMember other, ref Stance stance);
}