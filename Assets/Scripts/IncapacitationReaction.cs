using UnityEngine;

[RequireComponent(typeof(Vitals))]
public class IncapacitationReaction : MonoBehaviour, ISaveablePostLoad
{
    [Tooltip("Switched off while dead or unconscious (NPC brain, perception, NavMeshAgent...).")]
    [SerializeField] Behaviour[] disableWhenDown;

    [Header("Animator (leave empty to skip)")]
    [SerializeField] string deadBool = "Dead";
    [SerializeField] string unconsciousBool = "Unconscious";

    [Header("Ragdoll (optional)")]
    [SerializeField] bool useRagdoll;
    [SerializeField] CharacterController controllerToDisable;

    Vitals vitals;
    Animator animator;
    Rigidbody[] ragdollBodies;
    Collider[] ragdollColliders;

    void Awake()
    {
        vitals = GetComponent<Vitals>();
        animator = GetComponent<Animator>();

        if (useRagdoll)
        {
            var bodies = new System.Collections.Generic.List<Rigidbody>();
            var cols = new System.Collections.Generic.List<Collider>();
            foreach (var rb in GetComponentsInChildren<Rigidbody>(true))
            {
                if (rb.gameObject == gameObject) continue;    // only the bone bodies
                bodies.Add(rb);
                var c = rb.GetComponent<Collider>();
                if (c != null) cols.Add(c);
            }
            ragdollBodies = bodies.ToArray();
            ragdollColliders = cols.ToArray();
            SetRagdoll(false);
        }
    }

    void OnEnable()
    {
        vitals.Died += Apply;
        vitals.KnockedOut += Apply;
        vitals.WokeUp += Apply;
    }

    void OnDisable()
    {
        vitals.Died -= Apply;
        vitals.KnockedOut -= Apply;
        vitals.WokeUp -= Apply;
    }

    // Safe to call any number of times. It always matches the current Vitals state.
    void Apply()
    {
        bool down = vitals.IsDead || vitals.IsUnconscious;

        foreach (var b in disableWhenDown)
            if (b != null) b.enabled = !down;

        SetBool(deadBool, vitals.IsDead);
        SetBool(unconsciousBool, vitals.IsUnconscious && !vitals.IsDead);

        if (useRagdoll) SetRagdoll(down);
    }

    void SetRagdoll(bool on)
    {
        if (animator != null) animator.enabled = !on;
        if (controllerToDisable != null) controllerToDisable.enabled = !on;

        foreach (var rb in ragdollBodies) rb.isKinematic = !on;
        foreach (var c in ragdollColliders) c.enabled = on;
    }

    void SetBool(string param, bool value)
    {
        if (animator == null || string.IsNullOrEmpty(param)) return;
        foreach (var p in animator.parameters)
            if (p.name == param) { animator.SetBool(param, value); return; }
    }

    // After a load, Vitals was restored silently, so re-sync the visuals
    public void OnAfterLoad() => Apply();
}