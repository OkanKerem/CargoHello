using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// FPS carry with physics extraction. Single packages are stable and FPS-attached.
/// Stacked tops use real physics + an instability model — only upper boxes wiggle or fall.
/// </summary>
public class CarrySystem : MonoBehaviour
{
    private enum CarryPhase { None, Extracting, Attached }

    [Header("References")]
    public Transform holdPoint;
    public InboundDeliveryManager inboundDelivery;

    [Header("Pickup")]
    [SerializeField] private float pickupRange = 2.5f;
    [SerializeField] private float maxPlaceRange = 3.5f;
    [SerializeField] private float maxCarryWeight = 20f;
    [SerializeField] private Collider playerCollider;

    [Header("Hold Offset (local to camera — fixed for every box)")]
    [SerializeField] private float holdForward = 1.05f;
    [SerializeField] private float holdRight = 0.32f;
    [SerializeField] private float holdDown = 0.38f;

    [Header("Extraction Phase")]
    [SerializeField] private float pickupSnapForce = 1200f;
    [SerializeField] private float pickupSnapDuration = 0.22f;
    [SerializeField] private float extractionDistance = 0.55f;
    [SerializeField] private float extractionDamper = 55f;
    [SerializeField] private float attachDistance = 0.18f;
    [SerializeField] private float extractionLiftBias = 0.2f;
    [Tooltip("Extra lift when pulling from under a stack.")]
    [SerializeField] private float stackExtractionLiftBonus = 0.15f;

    [Header("Attached Carry")]
    [SerializeField] private float normalCarryForce = 650f;

    [Header("Stack Instability")]
    [SerializeField] private float stackGracePeriod = 0.5f;
    [SerializeField] private float baseInstabilityGain = 0.07f;
    [SerializeField] private float movementInstabilityMultiplier = 0.48f;
    [SerializeField] private float turnInstabilityMultiplier = 1.05f;
    [SerializeField] private float stressInstabilityMultiplier = 0.32f;
    [Tooltip("Multiplier applied to instability gain while careful-carrying (lower = steadier).")]
    [SerializeField] private float carefulCarryStabilityMultiplier = 0.48f;
    [SerializeField] private int maxStableStackHeight = 3;
    [SerializeField] private float fallInstabilityThreshold = 0.82f;
    [SerializeField] private float wiggleStrength = 2.2f;
    [SerializeField] private float wiggleStartThreshold = 0.28f;
    [SerializeField] private float instabilityDecayRate = 0.72f;
    [SerializeField] private float slowWalkSpeedThreshold = 2.2f;
    [SerializeField] private float fastWalkSpeedThreshold = 4.5f;
    [SerializeField] private float slowWalkStabilityMultiplier = 0.32f;
    [SerializeField] private float fastWalkInstabilityMultiplier = 1.35f;
    [SerializeField] private float maxStackTiltBeforeFall = 24f;
    [SerializeField] private float stackWiggleOffset = 0.045f;
    [SerializeField] private float stackFallSlideOffset = 0.14f;

    [Header("Placement")]
    [SerializeField] private float placeSurfaceSkin = 0.004f;

    [Header("Normal Carry Rotation")]
    [SerializeField] private bool alignSingleHeldPackageOnly = true;
    [SerializeField] private float normalCarryRotationStrength = 18f;
    [SerializeField] private float normalCarryRotationDamping = 8f;
    [SerializeField] private Vector3 defaultCarryRotationOffset = Vector3.zero;
    [SerializeField] private bool allowMouseWheelRotation = true;
    [SerializeField] private float mouseWheelRotationStep = 22.5f;

    [Header("Rotation")]
    [SerializeField] private float rotationSpeed = 12f;

    [Header("Careful Carry (RMB)")]
    [SerializeField] private float carefulSpeedMultiplier = 0.42f;

    [Header("Stack Pickup")]
    [SerializeField] private float stackDetectHeight = 0.2f;
    [SerializeField] private float stackAttachMaxDistance = 0.75f;
    [Tooltip("Sideways impulse applied to boxes above when pulling the bottom out.")]
    [SerializeField] private float stackFallNudgeForce = 1.8f;
    [SerializeField] private float stackFallLiftImpulse = 0.35f;

    [Header("Raycast")]
    [SerializeField] private LayerMask pickupMask = ~0;

    [Header("References")]
    public BalanceIndicator balanceIndicator;
    public StressSystem stressSystem;

    public float MaxPickupRange => pickupRange;

    private readonly List<CarriedEntry> _carried = new();
    private readonly List<(Collider a, Collider b)> _temporaryIgnores = new();
    private List<PackageData> _pendingStackAttach;
    private List<PackageData> _stackFallers;

