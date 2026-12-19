using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;

[System.Serializable]
public struct PlayerData
{
    public Vector3 position;
    public float yaw;
    public bool fpp;
    public bool crouching;
}

public enum MotionState
{
    Grounded,
    Airborne,
    Swimming
}

[RequireComponent(typeof(Vitals), typeof(UniqueId), typeof(Interactor))]
[RequireComponent(typeof(FactionMember))]
public class Player : MonoBehaviour, ISaveable, ISaveablePostLoad
{
    [Header("Camera Settings")]
    [SerializeField] CinemachineCamera fppCamera;
    [SerializeField] CinemachineCamera tppCamera;

    [Header("Movement Settings")]
    [SerializeField] float moveSpeed = 4;
    [SerializeField] float sprintSpeed = 8;
    [SerializeField] float rotateSpeed = 10;
    [SerializeField] float jumpHeight = 1;
    [SerializeField] LayerMask groundMask;

    [Header("Swim Settings")]
    [SerializeField] float swimEnterDepth = 1.3f;   // start swimming when water is deeper than this
    [SerializeField] float swimExitDepth = 0.9f;    // stop swimming when shallower than this
    [SerializeField] float swimFloatOffset = 1.3f;  // feet this far below surface while floating
    [SerializeField] float underwaterDepth = 1.5f;  // deeper than this costs more stamina

    [Header("Dodge Settings")]
    [SerializeField] float dodgeDistance = 5f;
    [SerializeField] AnimationCurve dodgeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Parkour Settings")]
    [SerializeField] LayerMask environmentScannerMask;
    [SerializeField] Vector3 environmentRayOffset = new Vector3(0, 0.25f, 0);
    [SerializeField] float environmentRayForwardLength = 1f;
    [SerializeField] float environmentRayHeightLength = 5f;
    [SerializeField] ParkourActionSO[] parkourActions;

    [Header("Stamina Costs")]
    [SerializeField] float sprintStaminaCost = 1f;     // per second
    [SerializeField] float swimStaminaCost = 1f;       // per second
    [SerializeField] float underwaterStaminaCost = 2f; // per second
    [SerializeField] float dodgeStaminaCost = 3f;
    [SerializeField] float parkourStaminaCost = 2f;
    [SerializeField, Range(0.1f, 1f)] float exhaustedSwimMultiplier = 0.5f;

    MotionState motionState = MotionState.Grounded;
    WaterVolume currentWater;
    Inputs.PlayerActions inputs;
    CharacterController controller;
    Animator animator;
    Transform cameraTransform;

    Vector2 moveInput;
    Vector3 lookDirection;
    Vector3 swimVelocity;
    float verticalVelocity;
    Vitals vitals;
    Interactor interactor;

    bool isFPP = false;
    bool isCrouching = false;
    bool isSprinting = false;
    bool inAction = false;

    void OnValidate()
    {
        // Floating must stay deeper than the exit depth, or you'd flicker out of swimming
        if (swimFloatOffset <= swimExitDepth) swimFloatOffset = swimExitDepth + 0.1f;
        if (swimEnterDepth < swimExitDepth) swimEnterDepth = swimExitDepth;
    }

    void Awake()
    {
        inputs = InputManager.Inputs.Player;
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();
        cameraTransform = Camera.main.transform;
        interactor = GetComponent<Interactor>();
    }

    void Start()
    {
        InputManager.SetMode(InputMode.Player);
    }

    void Update()
    {
        ToggleCamera();
        GetInputs();

        UpdateState();      // decides Grounded / Airborne / Swimming
        ApplyGravity();
        DrainStamina();
        interactor.Blocked = inAction;

        if (inAction) return;

        switch (motionState)
        {
            case MotionState.Grounded:
                Move();
                Crouch();
                Dodge();
                Parkour();
                break;

            case MotionState.Airborne:
                Move();
                Parkour();
                break;

            case MotionState.Swimming:
                Swim();
                break;
        }
    }

