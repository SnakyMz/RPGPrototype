using System;
using UnityEngine;
using UnityEngine.Rendering.VirtualTexturing;

public class Health : MonoBehaviour
{
    [SerializeField] float max = 20f;

    public float Current { get; private set; }
    public float Max => max;
    public bool IsDead => Current <= 0f;

    public event Action Changed;
    public event Action Died;

    void Awake()
    {
        Current = max;
    }

    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f) return;
        Current = Mathf.Max(0f, Current - amount);
        Changed?.Invoke();
        if (IsDead) Died?.Invoke();
    }

    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f) return;
        Current = Mathf.Min(max, Current + amount);
        Changed?.Invoke();
    }
}