    private CarryPhase _phase = CarryPhase.None;
    private float      _phaseTimer;
    private Vector3    _pickupStartPos;
    private Vector3    _extractionPullDir;
    private float      _holdYawOffset;
    private float      _heavyCarryTimer;
    private bool       _isCareful;
    private bool       _carryWholeStack;
    private float      _instability;
    private float      _stackCarryTimer;
    private Vector3    _lastBodyForward;

    private CharacterController _controller;

    private struct CarriedEntry
    {
        public PackageData Package;
        public Rigidbody   Rigidbody;
        public Collider    Collider;
        public bool        WasKinematic;
        public bool        WasTrigger;
        public bool        IgnoringPlayer;
        public Vector3     StackRestLocalPos;
        public Quaternion  StackRestLocalRot;
        public bool        HasStackRestPose;
    }

    public float WeightPenalty
    {
        get
        {
            if (_carried.Count == 0) return 0f;
            float total = 0f;
            foreach (var entry in _carried)
                total += entry.Package.weight;
            return Mathf.Clamp01(total / maxCarryWeight) * 0.6f;
        }
    }

    public float SpeedMultiplier => _isCareful ? carefulSpeedMultiplier : 1f;

    public bool IsCarrying   => _carried.Count > 0;
    public bool IsExtracting => _phase == CarryPhase.Extracting;
    public bool IsAttached   => _phase == CarryPhase.Attached;
    public bool IsStackCarrying => _carried.Count > 1;
    public PackageData HeldPackage => _carried.Count > 0 ? _carried[0].Package : null;

    public bool IsPackageCarried(PackageData package)
    {
        if (package == null) return false;
        foreach (var entry in _carried)
        {
            if (entry.Package == package)
                return true;
        }
        return false;
    }

    private int StackTopCount => Mathf.Max(0, _carried.Count - 1);
    private bool HasStackTop => StackTopCount > 0;

    private void Awake()
    {
        EnsurePlayerCollider();
        _controller = GetComponent<CharacterController>();
    }

    public PackageData FindCarriedPackage(string trackingNumber)
    {
        foreach (var entry in _carried)
        {
            if (entry.Package.trackingNumber == trackingNumber)
                return entry.Package;
        }
        return null;
    }

    public bool CanPlaceAt(Transform camera) =>
        _phase == CarryPhase.Attached && TryGetPlacementPose(camera, out _, out _);

    private void Update()
    {
        if (GameInput.Blocked) return;

        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        _isCareful = mouse.rightButton.isPressed;

        if (_phase != CarryPhase.Attached) return;

        HandleScrollRotation(mouse);
        ApplyAttachedHoldPose();

        if (HasStackTop)
        {
            UpdateStackInstability();
            ApplyStackWiggleTransforms();
        }
        else if (balanceIndicator != null && balanceIndicator.IsActive)
            balanceIndicator.EndStackBalance();

        UpdateHeavyCarryStress();
    }

    private void FixedUpdate()
    {
        if (_phase == CarryPhase.Extracting && _carried.Count > 0)
        {
            TickExtraction();
            return;
        }

        if (_phase == CarryPhase.Attached)
        {
            if (!HasStackTop && alignSingleHeldPackageOnly)
                ApplySingleCarryRotationAlignment();
            else if (HasStackTop)
                CheckStackFalls();
        }
    }

    private void ApplySingleCarryRotationAlignment()
    {
        if (_carried.Count == 0) return;

        Transform packageTransform = _carried[0].Package.transform;
        Quaternion target = GetSingleCarryTargetRotation();
        float angle = Quaternion.Angle(packageTransform.rotation, target);
        float damp = 1f / (1f + angle * normalCarryRotationDamping * 0.02f);
        float strength = Mathf.Clamp01(normalCarryRotationStrength * damp * Time.fixedDeltaTime);
        packageTransform.rotation = strength >= 1f
            ? target
            : Quaternion.Slerp(packageTransform.rotation, target, strength);

        Rigidbody rb = _carried[0].Rigidbody;
        if (rb != null)
        {
            rb.angularVelocity = Vector3.zero;
            rb.MoveRotation(packageTransform.rotation);
        }
    }

    private void TickExtraction()
    {
        CarriedEntry entry = _carried[0];
        Rigidbody rb = entry.Rigidbody;
        if (rb == null || holdPoint == null) return;

        _phaseTimer += Time.fixedDeltaTime;
        float t = pickupSnapDuration > 0f
            ? Mathf.Clamp01(_phaseTimer / pickupSnapDuration)
            : 1f;

        Vector3 extractionTarget = _pickupStartPos + _extractionPullDir * extractionDistance;
        Vector3 target = Vector3.Lerp(extractionTarget, holdPoint.position, t);

        float spring = Mathf.Lerp(pickupSnapForce, normalCarryForce, t);
        ApplySpring(rb, target, spring, extractionDamper);
        if (!WillStackCarryAfterAttach())
            ApplyExtractionRotation(rb);

        bool closeEnough = Vector3.Distance(rb.position, holdPoint.position) <= attachDistance;
        if (t >= 1f || closeEnough)
            CompleteExtraction();
    }

