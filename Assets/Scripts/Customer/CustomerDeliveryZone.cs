using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Counter drop-off tray for one customer. Player places the package here;
/// correct packages are accepted automatically after a short delay.
/// </summary>
[RequireComponent(typeof(Collider))]
public class CustomerDeliveryZone : MonoBehaviour
{
    [Header("Customer")]
    public Customer customer;

    [Header("Detection")]
    [SerializeField] private LayerMask packageDetectionLayer = ~0;
    [SerializeField] private float restingVelocityThreshold = 0.45f;
    [SerializeField] private float restingAngularThreshold = 0.75f;

    [Header("Delivery")]
    [SerializeField] private float deliveryAcceptDelay = 0.65f;
    [SerializeField] private float wrongPackagePenalty = 8f;
    [SerializeField] private float damagedPackagePenalty = 6f;
    [SerializeField] private bool autoAcceptCorrectPackage = true;
    [SerializeField] private bool requireCustomerPresent = true;
    [SerializeField] private bool onePackageAtATime = true;

    [Header("Highlight")]
    [SerializeField] private bool zoneHighlightOnHover = true;
    [SerializeField] private bool zoneHighlightForActiveCustomer = true;
    [SerializeField] public Renderer[] highlightRenderers;
    [SerializeField] private Color hoverHighlightColor = new(0.55f, 0.75f, 0.95f, 1f);
    [SerializeField] private Color targetHighlightColor = new(0.45f, 0.92f, 0.55f, 1f);

    private Collider _zoneCollider;
    private CarrySystem _carrySystem;
    private PackageData _currentPackage;
    private Coroutine _evaluateRoutine;
    private bool _hoverHighlighted;
    private bool _targetHighlighted;
    private Color _defaultHighlightColor = Color.white;

    public PackageData CurrentPackage => _currentPackage;
    public bool HasCustomer => customer != null;

    public event Action<CustomerDeliveryZone, PackageData> OnPackagePlacedInCustomerZone;
    public event Action<CustomerDeliveryZone, PackageData> OnCorrectPackageDelivered;
    public event Action<CustomerDeliveryZone, PackageData> OnWrongPackagePlaced;
    public event Action<CustomerDeliveryZone, Customer, PackageData> OnCustomerAcceptedPackage;
    public event Action<CustomerDeliveryZone, Customer, PackageData> OnCustomerRejectedPackage;

    private void Awake()
    {
        _zoneCollider = GetComponent<Collider>();
        if (_zoneCollider != null)
            _zoneCollider.isTrigger = true;

        if (customer == null)
            customer = GetComponentInParent<Customer>();
    }

    private void Start()
    {
        _carrySystem = FindFirstObjectByType<CarrySystem>();
        CacheDefaultHighlightColor();
    }

    private void OnTriggerEnter(Collider other) => RegisterPackage(other);
    private void OnTriggerStay(Collider other) => RegisterPackage(other);

    private void RegisterPackage(Collider other)
    {
        if (!isActiveAndEnabled) return;

        PackageData pkg = other.GetComponentInParent<PackageData>();
        if (!IsEligiblePackage(pkg)) return;

        if (onePackageAtATime && _currentPackage != null && _currentPackage != pkg)
            return;

        if (_currentPackage == pkg && _evaluateRoutine != null)
            return;

        _currentPackage = pkg;
        OnPackagePlacedInCustomerZone?.Invoke(this, pkg);

        if (_evaluateRoutine != null)
            StopCoroutine(_evaluateRoutine);

        if (autoAcceptCorrectPackage)
            _evaluateRoutine = StartCoroutine(EvaluatePackageAfterDelay(pkg));
    }

    private IEnumerator EvaluatePackageAfterDelay(PackageData pkg)
    {
        yield return new WaitForSeconds(deliveryAcceptDelay);

        if (pkg == null || !IsPackageStillInZone(pkg))
        {
            ClearCurrentIfMatches(pkg);
            yield break;
        }

        if (requireCustomerPresent && (customer == null || !customer.IsWaiting))
        {
            ClearCurrentIfMatches(pkg);
            yield break;
        }

        if (customer == null)
            yield break;

        if (customer.IsExpectedPackage(pkg))
            AcceptPackage(pkg);
        else
            RejectPackage(pkg);
    }