    // ---------------------------------------------------------------- Input

    void GetInputs()
    {
        moveInput = inputs.Move.ReadValue<Vector2>();
        isSprinting = inputs.Sprint.IsPressed() && moveInput.y >= 0.5f && !vitals.IsExhausted;
    }

    void ToggleCamera()
    {
        if (inputs.Camera.WasPerformedThisFrame()) SetCamera(!isFPP);
    }

    void SetCamera(bool fpp)
    {
        isFPP = fpp;
        fppCamera.Priority = isFPP ? 2 : 1;
        tppCamera.Priority = isFPP ? 1 : 2;
    }

    // ---------------------------------------------------------------- State

    // Single place that decides the state. Always goes through ChangeState.
    void UpdateState()
    {
        MotionState next;

        if (ShouldSwim()) next = MotionState.Swimming;
        else next = IsOnGround() ? MotionState.Grounded : MotionState.Airborne;

        ChangeState(next);
    }

    float GetWaterDepth()
    {
        if (currentWater == null) return 0f;
        return currentWater.GetSurfaceY(transform.position) - transform.position.y;   // feet to surface
    }

    // Hysteresis: enter deeper than we exit, so the boundary doesn't flicker
    bool ShouldSwim()
    {
        if (currentWater == null) return false;
        float depth = GetWaterDepth();
        return motionState == MotionState.Swimming ? depth > swimExitDepth : depth > swimEnterDepth;
    }

    bool IsOnGround()
    {
        Vector3 origin = transform.position + Vector3.up * controller.radius;
        float reach = controller.stepOffset + 0.1f;
        return Physics.SphereCast(origin, controller.radius * 0.9f, Vector3.down, out _, reach, groundMask, QueryTriggerInteraction.Ignore);
    }

    void ChangeState(MotionState newState)
    {
        if (motionState == newState) return;

        // Exit
        switch (motionState)
        {
            case MotionState.Swimming:
                animator.SetBool("Swimming", false);
                break;
        }

        motionState = newState;

        // Enter
        switch (newState)
        {
            case MotionState.Grounded:
                animator.SetBool("Grounded", true);
                ReduceColliderSize(isCrouching);
                break;

            case MotionState.Airborne:
                animator.SetBool("Grounded", false);
                ReduceColliderSize(true);
                break;

            case MotionState.Swimming:
                animator.SetBool("Swimming", true);
                isCrouching = false;
                animator.SetBool("Crouch", false);
                ReduceColliderSize(false);
                swimVelocity = Vector3.zero;
                verticalVelocity = 0f;      // drop fall momentum
                break;
        }
    }

    void ApplyGravity()
    {
        if (motionState == MotionState.Swimming) return;

        if (motionState == MotionState.Grounded && verticalVelocity < 0f) verticalVelocity = -2f;
        else verticalVelocity += Physics.gravity.y * Time.deltaTime;
    }

    // ---------------------------------------------------------------- Movement

