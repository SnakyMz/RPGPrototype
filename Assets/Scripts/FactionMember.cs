using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct FactionData { public string[] factions; }

[RequireComponent(typeof(UniqueId))]
public class FactionMember : MonoBehaviour, ISaveable
{
    [Tooltip("Starting memberships. At runtime the live list is saved instead.")]
    [SerializeField] List<FactionDefinition> startingFactions = new();

    readonly List<FactionDefinition> memberships = new();
    IStanceModifier[] modifiers;

    public IReadOnlyList<FactionDefinition> Factions => memberships;

    // What others see. Same as the real list for now; disguises will change this later.
    public IReadOnlyList<FactionDefinition> PerceivedFactions => memberships;

    public event Action Changed;

    void Awake()
    {
        foreach (var f in startingFactions)
            if (f != null && !memberships.Contains(f)) memberships.Add(f);

        modifiers = GetComponents<IStanceModifier>();
    }

    // ------------------------------------------------------------ Membership

    public bool IsMemberOf(FactionDefinition f) => memberships.Contains(f);

    public void Join(FactionDefinition f)
    {
        if (f == null || memberships.Contains(f)) return;
        memberships.Add(f);
        Changed?.Invoke();
    }

    public void Leave(FactionDefinition f)
    {
        if (memberships.Remove(f)) Changed?.Invoke();
    }

    // ------------------------------------------------------------ The query

    public Stance GetStance(FactionMember other)
    {
        if (other == null) return Stance.Neutral;
        if (other == this) return Stance.Ally;

        Stance s = FactionTable.Instance.Combine(memberships, other.PerceivedFactions);

        foreach (var m in modifiers) m.Modify(other, ref s);
        return s;
    }

    public bool IsEnemy(FactionMember other) => GetStance(other) == Stance.Enemy;
    public bool WantsToAvoid(FactionMember other) => GetStance(other) <= Stance.Wary;
    public bool IsFriendly(FactionMember other) => GetStance(other) >= Stance.Friendly;

    // ------------------------------------------------------------ Saving

    public string SaveKey => "factions";

    public string CaptureState()
    {
        var ids = new string[memberships.Count];
        for (int i = 0; i < ids.Length; i++) ids[i] = memberships[i].id;
        return JsonUtility.ToJson(new FactionData { factions = ids });
    }

    public void RestoreState(string json)
    {
        var d = JsonUtility.FromJson<FactionData>(json);
        memberships.Clear();

        foreach (var id in d.factions)
        {
            var f = FactionTable.Instance.Find(id);
            if (f != null) memberships.Add(f);
            else Debug.LogWarning($"Saved faction '{id}' no longer exists.", this);
        }
        Changed?.Invoke();
    }

    // ------------------------------------------------------------ Testing (remove later)

    [SerializeField] FactionMember debugTarget;

    [ContextMenu("Test: Log stance toward target")]
    void LogStance()
    {
        if (debugTarget == null) { Debug.Log("Assign Debug Target first."); return; }
        Debug.Log($"{name} -> {debugTarget.name}: {GetStance(debugTarget)}   |   reverse: {debugTarget.GetStance(this)}");
    }
}