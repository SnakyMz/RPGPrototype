using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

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
    [SerializeField] float swimDepth = 1.3f;   // start/stop swimming when water this deep
    [SerializeField] float jumpHeight = 1;
    [SerializeField] LayerMask groundMask;

    [Header("Dodge Settings")]
    [SerializeField] float dodgeDistance = 5f;
    [SerializeField] AnimationCurve dodgeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Parkour Settings")]
    [SerializeField] LayerMask environmentScannerMask;
    [SerializeField] Vector3 environmentRayOffset = new Vector3(0, 0.25f, 0);
    [SerializeField] float environmentRayForwardLength = 1f;
    [SerializeField] float environmentRayHeightLength = 5f;
    [SerializeField] ParkourActionSO[] parkourActions;

    // Components
    MotionState motionState = MotionState.Grounded;
    IInteractable interactable;
    WaterVolume currentWater;
    Inputs.PlayerActions inputs;
    CharacterController controller;
    Animator animator;
    Transform cameraTransform;

    // Variables
    Vector2 moveInput;
    Vector3 lookDirection;
    Vector3 swimVelocity;
    float verticalVelocity;

    // Booleans
    bool isFPP = false;
    bool isCrouching = false;
    bool isSprinting;
    bool inAction;

    // Animation Hashes
    static readonly int GroundedHash = Animator.StringToHash("Grounded");
    static readonly int SwimmingHash = Animator.StringToHash("Swimming");
    static readonly int CrouchHash = Animator.StringToHash("Crouch");
    static readonly int ForwardHash = Animator.StringToHash("Forward");
    static readonly int SideHash = Animator.StringToHash("Side");
    static readonly int JumpHash = Animator.StringToHash("Jump");

    void Awake()
    {
        inputs = InputManager.Inputs.Player;
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();
        cameraTransform = Camera.main.transform;
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        InputManager.SetMode(InputMode.Player);
        interactionText.text = string.Empty;
    }

    // Update is called once per frame
    void Update()
    {
        ToggleCamera();
        GetInputs();
        CheckState();
        Aim();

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

    // Getting inputs
    void GetInputs()
    {
        moveInput = inputs.Move.ReadValue<Vector2>();
        isSprinting = inputs.Sprint.phase == InputActionPhase.Performed && moveInput.y >= 0.5f;
    }

    void ToggleCamera()
    {
        // Toggling Camera between FPP & TPP
        if (inputs.Camera.WasPerformedThisFrame())
        {
            isFPP = !isFPP;
            fppCamera.Priority = isFPP ? 2 : 1;
            tppCamera.Priority = isFPP ? 1 : 2;
        }
    }

    void ChangeState(MotionState newState)
    {
        if (motionState == newState) return;

        // State Exit
        switch (motionState)
        {
            case MotionState.Swimming:
                animator.SetBool(SwimmingHash, false);
                break;
        }

        // Applying new State
        motionState = newState;

        // State Enter
        switch (newState)
        {
            case MotionState.Grounded:
                animator.SetBool(GroundedHash, true);
                if (isCrouching) ReduceColliderSize(true);
                else ReduceColliderSize(false);
                break;

            case MotionState.Airborne:
                animator.SetBool(GroundedHash, false);
                ReduceColliderSize(true);
                break;

            case MotionState.Swimming:
                animator.SetBool(SwimmingHash, true);
                isCrouching = false;
                animator.SetBool(CrouchHash, false);
                ReduceColliderSize(false);
                swimVelocity = Vector3.zero; // drop any fall/walk momentum
                break;
        }
    }

    void CheckState()
    {
        if (currentWater != null)
        {
            float surface = currentWater.GetSurfaceY(transform.position);
            float depth = surface - transform.position.y;   // feet to surface

            if (motionState is not MotionState.Swimming && depth > swimDepth) ChangeState(MotionState.Swimming);
            else if (motionState is MotionState.Swimming && depth < swimDepth) ChangeState(MotionState.Grounded);
        }

        if (motionState is MotionState.Swimming) return;

        // Doing ground checks using SphereCast below the feet
        Vector3 origin = transform.position + Vector3.up * controller.radius;
        float reach = controller.stepOffset + 0.1f;
        bool onGround = Physics.SphereCast(origin, controller.radius * 0.9f, Vector3.down, out _, reach, groundMask, QueryTriggerInteraction.Ignore);
        ChangeState(onGround ? MotionState.Grounded : MotionState.Airborne);

        // Adding Gravity and animating fall
        if (motionState is MotionState.Grounded && verticalVelocity < 0f) verticalVelocity = -2f;
        else verticalVelocity += Physics.gravity.y * Time.deltaTime;
    }

    void Aim()
    {
        interactable = null;

        if (Physics.SphereCast(interactRayOrigin.position, interactAimRadius, cameraTransform.forward, out RaycastHit hit, interactionRange, interactionLayerMask, QueryTriggerInteraction.Collide))
        {
            interactable = hit.collider.GetComponentInParent<IInteractable>();
        }

        interactionText.text = interactable != null ? interactable.Prompt : string.Empty;

        if (!inAction && interactable != null && inputs.Interact.WasPerformedThisFrame())
        {
            interactable.Interact();
        }
    }

    void Move()
    {
        // Calculating input and camera for movement
        Vector3 moveDirection = new Vector3(moveInput.x, 0, moveInput.y);
        Quaternion lookRotation = Quaternion.AngleAxis(cameraTransform.eulerAngles.y, Vector3.up);
        lookDirection = lookRotation * moveDirection;
        float speed = isSprinting ? sprintSpeed : moveSpeed;
        speed = isCrouching ? speed / 2f : speed;
        Vector3 horizontal = lookDirection * speed;
        Vector3 vertical = Vector3.up * verticalVelocity;
        controller.Move((horizontal + vertical) * Time.deltaTime);

        // Stopping animation based on controller velocity for stopping walking against objects
        Vector3 actualVelocity = controller.velocity;
        actualVelocity.y = 0;
        float freedom = lookDirection.magnitude > 0f ? Mathf.Clamp01(actualVelocity.magnitude / lookDirection.magnitude) : 1f;
        float mult = (isSprinting ? 2f : 1f) * freedom;

        // Playing animations
        animator.SetFloat(SideHash, moveInput.x * mult, 0.1f, Time.deltaTime);
        animator.SetFloat(ForwardHash, moveInput.y * mult, 0.1f, Time.deltaTime);

        // Character Rotation based on input and camera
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
            animator.SetBool(CrouchHash, isCrouching);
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
        float surface = currentWater.GetSurfaceY(transform.position) - swimDepth;
        float allowedVelocity = Mathf.Max((surface - transform.position.y) / Time.deltaTime, -moveSpeed);
        swimVelocity.y = Mathf.Min(swimVelocity.y, allowedVelocity);

        controller.Move(swimVelocity * Time.deltaTime);
        animator.SetFloat(ForwardHash, moveInput.y, 0.1f, Time.deltaTime);

        if (moveInput.magnitude > 0 || isFPP)
        {
            Quaternion lookRotation = Quaternion.AngleAxis(cameraTransform.eulerAngles.y, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, rotateSpeed * Time.deltaTime);
        }
    }

    void Dodge()
    {
        // Only Dodging based on direction
        if (inputs.Dodge.WasPerformedThisFrame() && moveInput.magnitude != 0)
        {
            StartCoroutine(DodgeRoutine(lookDirection));
        }
    }

    // Preventing player actions while dodging
    IEnumerator DodgeRoutine(Vector3 direction)
    {
        inAction = true;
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

        inAction = false;
    }

    void Parkour()
    {
        if (inputs.Jump.WasPerformedThisFrame())
        {
            if (!TryParkour() && motionState is MotionState.Grounded)
            {
                animator.SetTrigger(JumpHash);
                verticalVelocity = Mathf.Sqrt(2 * -Physics.gravity.y * jumpHeight);
            }
        }
    }

    bool TryParkour()
    {
        // Casting a ray from the knee height of the player
        Vector3 rayForwardOrigin = transform.position + environmentRayOffset;
        if (!Physics.Raycast(rayForwardOrigin, transform.forward, out RaycastHit hit, environmentRayForwardLength, environmentScannerMask)) return false;

        // Casting a ray from the top in front of the player
        Vector3 rayHeightOrigin = hit.point + Vector3.up * environmentRayHeightLength;
        if (!Physics.Raycast(rayHeightOrigin, Vector3.down, out RaycastHit heightHit, environmentRayHeightLength, environmentScannerMask)) return false;

        Quaternion targetRotation = Quaternion.LookRotation(-hit.normal);

        // Using Scriptable Objects to use specific animation based on height of the obstacle
        foreach (ParkourActionSO parkourAction in parkourActions)
        {
            float height = heightHit.point.y - transform.position.y;
            if (height >= parkourAction.minHeight && height < parkourAction.maxHeight)
            {
                StartCoroutine(PlayParkourAction(parkourAction, heightHit.point, targetRotation));
                return true;
            }
        }

        return false;
    }

    // Preventing player actions while parkour
    IEnumerator PlayParkourAction(ParkourActionSO action, Vector3 position, Quaternion targetRotation, float fadeTime = 0.1f)
    {
        inAction = true;
        animator.applyRootMotion = true;
        controller.enabled = false;

        try
        {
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
            inAction = false;
        }
    }

    // Triggers
    void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent(out WaterVolume w)) currentWater = w;
    }

    void OnTriggerExit(Collider other)
    {
        if (other.TryGetComponent(out WaterVolume w) && w == currentWater)
        {
            currentWater = null;
            ChangeState(MotionState.Grounded);
        }
    }
}
