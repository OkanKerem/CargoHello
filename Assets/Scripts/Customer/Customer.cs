using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Customer waiting at the counter. Delivery happens via CustomerDeliveryZone,
/// not by interacting while holding the package.
/// </summary>
public class Customer : MonoBehaviour
{
    [SerializeField] private float defaultPatience = 120f;
    [Tooltip("Stress added to the player each second the customer is impatient (below 30% patience).")]
    [SerializeField] private float impatientStressPerSec = 0.8f;

    [Header("Delivery Zone")]
    [Tooltip("Optional. Auto-finds a child CustomerDeliveryZone if empty.")]
    public CustomerDeliveryZone deliveryZone;

    private string      _customerName;
    private string      _trackingNumber;
    private PackageData _expectedPackage;
    private float       _patienceTimer;
    private float       _maxPatience;
    private bool        _isWaiting;
    private bool        _resolved;

    public string      CustomerName    => _customerName;
    public string      TrackingNumber  => _trackingNumber;
    public float       PatienceRatio   => _maxPatience > 0f ? _patienceTimer / _maxPatience : 0f;
    public PackageData ExpectedPackage => _expectedPackage;
    public bool        Resolved        => _resolved;
    public bool        IsWaiting       => _isWaiting && !_resolved;

    public event Action<Customer, bool, PackageData> OnDeliveryAttempt;
    public event Action<Customer>                    OnCustomerLeft;
    public event Action<Customer>                    OnImpatient;

    private StressSystem _stressSystem;
    private bool         _wasImpatient;

    public void Initialize(PackageData package, float patienceMultiplier, StressSystem stress = null)
    {
        _expectedPackage = package;
        _customerName    = package.customerName;
        _trackingNumber  = package.trackingNumber;
        _maxPatience     = defaultPatience * patienceMultiplier;
        _patienceTimer   = _maxPatience;
        _isWaiting       = true;
        _resolved        = false;
        _stressSystem    = stress;

        if (deliveryZone == null)
            deliveryZone = GetComponentInChildren<CustomerDeliveryZone>(true);

        if (deliveryZone != null && deliveryZone.customer == null)
            deliveryZone.customer = this;
    }

    private void Update()
    {
        if (!_isWaiting || _resolved) return;

        _patienceTimer -= Time.deltaTime;

        bool impatient = PatienceRatio < 0.3f;
        if (impatient && !_wasImpatient) OnImpatient?.Invoke(this);
        if (impatient && _stressSystem != null)
            _stressSystem.AddStress(impatientStressPerSec * Time.deltaTime);
        _wasImpatient = impatient;

        if (_patienceTimer <= 0f)
            Leave(false);
    }

    public bool IsExpectedPackage(PackageData pkg) =>
        pkg != null && pkg.trackingNumber == _trackingNumber;

    public void CompleteDeliveryFromZone(PackageData pkg)
    {
        if (!_isWaiting || _resolved || !IsExpectedPackage(pkg))
            return;

        pkg.delivered = true;
        pkg.gameObject.SetActive(false);
        OnDeliveryAttempt?.Invoke(this, true, pkg);
        Leave(true);
    }

    public void RejectDeliveryFromZone(PackageData pkg, float stressPenalty)
    {
        if (!_isWaiting || _resolved)
            return;

        OnDeliveryAttempt?.Invoke(this, false, pkg);
        _stressSystem?.AddStress(stressPenalty);
    }

    public void ApplyDamagedDeliveryStress(float penalty) =>
        _stressSystem?.AddStress(penalty);

    private void Leave(bool satisfied)
    {
        _isWaiting = false;
        _resolved  = true;
        OnCustomerLeft?.Invoke(this);
        StartCoroutine(DisableAfterDelay(satisfied ? 1.5f : 0.8f));
    }

    private IEnumerator DisableAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        gameObject.SetActive(false);
    }
}
