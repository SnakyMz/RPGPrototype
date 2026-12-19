using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class FactionRelation
{
    public FactionDefinition from;      // the observer
    public FactionDefinition to;        // who they're looking at
    public Stance stance;
}

[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
[CreateAssetMenu(menuName = "NPC/Faction Table")]
public partial class FactionTable : ScriptableObject
{
    public List<FactionDefinition> factions = new();
    public List<FactionRelation> relations = new();

    // Must live at Assets/Resources/FactionTable.asset
    static FactionTable instance;
    public static FactionTable Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<FactionTable>("FactionTable");
                if (instance == null) Debug.LogError("Create a FactionTable asset at Assets/Resources/FactionTable.");
            }
            return instance;
        }
    }

    Dictionary<(string, string), Stance> relationMap;
    Dictionary<string, FactionDefinition> byId;

    void OnValidate() { relationMap = null; byId = null; }

    void Build()
    {
        relationMap = new();
        byId = new();

        foreach (var f in factions)
            if (f != null) byId[f.id] = f;

        foreach (var r in relations)
        {
            if (r.from == null || r.to == null) continue;
            var key = (r.from.id, r.to.id);
            if (relationMap.ContainsKey(key))
                Debug.LogWarning($"Duplicate relation {r.from.id} -> {r.to.id}. The last one wins.", this);
            relationMap[key] = r.stance;
        }
    }

    public FactionDefinition Find(string id)
    {
        if (byId == null) Build();
        return byId.TryGetValue(id, out var f) ? f : null;
    }

    // How faction 'a' regards faction 'b'
    public Stance Get(FactionDefinition a, FactionDefinition b)
    {
        if (relationMap == null) Build();
        if (relationMap.TryGetValue((a.id, b.id), out var s)) return s;
        if (a == b) return Stance.Ally;
        return a.defaultStance;
    }

    // Strongest opinion wins; on a tie, the more hostile one.
    public Stance Combine(IReadOnlyList<FactionDefinition> mine, IReadOnlyList<FactionDefinition> theirs)
    {
        if (mine.Count == 0 || theirs.Count == 0) return Stance.Neutral;

        Stance best = Stance.Neutral;
        int bestStrength = -1;

        foreach (var a in mine)
        {
            foreach (var b in theirs)
            {
                Stance s = Get(a, b);
                int strength = Mathf.Abs((int)s);
                if (strength > bestStrength || (strength == bestStrength && s < best))
                {
                    best = s;
                    bestStrength = strength;
                }
            }
        }
        return best;
    }
}