    void Move()
    {
        Vector3 moveDirection = new Vector3(moveInput.x, 0, moveInput.y);
        Quaternion lookRotation = Quaternion.AngleAxis(cameraTransform.eulerAngles.y, Vector3.up);
        lookDirection = lookRotation * moveDirection;
        Vector3 velocity = lookDirection + Vector3.up * verticalVelocity;
        float speed = isSprinting ? sprintSpeed : moveSpeed;
        speed = isCrouching ? speed / 2f : speed;
        controller.Move(velocity * speed * Time.deltaTime);

        Vector3 actualVelocity = controller.velocity;
        actualVelocity.y = 0;
        float freedom = lookDirection.magnitude > 0f ? Mathf.Clamp01(actualVelocity.magnitude / lookDirection.magnitude) : 1f;
        float mult = (isSprinting ? 2f : 1f) * freedom;

        animator.SetFloat("Side", moveInput.x * mult, 0.1f, Time.deltaTime);
        animator.SetFloat("Forward", moveInput.y * mult, 0.1f, Time.deltaTime);

        if (moveInput.magnitude > 0 || isFPP)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, rotateSpeed * Time.deltaTime);
        }
    }

    void Crouch()
    {
        if (inputs.Stealth.WasPerformedThisFrame())
        {
            isCrouching = !isCrouching;
            animator.SetBool("Crouch", isCrouching);
            ReduceColliderSize(isCrouching);
        }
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

    void Swim()
    {
        // Skyrim style: camera forward is NOT flattened, so pitch = dive/rise
        float speed = vitals.IsExhausted ? moveSpeed * exhaustedSwimMultiplier : moveSpeed;
        swimVelocity = (cameraTransform.forward * moveInput.y + cameraTransform.right * moveInput.x) * speed;

        // Don't let the player rise out of the water
        float maxY = currentWater.GetSurfaceY(transform.position) - swimFloatOffset;
        float allowedVelocity = Mathf.Max((maxY - transform.position.y) / Time.deltaTime, -speed);
        swimVelocity.y = Mathf.Min(swimVelocity.y, allowedVelocity);

        controller.Move(swimVelocity * Time.deltaTime);
        animator.SetFloat("Forward", moveInput.y, 0.1f, Time.deltaTime);

        if (moveInput.magnitude > 0 || isFPP)
        {
            Quaternion lookRotation = Quaternion.AngleAxis(cameraTransform.eulerAngles.y, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, rotateSpeed * Time.deltaTime);
        }
    }

    void Dodge()
    {
        if (inputs.Dodge.WasPerformedThisFrame() && moveInput.magnitude != 0 && vitals.TrySpendStamina(dodgeStaminaCost))
        {
            StartCoroutine(DodgeRoutine(lookDirection));
        }
    }

    IEnumerator DodgeRoutine(Vector3 direction)
    {
        inAction = true;
        animator.SetTrigger("Dodge");

        float elapsed = 0f;
        float lastProgress = 0f;
        float duration = animator.GetCurrentAnimatorStateInfo(0).length;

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

        inAction = false;
    }

    void Parkour()
    {
        if (!inputs.Jump.WasPerformedThisFrame()) return;
        if (!vitals.CanSpendStamina(parkourStaminaCost)) return;

        if (TryParkour()) return;   // TryParkour spends the stamina itself

        if (motionState == MotionState.Grounded && vitals.TrySpendStamina(parkourStaminaCost))
        {
            animator.SetTrigger("Jump");
            verticalVelocity = Mathf.Sqrt(-Physics.gravity.y * jumpHeight);
        }
    }

    bool TryParkour()
    {
        Vector3 rayForwardOrigin = transform.position + environmentRayOffset;
        if (!Physics.Raycast(rayForwardOrigin, transform.forward, out RaycastHit hit, environmentRayForwardLength, environmentScannerMask)) return false;

        Vector3 rayHeightOrigin = hit.point + Vector3.up * environmentRayHeightLength;
        if (!Physics.Raycast(rayHeightOrigin, Vector3.down, out RaycastHit heightHit, environmentRayHeightLength, environmentScannerMask)) return false;

        Quaternion targetRotation = Quaternion.LookRotation(-hit.normal);

        foreach (ParkourActionSO parkourAction in parkourActions)
        {
            float height = heightHit.point.y - transform.position.y;
            if (height >= parkourAction.minHeight && height < parkourAction.maxHeight)
            {
                StartCoroutine(PlayParkourAction(parkourAction, heightHit.point, targetRotation));
                vitals.TrySpendStamina(parkourStaminaCost);
                return true;
            }
        }

        return false;
    }

    IEnumerator PlayParkourAction(ParkourActionSO action, Vector3 position, Quaternion targetRotation, float fadeTime = 0.1f)
    {
        inAction = true;
        animator.applyRootMotion = true;
        controller.enabled = false;

        try
        {
            animator.CrossFadeInFixedTime(action.name, fadeTime);
            yield return null;

            float duration = animator.GetNextAnimatorStateInfo(0).length;
            bool matched = false;

            float timer = 0f;
            while (timer < duration / animator.speed)
            {
                timer += Time.deltaTime;
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotateSpeed * Time.deltaTime);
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
            inAction = false;
        }
    }

    // Continuous costs only. Regeneration now lives in Vitals.
    void DrainStamina()
    {
        if (motionState == MotionState.Swimming)
        {
            if (GetWaterDepth() > underwaterDepth) vitals.DrainStamina(underwaterStaminaCost);
            else if (controller.velocity.magnitude > 0.1f) vitals.DrainStamina(swimStaminaCost);
        }
        else if (isSprinting)
        {
            vitals.DrainStamina(sprintStaminaCost);
        }
    }

    // ---------------------------------------------------------------- Triggers

    void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent(out WaterVolume w)) currentWater = w;
    }

    void OnTriggerExit(Collider other)
    {
        // Only clear the reference. UpdateState() handles leaving the swim state.
        if (other.TryGetComponent(out WaterVolume w) && w == currentWater) currentWater = null;
    }

    // ---------------------------------------------------------------- Saving

    public string SaveKey => "player";

    public string CaptureState() => JsonUtility.ToJson(new PlayerData
    {
        position = transform.position,
        yaw = transform.eulerAngles.y,
        fpp = isFPP,
        crouching = isCrouching,
    });

    public void RestoreState(string json)
    {
        DialogueSession.End();

        var d = JsonUtility.FromJson<PlayerData>(json);

        // Cancel anything in progress (dodge, parkour)
        StopAllCoroutines();
        inAction = false;
        animator.applyRootMotion = false;

        // A CharacterController overrides transform changes unless it's disabled
        controller.enabled = false;
        transform.SetPositionAndRotation(d.position, Quaternion.Euler(0f, d.yaw, 0f));
        controller.enabled = true;

        verticalVelocity = 0f;
        swimVelocity = Vector3.zero;
        currentWater = null;       // the trigger callbacks re-detect water after the move

        isCrouching = d.crouching;
        animator.SetBool("Crouch", isCrouching);
        ReduceColliderSize(isCrouching);
        SetCamera(d.fpp);
    }

    // Runs after all objects are restored, so Vitals is already correct
    public void OnAfterLoad()
    {
        bool incapacitated = vitals.IsDead || vitals.IsUnconscious;
        InputManager.SetMode(incapacitated ? InputMode.None : InputMode.Player);
    }

    // ---------------------------------------------------------------- Enable/Disable

    void OnEnable()
    {
        vitals = GetComponent<Vitals>();
        vitals.Died += OnDied;
        vitals.KnockedOut += OnKnockedOut;
        vitals.WokeUp += OnWokeUp;
        SaveManager.RegisterBlocker(SaveBlocker);
    }

    void OnDisable()
    {
        vitals.Died -= OnDied;
        vitals.KnockedOut -= OnKnockedOut;
        vitals.WokeUp -= OnWokeUp;
        SaveManager.UnregisterBlocker(SaveBlocker);
    }

    string SaveBlocker()
    {
        if (vitals.IsDead) return "You are dead.";
        if (inAction) return "You can't save in the middle of an action.";
        if (motionState == MotionState.Airborne) return "You can't save while in the air.";
        if (DialogueSession.Active) return "You can't save during a conversation.";
        return null;
    }

    // ---------------------------------------------------------------- Events

    void OnDied()
    {
        Debug.Log("Player died");
        InputManager.SetMode(InputMode.None);   // placeholder until we have a death sequence
    }

    void OnKnockedOut()
    {
        Debug.Log("Player fell unconscious");
        InputManager.SetMode(InputMode.None);
    }

    void OnWokeUp() => InputManager.SetMode(InputMode.Player);
}