    public void TryPickupOrDrop(Transform camera, bool pickStack = false)
    {
        if (_phase == CarryPhase.Extracting) return;

        if (_phase == CarryPhase.Attached)
        {
            PlaceHeldPackage(camera);
            return;
        }

        if (!PackagePickupRay.TryFindPackage(camera, pickupRange, pickupMask, out PackageData pkg))
            return;

        List<PackageData> above = FindStackedAbove(pkg);
        _pendingStackAttach = null;
        _carryWholeStack = pickStack && above.Count > 0;

        if (pickStack)
        {
            var stack = new List<PackageData> { pkg };
            stack.AddRange(above);
            _pendingStackAttach = stack;
        }

        BeginExtraction(pkg, camera, above);
    }

    private void BeginExtraction(PackageData package, Transform camera, List<PackageData> above)
    {
        if (holdPoint == null || camera == null) return;

        ClearTemporaryIgnores();
        ApplyFixedHoldPointPose();

        _pickupStartPos = package.transform.position;
        _extractionPullDir = camera.position - package.transform.position;
        if (_extractionPullDir.sqrMagnitude < 0.001f)
            _extractionPullDir = camera.forward;
        _extractionPullDir.Normalize();

        float lift = extractionLiftBias + (above.Count > 0 ? stackExtractionLiftBonus : 0f);
        _extractionPullDir.y = Mathf.Max(_extractionPullDir.y, lift);

        Rigidbody rb = package.GetComponent<Rigidbody>();
        Collider col = package.GetComponent<Collider>();

        var entry = new CarriedEntry
        {
            Package      = package,
            Rigidbody    = rb,
            Collider     = col,
            WasKinematic = rb.isKinematic,
            WasTrigger   = col != null && col.isTrigger
        };

        rb.isKinematic     = false;
        rb.useGravity      = false;
        rb.linearVelocity  = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.linearDamping   = 2f;
        rb.angularDamping  = 2f;

        if (package.transform.parent != null)
            package.transform.SetParent(null, true);

        SetPlayerCollisionIgnored(entry, true);

        _carried.Clear();
        _carried.Add(entry);
        _stackFallers = above;

        if (_carryWholeStack)
            LockStackToBottomDuringExtraction(package, above, col);
        else if (above.Count > 0)
            ReleaseStackFallers(above, col, _extractionPullDir);

        _phase           = CarryPhase.Extracting;
        _phaseTimer      = 0f;
        _heavyCarryTimer = 0f;
        _instability     = 0f;
        _stackCarryTimer = 0f;
    }

    private void LockStackToBottomDuringExtraction(PackageData bottom, List<PackageData> above, Collider bottomCol)
    {
        foreach (PackageData pkg in above)
        {
            if (pkg == null || pkg.delivered) continue;

            Rigidbody stackRb = pkg.GetComponent<Rigidbody>();
            Collider stackCol = pkg.GetComponent<Collider>();

            stackRb.isKinematic     = true;
            stackRb.useGravity      = false;
            stackRb.linearVelocity  = Vector3.zero;
            stackRb.angularVelocity = Vector3.zero;

            if (stackCol != null && bottomCol != null)
                AddTemporaryIgnore(bottomCol, stackCol);

            pkg.transform.SetParent(bottom.transform, true);
        }
    }

    private void ReleaseStackFallers(List<PackageData> above, Collider bottomCol, Vector3 pullDir)
    {
        Vector3 sideways = Vector3.Cross(Vector3.up, pullDir).normalized;
        if (sideways.sqrMagnitude < 0.01f)
            sideways = transform.right;

        for (int i = 0; i < above.Count; i++)
        {
            PackageData pkg = above[i];
            if (pkg == null || pkg.delivered) continue;

            Collider stackCol = pkg.GetComponent<Collider>();
            if (bottomCol != null && stackCol != null)
                AddTemporaryIgnore(bottomCol, stackCol);

            Rigidbody stackRb = pkg.GetComponent<Rigidbody>();
            if (stackRb == null) continue;

            stackRb.WakeUp();
            float sideSign = (i % 2 == 0) ? 1f : -1f;
            Vector3 nudge = sideways * sideSign * stackFallNudgeForce + Vector3.up * stackFallLiftImpulse;
            stackRb.AddForce(nudge, ForceMode.Impulse);
        }
    }

