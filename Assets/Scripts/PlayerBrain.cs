using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterMotor))]
public class PlayerBrain : MonoBehaviour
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

    // Components
    CharacterMotor motor;
    IInteractable interactable;
    Inputs.PlayerActions inputs;
    Transform cameraTransform;

    // Variables
    CharacterCommands commands;

    // Booleans
    bool isFPP = false;

    void Awake()
    {
        inputs = InputManager.Inputs.Player;
        motor = GetComponent<CharacterMotor>();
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
        motor.Tick(commands);
        Aim();
    }

    // Getting inputs
    void GetInputs()
    {
        commands.move = inputs.Move.ReadValue<Vector2>();
        commands.aimYaw = cameraTransform.eulerAngles.y;
        commands.aimPitch = Mathf.DeltaAngle(0f, cameraTransform.eulerAngles.x);
        commands.faceAim = isFPP;
        commands.sprint = inputs.Sprint.phase == InputActionPhase.Performed && commands.move.y >= 0.5f;
        commands.crouchToggle = inputs.Stealth.WasPerformedThisFrame();
        commands.jump = inputs.Jump.WasPerformedThisFrame();
        commands.dodge = inputs.Dodge.WasPerformedThisFrame();
    }

    // Toggling Camera between FPP & TPP
    void ToggleCamera()
    {
        if (inputs.Camera.WasPerformedThisFrame())
        {
            isFPP = !isFPP;
            fppCamera.Priority = isFPP ? 2 : 1;
            tppCamera.Priority = isFPP ? 1 : 2;
        }
    }

    // Interaction aim
    void Aim()
    {
        interactable = null;

        if (Physics.SphereCast(interactRayOrigin.position, interactAimRadius, cameraTransform.forward, out RaycastHit hit, interactionRange, interactionLayerMask, QueryTriggerInteraction.Collide))
        {
            interactable = hit.collider.GetComponentInParent<IInteractable>();
        }

        interactionText.text = interactable != null ? interactable.Prompt : string.Empty;

        if (!motor.IsBusy && interactable != null && inputs.Interact.WasPerformedThisFrame())
        {
            interactable.Interact();
        }
    }
}
