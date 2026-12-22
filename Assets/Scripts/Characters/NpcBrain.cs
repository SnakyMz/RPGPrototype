using UnityEngine;

[RequireComponent(typeof(CharacterMotor))]
public class NpcBrain : MonoBehaviour
{
    [SerializeField] Transform target;
    [SerializeField] float stopDistance = 1.5f;
    [SerializeField] float sprintDistance = 6f;
    [SerializeField] LayerMask obstacleMask;
    [SerializeField] float obstacleCheckDistance = 1f;

    // Components
    CharacterMotor motor;

    // Variables
    CharacterCommands commands;

    void Awake()
    {
        motor = GetComponent<CharacterMotor>();
    }

    void Update()
    {
        commands = default;
        commands.aimYaw = transform.eulerAngles.y;

        if (target != null)
        {
            Vector3 toTarget = target.position - transform.position;
            Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);

            if (flat.magnitude > stopDistance)
            {
                commands.move = Vector2.up;
                commands.aimYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                commands.aimPitch = -Mathf.Atan2(toTarget.y, flat.magnitude) * Mathf.Rad2Deg;
                commands.sprint = flat.magnitude > sprintDistance;
                commands.jump = ObstacleAhead();
            }
        }

        motor.Tick(commands);
    }

    bool ObstacleAhead()
    {
        return Physics.Raycast(transform.position + motor.EnvironmentRayOffset, transform.forward, obstacleCheckDistance, obstacleMask);
    }
}