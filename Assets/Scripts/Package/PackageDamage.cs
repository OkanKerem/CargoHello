using UnityEngine;

[RequireComponent(typeof(PackageData))]
public class PackageDamage : MonoBehaviour
{
    [Header("Impact Thresholds (m/s)")]
    [Tooltip("Impact speed required to cause slight damage (normal package).")]
    [SerializeField] private float slightDamageThreshold = 5f;
    [SerializeField] private float damageThreshold = 10f;
    [SerializeField] private float brokenThreshold = 18f;

    [Tooltip("Fragile packages are this many times more sensitive. E.g. 0.4 means 40% of normal threshold.")]
    [SerializeField] private float fragileThresholdMultiplier = 0.4f;

    [Tooltip("Minimum seconds between damage checks to prevent multiple hits per collision.")]
    [SerializeField] private float impactCooldown = 0.25f;

    private PackageData _data;
    private float _lastImpactTime = -99f;

    private void Awake() => _data = GetComponent<PackageData>();

    private void OnCollisionEnter(Collision collision)
    {
        if (Time.time - _lastImpactTime < impactCooldown) return;
        _lastImpactTime = Time.time;

        float impactSpeed = collision.relativeVelocity.magnitude;

        // Scale thresholds down for fragile packages
        float mult = _data.isFragile ? fragileThresholdMultiplier : 1f;
        float slight = slightDamageThreshold * mult;
        float medium = damageThreshold * mult;
        float heavy  = brokenThreshold * mult;

        if      (impactSpeed >= heavy)  _data.SetCondition(PackageCondition.Broken);
        else if (impactSpeed >= medium) _data.SetCondition(PackageCondition.Damaged);
        else if (impactSpeed >= slight) _data.SetCondition(PackageCondition.SlightlyDamaged);
    }
}
