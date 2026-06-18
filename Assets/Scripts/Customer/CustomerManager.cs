using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Listens for MailSystem.OnNotificationSent, then spawns customers at the counter
/// after a cargo-company-adjusted delay.
/// Tells DayManager when every notified customer has been resolved.
/// </summary>
public class CustomerManager : MonoBehaviour
{
    [Header("Spawn")]
    [Tooltip("Prefab that has a Customer component + Collider.")]
    public GameObject customerPrefab;
    public Transform  counterPosition;

    [Header("Arrival Delay (seconds)")]
    [SerializeField] private float minDelay = 25f;
    [SerializeField] private float maxDelay = 75f;

    [Header("References")]
    public MailSystem mailSystem;
    public ScoreManager scoreManager;
    public StressSystem stressSystem;

    private int _totalExpected;
    private int _totalResolved;
    private int _spawnSlot;

    public bool HasUnresolvedWork
    {
        get
        {
            if (_totalResolved < _totalExpected) return true;

            foreach (Customer customer in FindObjectsByType<Customer>(FindObjectsSortMode.None))
            {
                if (customer != null && customer.IsWaiting)
                    return true;
            }

            return false;
        }
    }

    public event Action OnAllCustomersResolved;

    private void OnEnable()
    {
        if (mailSystem != null)
            mailSystem.OnNotificationSent += ScheduleCustomer;
    }

    private void OnDisable()
    {
        if (mailSystem != null)
            mailSystem.OnNotificationSent -= ScheduleCustomer;
    }

    private void ScheduleCustomer(PackageData package)
    {
        _totalExpected++;

        float delay = UnityEngine.Random.Range(minDelay, maxDelay);
        if (package.cargoCompany != null)
            delay *= package.cargoCompany.arrivalDelayMultiplier;

        StartCoroutine(SpawnAfterDelay(package, delay));
    }

    private IEnumerator SpawnAfterDelay(PackageData package, float delay)
    {
        yield return new WaitForSeconds(delay);
        SpawnCustomer(package);
    }

    private void SpawnCustomer(PackageData package)
    {
        if (customerPrefab == null || counterPosition == null)
        {
            Debug.LogWarning("[CustomerManager] customerPrefab or counterPosition not set.");
            MarkResolved();
            return;
        }

        GameObject obj = Instantiate(customerPrefab, GetSpawnPosition(), counterPosition.rotation);
        Customer   customer = obj.GetComponent<Customer>();

        if (customer == null) { Destroy(obj); MarkResolved(); return; }

        float patienceMultiplier = package.cargoCompany != null
            ? package.cargoCompany.patienceMultiplier
            : 1f;

        customer.Initialize(package, patienceMultiplier, stressSystem);
        customer.OnDeliveryAttempt += OnDeliveryAttempt;
        customer.OnCustomerLeft    += OnCustomerLeft;
    }

    private Vector3 GetSpawnPosition()
    {
        if (counterPosition == null)
            return Vector3.zero;

        int slot = _spawnSlot % 3;
        _spawnSlot++;
        return counterPosition.position + counterPosition.right * (slot - 1) * 1.1f;
    }

    private void OnDeliveryAttempt(Customer customer, bool success, PackageData package)
    {
        if (success)
        {
            bool damaged = package.condition >= PackageCondition.Damaged;
            scoreManager?.RegisterCorrectDelivery(customer, damaged);
            if (damaged) stressSystem?.AddStress(6f);
        }
        else
        {
            scoreManager?.RegisterWrongDelivery();
            stressSystem?.AddStress(10f);
        }
    }

    private void OnCustomerLeft(Customer customer)
    {
        customer.OnDeliveryAttempt -= OnDeliveryAttempt;
        customer.OnCustomerLeft    -= OnCustomerLeft;
        MarkResolved();
    }

    private void MarkResolved()
    {
        _totalResolved++;
        if (_totalExpected > 0 && _totalResolved >= _totalExpected)
            OnAllCustomersResolved?.Invoke();
    }
}
