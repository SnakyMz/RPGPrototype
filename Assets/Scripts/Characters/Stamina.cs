using UnityEngine;

public class Stamina : MonoBehaviour
{
    [SerializeField] float max = 20f;
    [SerializeField] float regenPerSecond = 2f;
    [SerializeField] float regenDelay = 1f;
    [SerializeField] float debugStamina;
    float regenTimer;

    // Properties
    public float Current { get; private set; }
    public bool RegenBlocked { get; set; }
    public float Max => max;

    void Awake()
    {
        Current = max;
    }

    public bool TrySpend(float amount)
    {
        if (Current < amount) return false;
        Current -= amount;
        regenTimer = regenDelay;
        return true;
    }

    public void Tick(float dt)
    {
        debugStamina = Current; // temporary
        if (regenTimer > 0f)
        {
            regenTimer -= dt;
            return;
        }
        if (RegenBlocked) return;
        Current = Mathf.Min(max, Current + regenPerSecond * dt);
    }
}