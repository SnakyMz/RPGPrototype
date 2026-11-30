using System.Collections;
using UnityEngine;

public class Player : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] float moveSpeed = 4;
    [SerializeField] float sprintSpeed = 8;
    [SerializeField] float rotateSpeed = 10;
    [SerializeField] float jumpHeight = 1;
    [SerializeField] LayerMask groundMask;

    [Header("Dodge")]
    [SerializeField] float dodgeDistance = 5f;
    [SerializeField] float dodgeDuration = 1f;   // match your clip length
    [SerializeField] AnimationCurve dodgeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Parkour Settings")]
    [SerializeField] LayerMask environmentScannerMask;
    [SerializeField] Vector3 environmentRayOffset = new Vector3(0, 0.25f, 0);
    [SerializeField] float environmentRayForwardLength = 1f;
    [SerializeField] float environmentRayHeightLength = 5f;
    [SerializeField] ParkourActionSO[] parkourActions;

    Inputs.PlayerActions inputs;
    CharacterController controller;
    Animator animator;
    Transform cameraTransform;

    Vector2 moveInput;
    Vector3 lookDirection;
    float verticalVelocity;

    bool isFPP = false;
    bool onGround;
    bool isSprinting;
    bool inAction;

    void Awake()
    {
        inputs = InputManager.Inputs.Player;
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
        cameraTransform = Camera.main.transform;
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {
        GetInputs();
        HandleParkour();

        if (inAction) return;

        GroundCheck();
        Movement();
        Dodge();
    }

    void GetInputs()
    {
        moveInput = inputs.Move.ReadValue<Vector2>();
        isSprinting = inputs.Sprint.IsPressed() && moveInput.y >= 0.5f;
    }

    void GroundCheck()
    {
        Vector3 origin = transform.position + Vector3.up * controller.radius;
        float reach = controller.stepOffset + 0.1f;
        onGround = Physics.SphereCast(origin, controller.radius * 0.9f, Vector3.down, out _, reach, groundMask, QueryTriggerInteraction.Ignore);
        animator.SetBool("Grounded", onGround);
    }

    void Movement()
    {
        Vector3 moveDirection = new Vector3(moveInput.x, 0, moveInput.y);
        Quaternion lookRotation = Quaternion.AngleAxis(cameraTransform.eulerAngles.y, Vector3.up);
        lookDirection = lookRotation * moveDirection;
        if (onGround && verticalVelocity < 0f) verticalVelocity = -2f;
        else verticalVelocity += Physics.gravity.y * Time.deltaTime;
        Vector3 velocity = lookDirection + Vector3.up * verticalVelocity;

        animator.SetFloat("Side", isSprinting ? moveInput.x * 2 : moveInput.x, 0.1f, Time.deltaTime);
        animator.SetFloat("Forward", isSprinting ? moveInput.y * 2 : moveInput.y, 0.1f, Time.deltaTime);
        float speed = isSprinting ? sprintSpeed : moveSpeed;
        controller.Move(velocity * speed * Time.deltaTime);

        if (moveInput.magnitude > 0 || isFPP)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, rotateSpeed * Time.deltaTime);
        }
    }

    void Dodge()
    {
        if (inputs.Dodge.WasPerformedThisFrame() && moveInput.magnitude != 0)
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

        while (elapsed < dodgeDuration)
        {
            elapsed += Time.deltaTime;
            float progress = dodgeCurve.Evaluate(Mathf.Clamp01(elapsed / dodgeDuration));
            Vector3 delta = direction * (dodgeDistance * (progress - lastProgress));
            lastProgress = progress;

            // keep gravity working while dodging
            GroundCheck();
            verticalVelocity = onGround ? -2f : verticalVelocity + Physics.gravity.y * Time.deltaTime;
            delta += Vector3.up * verticalVelocity * Time.deltaTime;

            controller.Move(delta);
            yield return null;
        }

        inAction = false;
    }

    void HandleParkour()
    {
        if (inputs.Jump.WasPerformedThisFrame())
        {
            if (!TryParkour() && onGround)
            {
                animator.SetTrigger("Jump");
                verticalVelocity = Mathf.Sqrt(-Physics.gravity.y * jumpHeight);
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
                StartCoroutine(PlayParkourAction(parkourAction.name, heightHit.point, targetRotation, parkourAction.matchBodyPart, parkourAction.weightMaskVector, parkourAction.matchStartTime, parkourAction.matchTargetTime));
                return true;
            }
        }

        return false;
    }

    IEnumerator PlayParkourAction(string stateName, Vector3 position, Quaternion targetRotation, AvatarTarget bodyPart, Vector3 weightMaskVector, float matchStart, float matchEnd, bool isClimb = false, float fadeTime = 0.1f)
    {
        inAction = true;
        animator.applyRootMotion = true;
        controller.enabled = false;

        try
        {
            animator.CrossFadeInFixedTime(stateName, fadeTime);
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
                    position = isClimb ? position + new Vector3(0.3f, 0, 0) : position;
                    animator.MatchTarget(position, targetRotation, bodyPart, new MatchTargetWeightMask(weightMaskVector, 0f), matchStart, matchEnd);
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
}