    private void CompleteExtraction()
    {
        if (_carried.Count == 0 || holdPoint == null) return;

        CarriedEntry entry = _carried[0];
        PackageData bottom = entry.Package;

        ClearTemporaryIgnores();
        ApplyFixedHoldPointPose();
        AttachToHoldPoint(entry, WillStackCarryAfterAttach());

        if (_carryWholeStack && _pendingStackAttach != null)
            RegisterStackCarriedEntries(bottom, _pendingStackAttach);
        else if (_pendingStackAttach != null)
        {
            for (int i = 1; i < _pendingStackAttach.Count; i++)
            {
                PackageData stacked = _pendingStackAttach[i];
                if (stacked == null || stacked.delivered) continue;
                if (Vector3.Distance(stacked.transform.position, bottom.transform.position)
                    > stackAttachMaxDistance)
                    continue;

                PrepareStackTopForCarry(stacked, bottom.transform);
                AddCarriedEntryForAttachedStackPiece(stacked);
            }
        }

        if (HasStackTop)
            BeginStackCarry();
        else
            ConfigureBottomForSingleCarry(_carried[0]);

        _pendingStackAttach = null;
        _stackFallers       = null;
        _carryWholeStack    = false;
        _phase              = CarryPhase.Attached;

        NotifyDeliveryCollected(bottom);
        if (_carried.Count > 1)
        {
            for (int i = 1; i < _carried.Count; i++)
                NotifyDeliveryCollected(_carried[i].Package);
        }
    }

    private void NotifyDeliveryCollected(PackageData package)
    {
        if (package == null || package.collectedFromDelivery) return;
        inboundDelivery?.NotifyPackageCollected(package);
    }

    private void BeginStackCarry()
    {
        ConfigureBottomForStackCarry(_carried[0]);
        _stackCarryTimer = 0f;
        _instability     = 0f;
        _lastBodyForward = transform.forward;
        balanceIndicator?.BeginStackBalance(fallInstabilityThreshold);
    }

    private void RegisterStackCarriedEntries(PackageData bottom, List<PackageData> stack)
    {
        for (int i = 1; i < stack.Count; i++)
        {
            PackageData pkg = stack[i];
            if (pkg == null || pkg.delivered) continue;

            PrepareStackTopForCarry(pkg, bottom.transform);
            AddCarriedEntryForAttachedStackPiece(pkg);
        }
    }

    /// <summary>Upper stack piece: parented to bottom so it moves with the player; wiggle is visual until it falls.</summary>
    private void PrepareStackTopForCarry(PackageData top, Transform bottomTransform)
    {
        Vector3 localPos = bottomTransform.InverseTransformPoint(top.transform.position);
        Quaternion localRot = Quaternion.Inverse(bottomTransform.rotation) * top.transform.rotation;

        Rigidbody rb = top.GetComponent<Rigidbody>();
        rb.isKinematic     = true;
        rb.useGravity      = false;
        rb.linearVelocity  = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        Collider col = top.GetComponent<Collider>();
        if (col != null)
            col.isTrigger = true;

        top.transform.SetParent(bottomTransform, false);
        top.transform.localPosition = localPos;
        top.transform.localRotation = localRot;
    }

    private void ConfigureBottomForStackCarry(CarriedEntry bottom)
    {
        if (bottom.Collider != null)
        {
            bottom.Collider.isTrigger = true;
            PackagePhysicsUtility.ApplyTo(bottom.Collider);
        }
    }

    private void ConfigureBottomForSingleCarry(CarriedEntry bottom)
    {
        if (bottom.Collider != null)
            bottom.Collider.isTrigger = true;
    }

    private void AddCarriedEntryForAttachedStackPiece(PackageData package)
    {
        Rigidbody rb = package.GetComponent<Rigidbody>();
        Collider col = package.GetComponent<Collider>();

        var entry = new CarriedEntry
        {
            Package           = package,
            Rigidbody         = rb,
            Collider          = col,
            WasKinematic      = false,
            WasTrigger        = false,
            StackRestLocalPos = package.transform.localPosition,
            StackRestLocalRot = package.transform.localRotation,
            HasStackRestPose  = true
        };

        SetPlayerCollisionIgnored(entry, true);
        _carried.Add(entry);
    }

