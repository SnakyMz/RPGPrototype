using System;
using UnityEngine;

public enum StatType
{
    Health,
    Stamina,
    Energy
}

// Plain data for the save system (Phase 3 wraps this in ISaveable)
[Serializable]
public struct VitalsData
{
    public float health;
    public float stamina;
    public float energy;
    public bool unconscious;
}

public class Vitals : MonoBehaviour, IDamageable, ISaveable
{
    [Header("Stats")]
    public Stat health = new Stat { max = 30f };
    public Stat stamina = new Stat { max = 30f };
    public Stat energy = new Stat { max = 100f };

    [Header("Stamina regeneration")]
    [SerializeField] float staminaRegenPerSec = 1f;
    [SerializeField] float regenDelay = 1f; // pause after spending stamina
    [SerializeField] float energyCostPerStamina = 0.1f; // energy burned per stamina regained

    [Header("Exhaustion")]
    [SerializeField, Range(0f, 1f)] float exhaustRecoverFraction = 0.2f;

    [Header("Energy")]
    [SerializeField] float passiveEnergyDrainPerSec = 0.01f;   // placeholder until GameClock exists

    // ISaveable
    public string SaveKey => "vitals";
    public string CaptureState() => JsonUtility.ToJson(Capture());
    public void RestoreState(string json) => Restore(JsonUtility.FromJson<VitalsData>(json));

    public bool IsDead { get; private set; }
    public bool IsUnconscious { get; private set; }
    public bool IsExhausted { get; private set; }

    public event Action<DamageInfo> Damaged;
    public event Action Died;
    public event Action KnockedOut;
    public event Action WokeUp;

    float regenBlockedUntil;

    void Awake()
    {
        health.Init();
        stamina.Init();
        energy.Init();
    }

    void Update()
    {
        if (IsDead || IsUnconscious) return;

        energy.Add(-passiveEnergyDrainPerSec * Time.deltaTime);

        // Stamina regeneration burns energy
        if (Time.time >= regenBlockedUntil && stamina.Current < stamina.max && energy.Current > 0f)
        {
            float gain = Mathf.Min(staminaRegenPerSec * Time.deltaTime, stamina.max - stamina.Current);
            stamina.Add(gain);
            energy.Add(-gain * energyCostPerStamina);
        }

        if (IsExhausted && stamina.Normalized >= exhaustRecoverFraction) IsExhausted = false;

        if (energy.Current <= 0f)
        {
            IsUnconscious = true;
            KnockedOut?.Invoke();
        }
    }

    public Stat GetStat(StatType type)
    {
        switch (type)
        {
            case StatType.Health:
                return health;
            case StatType.Stamina:
                return stamina;
            case StatType.Energy:
                return energy;
            default:
                return energy;
        }
    }

    // ------------------------------------------------------------ Health

    public void TakeDamage(DamageInfo info)
    {
        if (IsDead) return;
        health.Add(-info.amount);
        Damaged?.Invoke(info);

        if (health.Current <= 0f)
        {
            IsDead = true;
            Died?.Invoke();
        }
    }

    public void Heal(float amount)
    {
        if (!IsDead) health.Add(amount);
    }

    // ------------------------------------------------------------ Stamina

    public bool CanSpendStamina(float cost)
    {
        return !IsDead && !IsUnconscious && stamina.CanAfford(cost);
    }

    // One-off costs (jump, dodge, attack). Returns false if unaffordable.
    public bool TrySpendStamina(float cost)
    {
        if (!CanSpendStamina(cost)) return false;
        stamina.Add(-cost);
        OnStaminaUsed();
        return true;
    }

    // Continuous costs (sprint, swim). Call every frame with a per-second rate.
    public void DrainStamina(float perSecond)
    {
        if (IsDead || IsUnconscious) return;
        stamina.Add(-perSecond * Time.deltaTime);
        OnStaminaUsed();
    }

    void OnStaminaUsed()
    {
        regenBlockedUntil = Time.time + regenDelay;
        if (stamina.Current <= 0f) IsExhausted = true;
    }

    // ------------------------------------------------------------ Energy

    // Sleep and food will call this
    public void RestoreEnergy(float amount)
    {
        energy.Add(amount);
    }

    public void WakeUp()
    {
        // Don't wake someone who has no energy, or they'd fall straight back asleep
        if (!IsUnconscious || energy.Current <= 0f) return;
        IsUnconscious = false;
        WokeUp?.Invoke();
    }

    // ------------------------------------------------------------ Save support

    public VitalsData Capture() => new VitalsData
    {
        health = health.Current,
        stamina = stamina.Current,
        energy = energy.Current,
        unconscious = IsUnconscious,
    };

    public void Restore(VitalsData d)
    {
        health.SetCurrent(d.health);
        stamina.SetCurrent(d.stamina);
        energy.SetCurrent(d.energy);
        IsDead = d.health <= 0f;
        IsUnconscious = d.unconscious;
        IsExhausted = d.stamina <= 0f;
        regenBlockedUntil = 0f;
    }

    // ------------------------------------------------------------ Testing

    [ContextMenu("Test: Take 10 damage")]
    void TestDamage() => TakeDamage(new DamageInfo { amount = 10f });

    [ContextMenu("Test: Drain 20 energy")]
    void TestEnergy() => energy.Add(-20f);
}