using UnityEngine;

[RequireComponent(typeof(Health))]
public class CharacterDeath : MonoBehaviour
{
    [SerializeField] Behaviour brain;   // PlayerBrain or NpcBrain
    Health health;
    Rigidbody[] bones;

    void Awake()
    {
        health = GetComponent<Health>();
        bones = GetComponentsInChildren<Rigidbody>();
        SetRagdoll(false);
    }

    void OnEnable() => health.Died += Die;
    void OnDisable() => health.Died -= Die;

    void Die()
    {
        brain.enabled = false;
        CharacterMotor motor = GetComponent<CharacterMotor>();
        motor.StopAllCoroutines();
        motor.enabled = false;
        GetComponent<CharacterController>().enabled = false;
        GetComponent<Animator>().enabled = false;
        SetRagdoll(true);
    }

    void SetRagdoll(bool on)
    {
        foreach (Rigidbody bone in bones)
        {
            bone.isKinematic = !on;
            bone.GetComponent<Collider>().enabled = on;
        }
    }
}