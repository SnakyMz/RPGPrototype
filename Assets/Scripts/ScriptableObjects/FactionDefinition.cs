using UnityEngine;

public enum Stance
{
    Enemy = -2,     // attack on sight
    Wary = -1,      // avoid, flee, refuse service
    Neutral = 0,
    Friendly = 1,
    Ally = 2,
}

[CreateAssetMenu(menuName = "NPC/Faction")]
public class FactionDefinition : ScriptableObject
{
    [Tooltip("Stable ID used in save files. Never change it once saves exist.")]
    public string id;
    public string displayName;
    [Tooltip("Stance toward factions with no authored relation.")]
    public Stance defaultStance = Stance.Neutral;

    void OnValidate()
    {
        if (string.IsNullOrEmpty(id)) id = name;
        if (string.IsNullOrEmpty(displayName)) displayName = name;
    }
}