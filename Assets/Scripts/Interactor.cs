using TMPro;
using UnityEngine;

public class Interactor : MonoBehaviour
{
    [Header("References")]
    [SerializeField] TMP_Text promptText;
    [SerializeField] Transform rayOrigin;

    [Header("Settings")]
    [SerializeField] float range = 3f;
    [SerializeField] float aimRadius = 0.15f;
    [SerializeField] LayerMask interactionMask;

    // Set by whoever owns the character (Player sets it while dodging or vaulting)
    public bool Blocked { get; set; }
    public IInteractable Current { get; private set; }

    Inputs.PlayerActions inputs;
    Transform cam;

    void Awake()
    {
        cam = Camera.main.transform;
        if (promptText != null) promptText.text = string.Empty;
    }

    void Update()
    {
        // Not in gameplay control (dialogue, unconscious, dead): no targeting at all
        if (InputManager.Mode != InputMode.Player || Blocked)
        {
            SetCurrent(null);
            return;
        }

        IInteractable found = null;
        if (Physics.SphereCast(rayOrigin.position, aimRadius, cam.forward, out RaycastHit hit, range, interactionMask, QueryTriggerInteraction.Collide))
        {
            found = hit.collider.GetComponentInParent<IInteractable>();
        }

        SetCurrent(found);

        if (Current != null && inputs.Interact.WasPerformedThisFrame())
            Current.Interact(gameObject);
    }

    void SetCurrent(IInteractable target)
    {
        Current = target;
        if (promptText != null) promptText.text = target != null ? target.Prompt : string.Empty;
    }

    void OnEnable()
    {
        inputs = InputManager.Inputs.Player;
    }
}