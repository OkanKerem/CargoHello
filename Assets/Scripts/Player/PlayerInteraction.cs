using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Handles player interaction (E key), package pickup / place (LMB),
/// and delivery zone hints.
/// </summary>
public class PlayerInteraction : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private float interactRange = 2.5f;
    [SerializeField] private LayerMask interactMask = ~0;

    [Header("References")]
    public Transform cameraTransform;
    public CarrySystem carrySystem;
    public CrosshairUI crosshairUI;

    [Header("Debug")]
    [SerializeField] private bool verboseInteractDebugLog;

    private IInteractable _currentTarget;
    private CustomerDeliveryZone _lookedAtZone;
    private CustomerDeliveryZone _highlightedZone;
    private Customer _lookedAtCustomer;

    private void Update()
    {
        if (GameInput.Blocked) return;

        ScanTargets();
        HandleInteract();
        HandlePickupDrop();
    }

    private void ScanTargets()
    {
        _currentTarget = null;
        _lookedAtZone = null;
        _lookedAtCustomer = null;
        PackageData lookedAtPackage = null;

        if (cameraTransform != null)
        {
            if (PackagePickupRay.RaycastView(cameraTransform, interactRange, interactMask, out RaycastHit hit))
            {
                _lookedAtZone = hit.collider.GetComponentInParent<CustomerDeliveryZone>();
                _lookedAtCustomer = hit.collider.GetComponentInParent<Customer>();

                if (_lookedAtZone == null)
                    _currentTarget = hit.collider.GetComponentInParent<IInteractable>();

                lookedAtPackage = hit.collider.GetComponentInParent<PackageData>();
            }

            if (lookedAtPackage == null && carrySystem != null && !carrySystem.IsCarrying)
            {
                PackagePickupRay.TryFindPackage(cameraTransform, interactRange, interactMask,
                    out lookedAtPackage);
            }
        }

        Customer activeCustomer = ResolveActiveCustomer();
        UpdateDeliveryZoneHighlight();

        bool extracting = carrySystem != null && carrySystem.IsExtracting;
        crosshairUI?.SetCarryHint(carrySystem != null && carrySystem.IsCarrying);

        if (extracting)
        {
            crosshairUI?.SetContextPrompt("Picking up…");
            return;
        }

        bool carrying = carrySystem != null && carrySystem.IsAttached;
        PackageData held = carrySystem != null ? carrySystem.HeldPackage : null;

        if (activeCustomer != null)
        {
            string name = activeCustomer.CustomerName;
            if (carrying)
            {
                crosshairUI?.SetContextPrompt(activeCustomer.IsExpectedPackage(held)
                    ? $"{name} — place package in tray  [LMB]"
                    : $"{name} — wrong package");
            }
            else
            {
                crosshairUI?.SetContextPrompt(_lookedAtZone != null
                    ? $"{name} — bring their package to the tray"
                    : $"{name} — bring their package to the delivery tray");
            }
            return;
        }

        if (carrying)
        {
            bool canPlace = carrySystem.CanPlaceAt(cameraTransform);
            crosshairUI?.SetContextPrompt(canPlace
                ? "Place package  [LMB]"
                : "Place package — aim at a surface  [LMB]");
            return;
        }

        if (_currentTarget != null)
            crosshairUI?.SetInteractPrompt(_currentTarget.InteractPrompt);
        else if (lookedAtPackage != null && !lookedAtPackage.delivered)
        {
            Keyboard kb = Keyboard.current;
            bool stackHint = kb != null && kb.leftShiftKey.isPressed;
            crosshairUI?.SetContextPrompt(stackHint
                ? "Pick up stack  [Shift+LMB]"
                : "Pick up package  [LMB]");
        }
        else
            crosshairUI?.SetContextPrompt(null);
    }

    private Customer ResolveActiveCustomer()
    {
        if (_lookedAtZone != null && _lookedAtZone.customer != null && _lookedAtZone.customer.IsWaiting)
            return _lookedAtZone.customer;

        if (_lookedAtCustomer != null && _lookedAtCustomer.IsWaiting)
            return _lookedAtCustomer;

        return null;
    }

    private void UpdateDeliveryZoneHighlight()
    {
        if (_highlightedZone != _lookedAtZone)
        {
            _highlightedZone?.SetHoverHighlight(false);
            _highlightedZone?.SetTargetHighlight(false);
            _highlightedZone = _lookedAtZone;
        }

        if (_lookedAtZone == null)
            return;

        bool carryingMatch = carrySystem != null
            && carrySystem.IsAttached
            && carrySystem.HeldPackage != null
            && _lookedAtZone.MatchesHeldPackage(carrySystem.HeldPackage);

        _lookedAtZone.SetHoverHighlight(true);
        _lookedAtZone.SetTargetHighlight(carryingMatch);
    }

    private void HandleInteract()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.eKey.wasPressedThisFrame && _currentTarget != null)
        {
            if (verboseInteractDebugLog)
            {
                string targetName = (_currentTarget as MonoBehaviour)?.name ?? _currentTarget.GetType().Name;
                Debug.Log($"[PlayerInteraction] E pressed on interactable '{targetName}' ({_currentTarget.GetType().Name}).");
            }

            _currentTarget.Interact(gameObject);
        }
    }

    private void HandlePickupDrop()
    {
        Mouse mouse = Mouse.current;
        Keyboard kb = Keyboard.current;
        if (mouse == null || carrySystem == null || cameraTransform == null) return;

        if (mouse.leftButton.wasPressedThisFrame)
        {
            bool pickStack = kb != null && kb.leftShiftKey.isPressed;
            carrySystem.TryPickupOrDrop(cameraTransform, pickStack);
        }
    }
}
