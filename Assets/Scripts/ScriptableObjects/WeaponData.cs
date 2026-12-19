using UnityEngine;

[CreateAssetMenu(menuName = "Combat/Weapon")]
public class WeaponData : ScriptableObject
{
    public string displayName = "Fists";
    public float damage = 10f;
    public float staminaCost = 3f;

    [Header("Hit shape (a sphere in front of the body)")]
    public float reach = 1.0f;                 // distance from the body to the sphere centre
    public float radius = 0.8f;
    [Range(30f, 360f)] public float arc = 120f; // total horizontal angle that can be hit

    [Header("Timing (seconds)")]
    public float windup = 0.25f;
    public float activeTime = 0.15f;
    public float recovery = 0.35f;
}