    private bool WillStackCarryAfterAttach()
    {
        if (_carryWholeStack && _pendingStackAttach != null && _pendingStackAttach.Count > 1)
            return true;

        if (_pendingStackAttach == null || _pendingStackAttach.Count <= 1 || _carried.Count == 0)
            return false;

        PackageData bottom = _carried[0].Package;
        for (int i = 1; i < _pendingStackAttach.Count; i++)
        {
            PackageData stacked = _pendingStackAttach[i];
            if (stacked == null || stacked.delivered) continue;
            if (Vector3.Distance(stacked.transform.position, bottom.transform.position) <= stackAttachMaxDistance)
                return true;
        }

        return false;
    }

    private void AttachToHoldPoint(CarriedEntry entry, bool preserveWorldRotation = false)
    {
        Rigidbody rb = entry.Rigidbody;
        rb.isKinematic     = true;
        rb.useGravity      = false;
        rb.linearVelocity  = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        if (entry.Collider != null)
            entry.Collider.isTrigger = true;

        if (preserveWorldRotation)
        {
            Quaternion worldRot = entry.Package.transform.rotation;
            entry.Package.transform.SetParent(holdPoint, false);
            entry.Package.transform.localPosition = Vector3.zero;
            entry.Package.transform.rotation = worldRot;
        }
        else
        {
            entry.Package.transform.SetParent(holdPoint, false);
            entry.Package.transform.localPosition = Vector3.zero;
            entry.Package.transform.rotation = GetSingleCarryTargetRotation();
        }
    }

    private void UpdateStackInstability()
    {
        _stackCarryTimer += Time.deltaTime;

        float graceFactor = stackGracePeriod > 0f
            ? Mathf.Clamp01(_stackCarryTimer / stackGracePeriod)
            : 1f;

        _instability = Mathf.Max(0f, _instability - instabilityDecayRate * Time.deltaTime);

        float horizontalSpeed = 0f;
        if (_controller != null)
        {
            Vector3 vel = _controller.velocity;
            horizontalSpeed = new Vector3(vel.x, 0f, vel.z).magnitude;
        }

        float moveFactor = EvaluateMovementFactor(horizontalSpeed);

        Vector3 forwardDelta = transform.forward - _lastBodyForward;
        forwardDelta.y = 0f;
        float turnRate = forwardDelta.magnitude / Mathf.Max(Time.deltaTime, 0.0001f);

        float stressFactor = stressSystem != null ? stressSystem.StressRatio : 0f;
        float stackHeightFactor = 1f + (StackTopCount - 1) * 0.2f;
        int totalStackHeight = StackTopCount + 1;
        if (totalStackHeight > maxStableStackHeight)
            stackHeightFactor += (totalStackHeight - maxStableStackHeight) * 0.3f;

        float awkwardAverage = 0f;
        float stabilityAverage = 0f;
        for (int i = 1; i < _carried.Count; i++)
        {
            awkwardAverage += _carried[i].Package.StackAwkwardness;
            stabilityAverage += _carried[i].Package.StackStabilityBonus;
        }
        awkwardAverage /= StackTopCount;
        stabilityAverage /= StackTopCount;

        float carefulMult = _isCareful ? carefulCarryStabilityMultiplier : 1f;
        float gainScale = Mathf.Lerp(0.12f, 1f, graceFactor);

        float gain = baseInstabilityGain * gainScale * carefulMult;
        gain += horizontalSpeed * movementInstabilityMultiplier * moveFactor * 0.012f;
        gain += turnRate * turnInstabilityMultiplier * 0.014f;
        gain += stressFactor * stressInstabilityMultiplier;
        gain *= stackHeightFactor * awkwardAverage / Mathf.Max(0.4f, stabilityAverage);

        _instability += gain * Time.deltaTime;
        _instability = Mathf.Clamp(_instability, 0f, 1.05f);

        Vector2 warnDir = new Vector2(forwardDelta.x, forwardDelta.z);
        if (warnDir.sqrMagnitude < 0.0001f)
            warnDir = new Vector2(transform.right.x, transform.right.z);

        balanceIndicator?.SetInstability(_instability, warnDir);
        _lastBodyForward = transform.forward;
    }

    private float EvaluateMovementFactor(float horizontalSpeed)
    {
        if (horizontalSpeed <= slowWalkSpeedThreshold)
            return slowWalkStabilityMultiplier;

        if (horizontalSpeed >= fastWalkSpeedThreshold)
            return fastWalkInstabilityMultiplier;

        float t = Mathf.InverseLerp(slowWalkSpeedThreshold, fastWalkSpeedThreshold, horizontalSpeed);
        return Mathf.Lerp(slowWalkStabilityMultiplier, fastWalkInstabilityMultiplier, t);
    }

