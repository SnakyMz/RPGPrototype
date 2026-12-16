using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

public enum MotionState
{
    Grounded,
    Airborne,
    Swimming
}

public class Player : MonoBehaviour
{
    [Header("Camera Settings")]
    [SerializeField] CinemachineCamera fppCamera;
    [SerializeField] CinemachineCamera tppCamera;

    [Header("Interaction Settings")]
    [SerializeField] TMP_Text interactionText;
    [SerializeField] float interactionRange = 3f;
    [SerializeField] float interactAimRadius = 0.15f;
    [SerializeField] LayerMask interactionLayerMask;
    [SerializeField] Transform interactRayOrigin;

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

    [Header("Attributes")]
    [SerializeField] int maxHealth = 30;
    [SerializeField] Image healthBar;
    [SerializeField] int maxStamina = 30;
    [SerializeField] Image staminaBar;
    [SerializeField] float staminaRegeneration = 1f;
    [SerializeField] float sprintStaminaCost = 1f;
    [SerializeField] float swimStaminaCost = 1f;
    [SerializeField] float underwaterStaminaCost = 2f;
    [SerializeField] float dodgeStaminaCost = 3f;
    [SerializeField] float parkourStaminaCost = 2f;

    MotionState motionState = MotionState.Grounded;
    IInteractable interactable;
    WaterVolume currentWater;
    Inputs.PlayerActions inputs;
    CharacterController controller;
    Animator animator;
    Transform cameraTransform;

    Vector2 moveInput;
    Vector3 lookDirection;
    Vector3 swimVelocity;
    float verticalVelocity;
    float health;
    float stamina;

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
    }

    void Start()
    {
        InputManager.SetMode(InputMode.Player);
        interactionText.text = string.Empty;
        health = maxHealth;
        stamina = maxStamina;
        UpdateHealth(0);
        UpdateStamina(0);
    }

    void Update()
    {
        ToggleCamera();
        GetInputs();

        UpdateState();      // decides Grounded / Airborne / Swimming
        ApplyGravity();
        HandleStamina();
        UpdateInteraction();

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
        isSprinting = inputs.Sprint.IsPressed() && moveInput.y >= 0.5f && stamina > 0;
    }

    void ToggleCamera()
    {
        if (inputs.Camera.WasPerformedThisFrame())
        {
            isFPP = !isFPP;
            fppCamera.Priority = isFPP ? 2 : 1;
            tppCamera.Priority = isFPP ? 1 : 2;
        }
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

    // ---------------------------------------------------------------- Stamina use

    // Continuous costs and regeneration. (Moves to Vitals in Phase 2.)
    void HandleStamina()
    {
        if (motionState == MotionState.Swimming)
        {
            if (GetWaterDepth() > underwaterDepth) UpdateStamina(-underwaterStaminaCost * Time.deltaTime);
            else if (controller.velocity.magnitude > 0.1f) UpdateStamina(-swimStaminaCost * Time.deltaTime);
            else UpdateStamina(staminaRegeneration * Time.deltaTime);
        }
        else if (isSprinting) UpdateStamina(-sprintStaminaCost * Time.deltaTime);
        else UpdateStamina(staminaRegeneration * Time.deltaTime);
    }

    // ---------------------------------------------------------------- Interaction

    void UpdateInteraction()
    {
        interactable = null;

        if (Physics.SphereCast(interactRayOrigin.position, interactAimRadius, cameraTransform.forward, out RaycastHit hit, interactionRange, interactionLayerMask, QueryTriggerInteraction.Collide))
        {
            interactable = hit.collider.GetComponentInParent<IInteractable>();
        }

        if (interactable != null && !inAction && inputs.Interact.WasPerformedThisFrame())
        {
            interactable.Interact();
        }

        interactionText.text = interactable != null ? interactable.Prompt : string.Empty;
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
        swimVelocity = (cameraTransform.forward * moveInput.y + cameraTransform.right * moveInput.x) * moveSpeed;

        // Don't let the player rise out of the water
        float maxY = currentWater.GetSurfaceY(transform.position) - swimFloatOffset;
        float allowedVelocity = Mathf.Max((maxY - transform.position.y) / Time.deltaTime, -moveSpeed);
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
        if (inputs.Dodge.WasPerformedThisFrame() && moveInput.magnitude != 0 && stamina >= dodgeStaminaCost)
        {
            StartCoroutine(DodgeRoutine(lookDirection));
            UpdateStamina(-dodgeStaminaCost);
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
        if (inputs.Jump.WasPerformedThisFrame())
        {
            if (stamina >= parkourStaminaCost && !TryParkour() && motionState is MotionState.Grounded)
            {
                animator.SetTrigger("Jump");
                verticalVelocity = Mathf.Sqrt(-Physics.gravity.y * jumpHeight);
                UpdateStamina(-parkourStaminaCost);
            }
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
                UpdateStamina(-parkourStaminaCost);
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

    // ---------------------------------------------------------------- Attributes (moves to Vitals in Phase 2)

    public void UpdateHealth(float amount)
    {
        health = Mathf.Clamp(health + amount, 0f, maxHealth);
        if (health <= 0f) Debug.Log("Death");
        healthBar.fillAmount = health / maxHealth;
    }

    public void UpdateStamina(float amount)
    {
        // Running out of stamina just blocks actions. It no longer drains health.
        stamina = Mathf.Clamp(stamina + amount, 0f, maxStamina);
        staminaBar.fillAmount = stamina / maxStamina;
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
}