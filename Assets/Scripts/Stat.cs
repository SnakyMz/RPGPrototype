using System;
using UnityEngine;

[Serializable]
public class Stat
{
    public float max = 30f;
    public float Current { get; private set; }
    public float Normalized => max > 0f ? Current / max : 0f;

    public event Action<float, float> Changed;   // current, max

    public void Init() => SetCurrent(max);

    public void SetCurrent(float value)
    {
        Current = Mathf.Clamp(value, 0f, max);
        Changed?.Invoke(Current, max);
    }

    public void Add(float amount)
    {
        float v = Mathf.Clamp(Current + amount, 0f, max);
        if (Mathf.Approximately(v, Current)) return;
        Current = v;
        Changed?.Invoke(Current, max);
    }

    public bool CanAfford(float amount) => Current >= amount;

    public bool TrySpend(float amount)
    {
        if (!CanAfford(amount)) return false;
        Add(-amount);
        return true;
    }
}