    private void ApplyStackWiggleTransforms()
    {
        if (!HasStackTop) return;

        float wiggleT = (_instability - wiggleStartThreshold)
                        / Mathf.Max(0.01f, fallInstabilityThreshold - wiggleStartThreshold);
        wiggleT = Mathf.Clamp01(wiggleT);

        if (wiggleT <= 0f)
        {
            ResetStackTopRestPoses();
            return;
        }

        Vector2 warnDir = Vector2.up;
        if (balanceIndicator != null && balanceIndicator.IsActive)
            warnDir = balanceIndicator.Offset.sqrMagnitude > 0.0001f ? balanceIndicator.Offset : warnDir;

        for (int i = 1; i < _carried.Count; i++)
        {
            CarriedEntry entry = _carried[i];
            if (!entry.HasStackRestPose) continue;

            Transform t = entry.Package.transform;
            float awkward = entry.Package.StackAwkwardness;
            Vector3 offset = new Vector3(warnDir.x, 0f, warnDir.y) * stackWiggleOffset * wiggleT * awkward;
            t.localPosition = entry.StackRestLocalPos + offset;
            t.localRotation = entry.StackRestLocalRot * Quaternion.Euler(
                offset.z * 12f * wiggleT,
                0f,
                -offset.x * 12f * wiggleT);
        }
    }

    private void ResetStackTopRestPoses()
    {
        for (int i = 1; i < _carried.Count; i++)
        {
            CarriedEntry entry = _carried[i];
            if (!entry.HasStackRestPose) continue;

            Transform t = entry.Package.transform;
            t.localPosition = entry.StackRestLocalPos;
            t.localRotation = entry.StackRestLocalRot;
        }
    }

    private void CheckStackFalls()
    {
        if (!HasStackTop) return;

        for (int i = _carried.Count - 1; i >= 1; i--)
        {
            if (ShouldStackTopFall(_carried[i]))
            {
                ReleaseStackTop(i);
                return;
            }
        }

        if (_instability >= fallInstabilityThreshold)
            ReleaseStackTop(_carried.Count - 1);
    }

    private bool ShouldStackTopFall(CarriedEntry entry)
    {
        if (!entry.HasStackRestPose) return false;

        Transform t = entry.Package.transform;
        float slideOffset = Vector3.Distance(t.localPosition, entry.StackRestLocalPos);
        if (slideOffset >= stackFallSlideOffset && _instability > wiggleStartThreshold * 0.85f)
            return true;

        return Vector3.Angle(t.up, Vector3.up) >= maxStackTiltBeforeFall
               && _instability > wiggleStartThreshold * 0.75f;
    }

    private void ReleaseStackTop(int index)
    {
        if (index <= 0 || index >= _carried.Count) return;

        CarriedEntry entry = _carried[index];
        Transform topTransform = entry.Package.transform;
        topTransform.SetParent(null, true);

        SetPlayerCollisionIgnored(entry, false);
        RestorePhysics(entry);
        _carried.RemoveAt(index);

        _instability *= 0.6f;

        if (HasStackTop)
            balanceIndicator?.SetInstability(_instability, Vector2.up);
        else
        {
            ConfigureBottomForSingleCarry(_carried[0]);
            balanceIndicator?.EndStackBalance();
            _instability = 0f;
        }
    }

    private void ApplySpring(Rigidbody rb, Vector3 target, float spring, float damper)
    {
        Vector3 error = target - rb.position;
        Vector3 force = error * spring - rb.linearVelocity * damper;
        rb.AddForce(force, ForceMode.Force);
    }

    private void ApplyExtractionRotation(Rigidbody rb)
    {
        Quaternion target = GetSingleCarryTargetRotation();
        float t = rotationSpeed * Time.fixedDeltaTime;
        rb.MoveRotation(Quaternion.Slerp(rb.rotation, target, t));
    }

    private Quaternion GetSingleCarryTargetRotation()
    {
        float yaw = transform.eulerAngles.y + _holdYawOffset + defaultCarryRotationOffset.y;
        return Quaternion.Euler(
            defaultCarryRotationOffset.x,
            yaw,
            defaultCarryRotationOffset.z);
    }

    private Quaternion GetHoldWorldRotation()
    {
        if (alignSingleHeldPackageOnly && !HasStackTop)
            return GetSingleCarryTargetRotation();

        return holdPoint != null
            ? holdPoint.rotation
            : GetSingleCarryTargetRotation();
    }

    private void ApplyFixedHoldPointPose()
    {
        _holdYawOffset = 0f;
        if (holdPoint == null) return;

        holdPoint.localPosition = new Vector3(holdRight, -holdDown, holdForward);
        holdPoint.localRotation = Quaternion.identity;
    }

    private void ApplyAttachedHoldPose()
    {
        if (holdPoint == null) return;

        holdPoint.localPosition = new Vector3(holdRight, -holdDown, holdForward);

        // Single carry: package rotation is aligned upright in FixedUpdate.
        holdPoint.localRotation = Quaternion.identity;
    }

