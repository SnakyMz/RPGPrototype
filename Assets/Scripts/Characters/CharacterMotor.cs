using System.Collections;
using UnityEngine;

public enum MotionState
{
    Grounded,
    Airborne,
    Swimming
}

[RequireComponent(typeof(CharacterController), typeof(Animator))]
public class CharacterMotor : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] float moveSpeed = 4;
    [SerializeField] float sprintSpeed = 8;
    [SerializeField] float rotateSpeed = 10;
    [SerializeField] float jumpHeight = 1;
    [SerializeField] LayerMask groundMask;
    [SerializeField] float dodgeDistance = 5f;
    [SerializeField] AnimationCurve dodgeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField] float swimDepth = 1.3f;

    [Header("Parkour Settings")]
    [SerializeField] LayerMask environmentScannerMask;
    [SerializeField] float environmentRayForwardLength = 1f;
    [SerializeField] ParkourActionSO[] parkourActions;

    [Header("Vitals Settings")]
    [SerializeField] float sprintAndSwimCost = 1f;
    [SerializeField] float swimmingSprintCost = 2f;
    [SerializeField] float dodgeCost = 4f;
    [SerializeField] float jumpAndParkourCost = 3f;

    // Properties
    public MotionState State { get; private set; } = MotionState.Grounded;
    public Vector3 EnvironmentRayOffset { get; private set; }
    public bool IsCrouching { get; private set; }
    public bool IsUnderwater { get; private set; }
    public bool IsBusy { get; private set; }

    // Components
    CharacterController controller;
    Animator animator;
    WaterVolume currentWater;
    Stamina stamina;

    // Variables
    float verticalVelocity;
    Vector3 lookDirection;
    Vector3 swimVelocity;
    float environmentRayHeightLength = 1f;

    // Hashes
    static readonly int ForwardHash = Animator.StringToHash("Forward");
    static readonly int SideHash = Animator.StringToHash("Side");
    static readonly int GroundedHash = Animator.StringToHash("Grounded");
    static readonly int SwimmingHash = Animator.StringToHash("Swimming");
    static readonly int CrouchHash = Animator.StringToHash("Crouch");
    static readonly int JumpHash = Animator.StringToHash("Jump");

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();
        stamina = GetComponent<Stamina>();
    }

    void Start()
    {
        EnvironmentRayOffset = new Vector3(0, controller.stepOffset, 0);
        foreach (ParkourActionSO action in parkourActions)
        {
            if (environmentRayHeightLength < action.maxHeight)
                environmentRayHeightLength = action.maxHeight;
        }
        environmentRayHeightLength += 0.2f;
    }

    // State management ---------------------------------------------------------------------
    public void Tick(in CharacterCommands c)
    {
        UpdateState();
        if (stamina != null)
        {
            stamina.Tick(Time.deltaTime);
            stamina.RegenBlocked = IsUnderwater;
        }

        if (IsBusy) return;

        // State Tick
        switch (State)
        {
            case MotionState.Grounded:
                Move(c);
                Crouch(c);
                Dodge(c);
                if (!IsBusy) TryJumpOrParkour(c);
                break;
            case MotionState.Airborne:
                Move(c);
                TryJumpOrParkour(c);
                break;
            case MotionState.Swimming:
                Swim(c);
                break;
        }
    }

    void UpdateState()
    {
        if (currentWater != null)
        {
            float surface = currentWater.GetSurfaceY(transform.position);
            float depth = surface - transform.position.y;   // feet to surface

            if (State is not MotionState.Swimming && depth > swimDepth) ChangeState(MotionState.Swimming);
            else if (State is MotionState.Swimming && depth < swimDepth) ChangeState(MotionState.Grounded);
        }

        if (currentWater == null && State is MotionState.Swimming) ChangeState(MotionState.Grounded);
        if (State is MotionState.Swimming) return;

        bool onGround = CheckGround();
        ChangeState(onGround ? MotionState.Grounded : MotionState.Airborne);
        ApplyGravity(onGround);
    }

    void ChangeState(MotionState newState)
    {
        if (State == newState) return;

        // State Exit
        switch (State)
        {
            case MotionState.Swimming:
                animator.SetBool(SwimmingHash, false);
                break;
        }

        // Applying new State
        State = newState;

        // State Enter
        switch (newState)
        {
            case MotionState.Grounded:
                animator.SetBool(GroundedHash, true);
                if (IsCrouching) ReduceColliderSize(true);
                else ReduceColliderSize(false);
                break;

            case MotionState.Airborne:
                animator.SetBool(GroundedHash, false);
                ReduceColliderSize(true);
                break;

            case MotionState.Swimming:
                animator.SetBool(SwimmingHash, true);
                IsCrouching = false;
                animator.SetBool(CrouchHash, false);
                ReduceColliderSize(false);
                swimVelocity = Vector3.zero; // drop any fall/walk momentum
                break;
        }
    }

    // Environment management ---------------------------------------------------------------
    // Industry standard GroundCheck -> Gravity -> Move
    bool CheckGround()
    {
        Vector3 origin = transform.position + Vector3.up * controller.radius;
        float reach = controller.stepOffset + 0.1f;
        return Physics.SphereCast(origin, controller.radius * 0.9f, Vector3.down, out _, reach, groundMask, QueryTriggerInteraction.Ignore);
    }

    void ApplyGravity(bool grounded)
    {
        if (grounded && verticalVelocity < 0f) verticalVelocity = -2f;
        else verticalVelocity += Physics.gravity.y * Time.deltaTime;
    }

    void ReduceColliderSize(bool small)
    {
        if (small)
        {
            controller.height = 1.2f;
            controller.center = new Vector3(0, 0.6f, 0);
        }
        else
        {
            controller.height = 1.7f;
            controller.center = new Vector3(0, 0.9f, 0);
        }
    }

    bool TryStaminaSpend(float amount)
    {
        return stamina == null || stamina.TrySpend(amount);
    }

    // Actions ------------------------------------------------------------------------------
    // 'in' avoids copying the struct and stops the motor from changing the brain's data
    void Move(in CharacterCommands c)
    {
        // Gettting directions
        Vector3 moveDirection = new Vector3(c.move.x, 0, c.move.y);
        Quaternion lookRotation = Quaternion.AngleAxis(c.aimYaw, Vector3.up);
        lookDirection = lookRotation * moveDirection;

        // Setting speed and moving
        bool sprinting = c.sprint && TryStaminaSpend(sprintAndSwimCost * Time.deltaTime);
        float speed = sprinting ? sprintSpeed : moveSpeed;
        speed = IsCrouching ? speed / 2f : speed;
        Vector3 horizontal = lookDirection * speed;
        Vector3 vertical = Vector3.up * verticalVelocity;
        controller.Move((horizontal + vertical) * Time.deltaTime);

        // Stopping animation based on controller velocity for stopping walking against objects
        Vector3 actualVelocity = controller.velocity;
        actualVelocity.y = 0;
        float freedom = lookDirection.magnitude > 0f ? Mathf.Clamp01(actualVelocity.magnitude / lookDirection.magnitude) : 1f;
        float mult = (sprinting ? 2f : 1f) * freedom;

        // Playing animations
        animator.SetFloat(SideHash, c.move.x * mult, 0.1f, Time.deltaTime);
        animator.SetFloat(ForwardHash, c.move.y * mult, 0.1f, Time.deltaTime);

        // Character Rotation based on input and camera
        if (c.move.magnitude > 0 || c.faceAim)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, rotateSpeed * Time.deltaTime);
        }
    }

    void Swim(in CharacterCommands c)
    {
        // Checking underwater state
        float headHeight = controller.center.y + controller.height * 0.5f;
        float depth = currentWater.GetSurfaceY(transform.position) - transform.position.y;
        IsUnderwater = depth > headHeight;

        // Calculating cost and speed
        bool moving = c.move.sqrMagnitude > 0f;
        bool wantsSprint = c.sprint && moving && !IsUnderwater;
        float rate = wantsSprint ? swimmingSprintCost : sprintAndSwimCost;
        bool paid = (!moving && !IsUnderwater) || TryStaminaSpend(rate * Time.deltaTime);
        bool sprinting = wantsSprint && paid;
        float speed = sprinting ? sprintSpeed : moveSpeed;

        // Skyrim style: camera forward is NOT flattened, so pitch = dive/rise
        Vector3 forward = Quaternion.Euler(c.aimPitch, c.aimYaw, 0) * Vector3.forward;
        Vector3 right = Quaternion.AngleAxis(c.aimYaw, Vector3.up) * Vector3.right;
        swimVelocity = (forward * c.move.y + right * c.move.x) * speed;

        // Don't let the player rise out of the water
        float surface = currentWater.GetSurfaceY(transform.position) - swimDepth;
        float allowedVelocity = Mathf.Max((surface - transform.position.y) / Time.deltaTime, -moveSpeed);
        swimVelocity.y = Mathf.Min(swimVelocity.y, allowedVelocity);

        // Playing movement and animations
        controller.Move(swimVelocity * Time.deltaTime);
        animator.SetFloat(ForwardHash, c.move.y, 0.1f, Time.deltaTime);

        // Character Rotation based on input and camera
        if (c.move.magnitude > 0 || c.faceAim)
        {
            Quaternion lookRotation = Quaternion.AngleAxis(c.aimYaw, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, rotateSpeed * Time.deltaTime);
        }
    }

    void Crouch(in CharacterCommands c)
    {
        if (c.crouchToggle)
        {
            IsCrouching = !IsCrouching;
            animator.SetBool(CrouchHash, IsCrouching);
            ReduceColliderSize(IsCrouching);
        }
    }

    void Dodge(in CharacterCommands c)
    {
        if (c.dodge && c.move.sqrMagnitude != 0f && TryStaminaSpend(dodgeCost))
            StartCoroutine(DodgeRoutine(lookDirection));
    }

    IEnumerator DodgeRoutine(Vector3 direction)
    {
        IsBusy = true;
        try
        {
            animator.CrossFadeInFixedTime("Dodging", 0.1f);
            yield return null; // let the Animator begin the transition

            AnimatorStateInfo info = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            float duration = info.length;
            float elapsed = 0f;
            float lastProgress = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float progress = dodgeCurve.Evaluate(Mathf.Clamp01(elapsed / duration));
                Vector3 delta = direction * (dodgeDistance * (progress - lastProgress));
                lastProgress = progress;

                delta += Vector3.up * verticalVelocity * Time.deltaTime;
                controller.Move(delta);
                yield return null;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    void TryJumpOrParkour(in CharacterCommands c)
    {
        if (!c.jump) return;
        if (TryParkour()) return;   // claims the press, pays inside

        if (State is MotionState.Grounded && TryStaminaSpend(jumpAndParkourCost))
        {
            animator.SetTrigger(JumpHash);
            verticalVelocity = Mathf.Sqrt(2 * -Physics.gravity.y * jumpHeight);
        }
    }

    bool TryParkour()
    {
        // Casting a ray from the knee height of the player
        Vector3 rayForwardOrigin = transform.position + EnvironmentRayOffset;
        if (!Physics.Raycast(rayForwardOrigin, transform.forward, out RaycastHit hit, environmentRayForwardLength, environmentScannerMask)) return false;

        // Casting a ray from the top in front of the player
        Vector3 rayHeightOrigin = hit.point + Vector3.up * environmentRayHeightLength;
        if (!Physics.Raycast(rayHeightOrigin, Vector3.down, out RaycastHit heightHit, environmentRayHeightLength, environmentScannerMask)) return false;

        Quaternion targetRotation = Quaternion.LookRotation(-hit.normal);
        float height = heightHit.point.y - transform.position.y;

        // Using Scriptable Objects to use specific animation based on height of the obstacle
        foreach (ParkourActionSO parkourAction in parkourActions)
        {
            if (height >= parkourAction.minHeight && height < parkourAction.maxHeight)
            {
                if (!TryStaminaSpend(jumpAndParkourCost)) return true;
                StartCoroutine(PlayParkourAction(parkourAction, heightHit.point, targetRotation));
                return true;
            }
        }

        return false;
    }

    IEnumerator PlayParkourAction(ParkourActionSO action, Vector3 position, Quaternion targetRotation, float fadeTime = 0.1f)
    {
        IsBusy = true;
        verticalVelocity = 0f;

        try
        {
            animator.applyRootMotion = true;
            controller.enabled = false;
            animator.CrossFadeInFixedTime(action.stateName, fadeTime);
            yield return null; // let the Animator begin the transition

            float duration = animator.GetNextAnimatorStateInfo(0).length;
            bool matched = false;

            float timer = 0f;
            while (timer < duration / animator.speed)
            {
                timer += Time.deltaTime;
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotateSpeed * Time.deltaTime);
                // MatchTarget is ignored while a transition is in progress
                if (!matched && !animator.IsInTransition(0))
                {
                    animator.MatchTarget(position, targetRotation, action.matchBodyPart, new MatchTargetWeightMask(action.weightMaskVector, 0f), action.matchStartTime, action.matchTargetTime);
                    matched = true;
                }
                yield return null;
            }
        }
        finally
        {
            animator.applyRootMotion = false;
            controller.enabled = true;
            IsBusy = false;
        }
    }

    // Triggers -----------------------------------------------------------------------------
    void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent(out WaterVolume w)) currentWater = w;
    }

    void OnTriggerExit(Collider other)
    {
        if (other.TryGetComponent(out WaterVolume w) && w == currentWater) currentWater = null;
    }
}