    private void AcceptPackage(PackageData pkg)
    {
        OnCorrectPackageDelivered?.Invoke(this, pkg);
        OnCustomerAcceptedPackage?.Invoke(this, customer, pkg);

        bool damaged = pkg.condition >= PackageCondition.Damaged;
        if (damaged && damagedPackagePenalty > 0f)
            customer.ApplyDamagedDeliveryStress(damagedPackagePenalty);

        customer.CompleteDeliveryFromZone(pkg);
        _currentPackage = null;
        _evaluateRoutine = null;
    }

    private void RejectPackage(PackageData pkg)
    {
        OnWrongPackagePlaced?.Invoke(this, pkg);
        OnCustomerRejectedPackage?.Invoke(this, customer, pkg);
        customer.RejectDeliveryFromZone(pkg, wrongPackagePenalty);
        _currentPackage = null;
        _evaluateRoutine = null;
    }

    public bool MatchesHeldPackage(PackageData held) =>
        customer != null && held != null && customer.IsExpectedPackage(held);

    public string GetInteractionHint(bool playerCarrying)
    {
        if (customer == null || !customer.IsWaiting)
            return string.Empty;

        if (playerCarrying)
            return $"Place package in tray — {customer.CustomerName}";

        return $"Delivery tray — {customer.CustomerName}";
    }

    public void SetHoverHighlight(bool enabled)
    {
        if (!zoneHighlightOnHover)
            return;

        _hoverHighlighted = enabled && customer != null && customer.IsWaiting;
        UpdateHighlightVisual();
    }

    public void SetTargetHighlight(bool enabled)
    {
        if (!zoneHighlightForActiveCustomer)
            return;

        _targetHighlighted = enabled && customer != null && customer.IsWaiting;
        UpdateHighlightVisual();
    }

    private void UpdateHighlightVisual()
    {
        if (highlightRenderers == null || highlightRenderers.Length == 0)
            return;

        bool show = _targetHighlighted || _hoverHighlighted;
        Color color = _targetHighlighted ? targetHighlightColor
            : _hoverHighlighted ? hoverHighlightColor
            : _defaultHighlightColor;

        foreach (Renderer renderer in highlightRenderers)
        {
            if (renderer == null || renderer.material == null) continue;
            if (renderer.material.HasProperty("_BaseColor"))
                renderer.material.SetColor("_BaseColor", color);
        }
    }

    private void CacheDefaultHighlightColor()
    {
        if (highlightRenderers == null || highlightRenderers.Length == 0)
            return;

        Renderer renderer = highlightRenderers[0];
        if (renderer != null && renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty("_BaseColor"))
            _defaultHighlightColor = renderer.sharedMaterial.GetColor("_BaseColor");
    }

    private bool IsEligiblePackage(PackageData pkg)
    {
        if (pkg == null || pkg.delivered) return false;
        if ((packageDetectionLayer.value & (1 << pkg.gameObject.layer)) == 0)
            return false;

        if (_carrySystem != null && _carrySystem.IsPackageCarried(pkg))
            return false;

        Rigidbody rb = pkg.GetComponent<Rigidbody>();
        if (rb == null || rb.isKinematic)
            return false;

        return rb.linearVelocity.sqrMagnitude <= restingVelocityThreshold * restingVelocityThreshold
            && rb.angularVelocity.sqrMagnitude <= restingAngularThreshold * restingAngularThreshold;
    }

    private bool IsPackageStillInZone(PackageData pkg)
    {
        if (pkg == null || _zoneCollider == null) return false;
        Collider pkgCol = pkg.GetComponent<Collider>();
        if (pkgCol == null) return false;
        return _zoneCollider.bounds.Intersects(pkgCol.bounds);
    }

    private void ClearCurrentIfMatches(PackageData pkg)
    {
        if (_currentPackage == pkg)
            _currentPackage = null;
    }
}