    private List<PackageData> FindStackedAbove(PackageData bottom)
    {
        var result  = new List<PackageData>();
        var visited = new HashSet<PackageData> { bottom };
        CollectAbove(bottom, result, visited);
        return result;
    }

    private void CollectAbove(PackageData bottom, List<PackageData> result, HashSet<PackageData> visited)
    {
        Collider col = bottom.GetComponent<Collider>();
        if (col == null) return;

        Bounds bounds = col.bounds;
        Vector3 center = bounds.center + Vector3.up * (bounds.extents.y + stackDetectHeight * 0.5f);
        Vector3 halfExtents = new Vector3(
            bounds.extents.x * 0.85f,
            stackDetectHeight,
            bounds.extents.z * 0.85f);

        Collider[] overlaps = Physics.OverlapBox(center, halfExtents, Quaternion.identity, pickupMask,
            QueryTriggerInteraction.Ignore);

        foreach (Collider other in overlaps)
        {
            PackageData pkg = other.GetComponentInParent<PackageData>();
            if (pkg == null || pkg.delivered || visited.Contains(pkg)) continue;
            if (pkg.transform.position.y < bottom.transform.position.y + 0.02f) continue;

            visited.Add(pkg);
            result.Add(pkg);
            CollectAbove(pkg, result, visited);
        }
    }

    private void PlaceHeldPackage(Transform camera)
    {
        if (_phase != CarryPhase.Attached || !IsCarrying) return;

        if (!TryGetPlacementPose(camera, out Vector3 position, out Quaternion rotation))
        {
            Debug.Log("[CarrySystem] No valid surface to place the package.");
            return;
        }

        CarriedEntry bottomEntry = _carried[0];
        Transform bottomTransform = bottomEntry.Package.transform;

        FreezeCarriedForRelease();

        bottomTransform.SetParent(null, true);
        bottomTransform.SetPositionAndRotation(position, rotation);

        if (HasStackTop)
        {
            for (int i = 1; i < _carried.Count; i++)
            {
                Transform t = _carried[i].Package.transform;
                if (t.parent != bottomTransform)
                    continue;

                t.localPosition = _carried[i].StackRestLocalPos;
                t.localRotation = _carried[i].StackRestLocalRot;
            }
        }

        ReleaseAllEntries();
    }

    private void FreezeCarriedForRelease()
    {
        foreach (var entry in _carried)
        {
            if (entry.Rigidbody == null) continue;
            entry.Rigidbody.linearVelocity  = Vector3.zero;
            entry.Rigidbody.angularVelocity = Vector3.zero;
            entry.Rigidbody.isKinematic     = true;
        }
    }

    public void ReleaseHeld()
    {
        if (!IsCarrying) return;

        FreezeCarriedForRelease();
        DetachAllFromHold();
        ReleaseAllEntries();
    }

    private void DetachAllFromHold()
    {
        for (int i = _carried.Count - 1; i >= 0; i--)
            _carried[i].Package.transform.SetParent(null, true);
    }

    private void ReleaseAllEntries()
    {
        foreach (var entry in _carried)
        {
            SetPlayerCollisionIgnored(entry, false);
            RestorePhysics(entry);
        }

        ClearTemporaryIgnores();
        balanceIndicator?.EndStackBalance();

        _carried.Clear();
        _phase              = CarryPhase.None;
        _holdYawOffset      = 0f;
        _heavyCarryTimer    = 0f;
        _instability        = 0f;
        _stackCarryTimer    = 0f;
        _pendingStackAttach = null;
        _stackFallers       = null;
        _carryWholeStack    = false;

        if (holdPoint != null)
            ApplyFixedHoldPointPose();
    }

    private static void RestorePhysics(CarriedEntry entry)
    {
        if (entry.Package.transform.parent != null)
            entry.Package.transform.SetParent(null, true);

        if (entry.Rigidbody != null)
        {
            entry.Rigidbody.isKinematic     = entry.WasKinematic;
            entry.Rigidbody.useGravity      = true;
            entry.Rigidbody.linearVelocity  = Vector3.zero;
            entry.Rigidbody.angularVelocity = Vector3.zero;
            entry.Rigidbody.linearDamping   = 0.5f;
            entry.Rigidbody.angularDamping  = 0.05f;
            entry.Rigidbody.Sleep();
        }

        if (entry.Collider != null)
        {
            entry.Collider.isTrigger = entry.WasTrigger;
            PackagePhysicsUtility.ApplyTo(entry.Collider);
        }
    }

