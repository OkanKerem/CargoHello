using UnityEngine;

/// <summary>
/// Basic hinged door. Press E to open toward the player (+/- 90° on Y) or close.
/// Add a Collider on this object (or a child) so PlayerInteraction can raycast it.
/// </summary>
[RequireComponent(typeof(Collider))]
public class Door : MonoBehaviour, IInteractable
{
    [Tooltip("Transform that rotates. Defaults to this object.")]
    public Transform doorLeaf;

    [SerializeField] private float openAngle = 90f;
    [SerializeField] private float openSpeed = 360f;

    private Quaternion _closedLocalRotation;
    private Quaternion _targetLocalRotation;
    private bool _isOpen;
    private bool _isAnimating;

    public string InteractPrompt => _isOpen ? "Close Door" : "Open Door";

    private void Awake()
    {
        if (doorLeaf == null)
            doorLeaf = transform;

        _closedLocalRotation = doorLeaf.localRotation;
        _targetLocalRotation = _closedLocalRotation;
    }

    private void Update()
    {
        if (!_isAnimating || doorLeaf == null) return;

        doorLeaf.localRotation = Quaternion.RotateTowards(
            doorLeaf.localRotation,
            _targetLocalRotation,
            openSpeed * Time.deltaTime);

        if (Quaternion.Angle(doorLeaf.localRotation, _targetLocalRotation) < 0.5f)
        {
            doorLeaf.localRotation = _targetLocalRotation;
            _isAnimating = false;
        }
    }

    public void Interact(GameObject interactor)
    {
        if (_isAnimating || doorLeaf == null || interactor == null) return;

        if (_isOpen)
            Close();
        else
            OpenToward(interactor.transform.position);
    }

    private void OpenToward(Vector3 worldPosition)
    {
        float sign = GetOpenDirectionSign(worldPosition);
        Vector3 closedEuler = _closedLocalRotation.eulerAngles;
        _targetLocalRotation = Quaternion.Euler(
            closedEuler.x,
            closedEuler.y + sign * openAngle,
            closedEuler.z);

        _isOpen = true;
        _isAnimating = true;
    }

    private void Close()
    {
        _targetLocalRotation = _closedLocalRotation;
        _isOpen = false;
        _isAnimating = true;
    }

    private float GetOpenDirectionSign(Vector3 worldPosition)
    {
        Vector3 toPlayer = worldPosition - doorLeaf.position;
        toPlayer.y = 0f;

        if (toPlayer.sqrMagnitude < 0.0001f)
            return 1f;

        Vector3 hingeRight = doorLeaf.right;
        hingeRight.y = 0f;

        if (hingeRight.sqrMagnitude < 0.0001f)
            return 1f;

        toPlayer.Normalize();
        hingeRight.Normalize();
        return Vector3.Dot(hingeRight, toPlayer) >= 0f ? 1f : -1f;
    }
}
