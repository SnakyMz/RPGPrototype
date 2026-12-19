using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Vitals))]
public class MeleeAttacker : MonoBehaviour
{
    [SerializeField] WeaponData weapon;
    [SerializeField] LayerMask hitMask;                 // layers that can be hit (NPC, destructibles...)
    [SerializeField] float originHeight = 1f;           // chest height above the feet
    [SerializeField] string attackTrigger = "Attack";   // leave empty until you have an animation

    public bool IsAttacking { get; private set; }

    public event Action Swung;
    public event Action<IDamageable, DamageInfo> Hit;

    Vitals vitals;
    Animator animator;
    Coroutine routine;
    readonly Collider[] buffer = new Collider[16];
    readonly HashSet<IDamageable> alreadyHit = new();

    void Awake()
    {
        vitals = GetComponent<Vitals>();
        animator = GetComponent<Animator>();
    }

    Vector3 Origin => transform.position + Vector3.up * originHeight;

    // facing: the direction to swing in (flattened here). Returns false if the swing didn't start.
    public bool TryAttack(Vector3 facing)
    {
        if (weapon == null || IsAttacking) return false;
        if (vitals.IsDead || vitals.IsUnconscious) return false;
        if (!vitals.TrySpendStamina(weapon.staminaCost)) return false;

        facing.y = 0f;
        if (facing.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(facing);

        routine = StartCoroutine(Swing());
        return true;
    }

    // Call when loading a save or being interrupted
    public void Cancel()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        IsAttacking = false;
    }

    IEnumerator Swing()
    {
        IsAttacking = true;
        Swung?.Invoke();
        if (animator != null && !string.IsNullOrEmpty(attackTrigger)) animator.SetTrigger(attackTrigger);

        yield return new WaitForSeconds(weapon.windup);

        alreadyHit.Clear();
        float t = 0f;
        while (t < weapon.activeTime)
        {
            HitCheck();
            t += Time.deltaTime;
            yield return null;
        }

        yield return new WaitForSeconds(weapon.recovery);

        IsAttacking = false;
        routine = null;
    }

    void HitCheck()
    {
        Vector3 origin = Origin;
        Vector3 forward = transform.forward;
        Vector3 center = origin + forward * weapon.reach;

        int count = Physics.OverlapSphereNonAlloc(center, weapon.radius, buffer, hitMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var target = buffer[i].GetComponentInParent<IDamageable>();
            if (target == null || ReferenceEquals(target, vitals) || target.IsDead) continue;

            // Arc check, using the nearest point of the collider so big targets work
            Vector3 point = buffer[i].bounds.ClosestPoint(origin);
            Vector3 to = point - origin;
            to.y = 0f;
            if (to.sqrMagnitude > 0.0001f && Vector3.Angle(forward, to) > weapon.arc * 0.5f) continue;

            if (!alreadyHit.Add(target)) continue;   // one hit per target per swing

            var info = new DamageInfo { amount = weapon.damage, source = gameObject, hitPoint = point };
            target.TakeDamage(info);
            Hit?.Invoke(target, info);
        }
    }

    void OnDrawGizmosSelected()
    {
        if (weapon == null) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(Origin + transform.forward * weapon.reach, weapon.radius);
    }
}