    private void AddTemporaryIgnore(Collider a, Collider b)
    {
        if (a == null || b == null) return;
        Physics.IgnoreCollision(a, b, true);
        _temporaryIgnores.Add((a, b));
    }

    private void ClearTemporaryIgnores()
    {
        foreach (var (a, b) in _temporaryIgnores)
        {
            if (a != null && b != null)
                Physics.IgnoreCollision(a, b, false);
        }
        _temporaryIgnores.Clear();
    }

    private void SetPlayerCollisionIgnored(CarriedEntry entry, bool ignore)
    {
        if (entry.Collider == null || playerCollider == null) return;

        for (int i = 0; i < _carried.Count; i++)
        {
            if (_carried[i].Package != entry.Package) continue;
            if (_carried[i].IgnoringPlayer == ignore) return;

            Physics.IgnoreCollision(entry.Collider, playerCollider, ignore);
            CarriedEntry updated = _carried[i];
            updated.IgnoringPlayer = ignore;
            _carried[i] = updated;
            return;
        }
    }

    private void EnsurePlayerCollider()
    {
        if (playerCollider != null) return;

        CharacterController cc = GetComponent<CharacterController>();
        if (cc == null) return;

        var helper = new GameObject("CarryPlayerCollider");
        helper.transform.SetParent(transform, false);
        helper.transform.localPosition = cc.center;

        var capsule = helper.AddComponent<CapsuleCollider>();
        capsule.height = cc.height;
        capsule.radius = cc.radius;
        capsule.isTrigger = true;
        playerCollider = capsule;
    }

    private Quaternion GetPlacementRotation() =>
        IsStackCarrying && _carried.Count > 0
            ? _carried[0].Package.transform.rotation
            : GetSingleCarryTargetRotation();

    private bool TryGetPlacementPose(Transform camera, out Vector3 position, out Quaternion rotation)
    {
        position = default;
        rotation = GetPlacementRotation();

        if (camera == null || !IsCarrying) return false;

        Vector3 origin    = camera.position;
        Vector3 direction = camera.forward;

        RaycastHit? bestHit = null;
        RaycastHit[] hits = Physics.RaycastAll(origin, direction, maxPlaceRange, pickupMask,
            QueryTriggerInteraction.Ignore);

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (IsCarriedCollider(hit.collider)) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;

            bestHit = hit;
            break;
        }

        if (bestHit == null)
            return TryFallbackPlacement(camera, out position, out rotation);

        RaycastHit chosen = bestHit.Value;
        float bottomHeight = GetPackageSupportHeight(_carried[0]);

        if (Vector3.Dot(chosen.normal, Vector3.up) > 0.5f)
            position = chosen.point + Vector3.up * (bottomHeight + placeSurfaceSkin);
        else
            position = chosen.point + chosen.normal * placeSurfaceSkin;

        rotation = GetPlacementRotation();
        return true;
    }

    private bool IsCarriedCollider(Collider col)
    {
        foreach (var entry in _carried)
        {
            if (entry.Collider == col) return true;
        }
        return false;
    }

    private bool TryFallbackPlacement(Transform camera, out Vector3 position, out Quaternion rotation)
    {
        rotation = GetPlacementRotation();

        Vector3 probe = camera.position + camera.forward * 1.2f;
        probe.y = camera.position.y;

        if (Physics.Raycast(probe + Vector3.up * 0.5f, Vector3.down, out RaycastHit floorHit, 2f,
                pickupMask, QueryTriggerInteraction.Ignore))
        {
            float bottomHeight = GetPackageSupportHeight(_carried[0]);
            position = floorHit.point + Vector3.up * (bottomHeight + placeSurfaceSkin);
            return true;
        }

        position = probe;
        return false;
    }

    private void HandleScrollRotation(Mouse mouse)
    {
        if (!allowMouseWheelRotation) return;
        if (HasStackTop) return;

        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) < 0.01f || holdPoint == null) return;

        _holdYawOffset += Mathf.Sign(scroll) * mouseWheelRotationStep;
    }

    private static float GetPackageSupportHeight(CarriedEntry entry)
    {
        if (entry.Collider != null)
            return entry.Collider.bounds.extents.y;

        return entry.Package.transform.lossyScale.y * 0.5f;
    }

    private void UpdateHeavyCarryStress()
    {
        if (stressSystem == null) return;

        float totalWeight = 0f;
        foreach (var entry in _carried)
            totalWeight += entry.Package.weight;

        if (totalWeight > maxCarryWeight * 0.65f)
        {
            _heavyCarryTimer += Time.deltaTime;
            if (_heavyCarryTimer > 5f)
                stressSystem.AddStress(0.25f * Time.deltaTime);
        }
        else _heavyCarryTimer = 0f;
    }
}
