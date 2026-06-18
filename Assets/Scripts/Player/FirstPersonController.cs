using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float walkSpeed = 4f;
    [SerializeField] private float sprintSpeed = 7f;
    [SerializeField] private float gravity = -9.81f;
    [Tooltip("Minimum allowed speed so the player never gets completely stuck.")]
    [SerializeField] private float minSpeed = 0.8f;

    [Header("Jump")]
    [SerializeField] private float jumpHeight = 1.1f;

    [Header("Crouch")]
    [SerializeField] private float crouchHeight = 1.25f;
    [SerializeField] private float crouchSpeedMultiplier = 0.55f;
    [SerializeField] private float crouchTransitionSpeed = 12f;

    [Header("Look")]
    [SerializeField] private float mouseSensitivity = 1.8f;
    [SerializeField] private float verticalClampDeg = 80f;

    [Header("Camera Shake")]
    [SerializeField] private float maxShakeIntensity = 0.018f;
    [SerializeField] private float shakeFrequency = 3f;

    [Header("References")]
    public Transform cameraTransform;
    public CarrySystem carrySystem;
    public StressSystem stressSystem;

    private CharacterController _controller;
    private Vector3 _verticalVelocity;
    private float _xRotation;
    private Vector3 _cameraBaseLocalPos;

    private float _standingHeight;
    private float _standingCenterY;
    private float _standingCameraY;
    private float _currentHeight;
    private float _currentCenterY;
    private bool _wantsCrouch;

    public bool InputBlocked { get; set; }
    public bool IsCrouching => _currentHeight < _standingHeight - 0.05f;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _standingHeight = _controller.height;
        _standingCenterY = _controller.center.y;
        _currentHeight = _standingHeight;
        _currentCenterY = _standingCenterY;

        if (cameraTransform != null)
        {
            _cameraBaseLocalPos = cameraTransform.localPosition;
            _standingCameraY = _cameraBaseLocalPos.y;
        }
        else
        {
            _standingCameraY = _standingHeight * 0.92f;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        if (!InputBlocked && !GameInput.Blocked)
        {
            HandleLook();
            HandleMovement();
        }
        else
        {
            ApplyGravityOnly();
        }

        ApplyCameraShake();
    }

    private void HandleLook()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity * 0.1f;

        _xRotation -= delta.y;
        _xRotation = Mathf.Clamp(_xRotation, -verticalClampDeg, verticalClampDeg);

        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(_xRotation, 0f, 0f);

        transform.Rotate(Vector3.up, delta.x);
    }

    private bool IsGrounded()
    {
        if (_controller.isGrounded)
            return true;

        float radius = _controller.radius * 0.85f;
        Vector3 origin = transform.position + Vector3.up * (radius + 0.08f);
        return Physics.SphereCast(origin, radius * 0.45f, Vector3.down, out _, 0.2f,
            ~0, QueryTriggerInteraction.Ignore);
    }

    private void HandleMovement()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        bool grounded = IsGrounded();
        if (grounded && _verticalVelocity.y < 0f) _verticalVelocity.y = -2f;

        _wantsCrouch = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
        UpdateCrouch();

        if (kb.spaceKey.wasPressedThisFrame && grounded)
        {
            if (IsCrouching && !CanStandUp())
                return;

            if (IsCrouching)
                SnapStand();

            _verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        float horizontal = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
        float vertical   = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);

        bool sprint = kb.leftShiftKey.isPressed && !IsCrouching;

        float weightPenalty  = carrySystem  != null ? carrySystem.WeightPenalty   : 0f;
        float stressPenalty  = stressSystem != null ? stressSystem.CarryPenalty   : 0f;
        float carefulMult    = carrySystem  != null ? carrySystem.SpeedMultiplier : 1f;

        if (weightPenalty > 0.65f) sprint = false;

        float baseSpeed = sprint ? sprintSpeed : walkSpeed;
        float speed = baseSpeed * (1f - weightPenalty) * (1f - stressPenalty) * carefulMult;
        if (IsCrouching) speed *= crouchSpeedMultiplier;
        speed = Mathf.Max(speed, minSpeed);

        Vector3 move = transform.right * horizontal + transform.forward * vertical;
        if (move.sqrMagnitude > 1f) move.Normalize();

        _controller.Move(move * speed * Time.deltaTime);

        _verticalVelocity.y += gravity * Time.deltaTime;
        _controller.Move(_verticalVelocity * Time.deltaTime);
    }

    private void UpdateCrouch()
    {
        float targetHeight = _wantsCrouch ? crouchHeight : _standingHeight;

        if (!_wantsCrouch && targetHeight > _currentHeight && !HasHeadroomForHeight(_standingHeight))
            targetHeight = _currentHeight;

        _currentHeight = Mathf.MoveTowards(_currentHeight, targetHeight,
            crouchTransitionSpeed * Time.deltaTime);
        _currentCenterY = _currentHeight * 0.5f;

        _controller.height = _currentHeight;
        _controller.center = new Vector3(0f, _currentCenterY, 0f);

        if (cameraTransform != null)
        {
            float cameraY = _standingCameraY * (_currentHeight / _standingHeight);
            _cameraBaseLocalPos.y = cameraY;
        }
    }

    private bool HasHeadroomForHeight(float height)
    {
        float radius = _controller.radius * 0.85f;
        float targetTop = height - radius;
        float currentTop = _currentHeight - radius;
        float clearance = targetTop - currentTop;

        if (clearance <= 0.01f)
            return true;

        Vector3 origin = transform.position + Vector3.up * (currentTop + 0.05f);
        return !Physics.SphereCast(origin, radius * 0.75f, Vector3.up, out _, clearance + 0.05f,
            ~0, QueryTriggerInteraction.Ignore);
    }

    private bool CanStandUp() => HasHeadroomForHeight(_standingHeight);

    private void SnapStand()
    {
        _currentHeight = _standingHeight;
        _currentCenterY = _standingCenterY;
        _controller.height = _standingHeight;
        _controller.center = new Vector3(0f, _standingCenterY, 0f);

        if (cameraTransform != null)
            _cameraBaseLocalPos.y = _standingCameraY;
    }

    private void ApplyGravityOnly()
    {
        bool grounded = IsGrounded();
        if (grounded && _verticalVelocity.y < 0f) _verticalVelocity.y = -2f;
        _verticalVelocity.y += gravity * Time.deltaTime;
        _controller.Move(_verticalVelocity * Time.deltaTime);
    }

    private void ApplyCameraShake()
    {
        if (cameraTransform == null || stressSystem == null) return;

        float intensity = stressSystem.StressRatio * maxShakeIntensity;
        float t = Time.time * shakeFrequency;
        float x = (Mathf.PerlinNoise(t,       0.3f) - 0.5f) * intensity;
        float y = (Mathf.PerlinNoise(0.7f, t + 0.7f) - 0.5f) * intensity;

        cameraTransform.localPosition = _cameraBaseLocalPos + new Vector3(x, y, 0f);
    }

    /// <summary>Called by UI scripts to lock/unlock the cursor.</summary>
    public void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible   = !locked;
        InputBlocked     = !locked;
    }
}
