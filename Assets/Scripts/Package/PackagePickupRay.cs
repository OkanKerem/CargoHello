using UnityEngine;

/// <summary>
/// Finds packages in front of the camera. Uses sphere cast plus a close-range overlap
/// so pickup works when standing right on top of a box (plain raycasts often miss then).
/// </summary>
public static class PackagePickupRay
{
    private const float Skin = 0.08f;
    private const float SphereRadius = 0.18f;
    private const float CloseProbeDistance = 0.35f;
    private const float CloseProbeRadius = 0.55f;

    public static bool TryFindPackage(Transform viewTransform, float maxRange, LayerMask mask, out PackageData package)
    {
        package = null;
        if (viewTransform == null) return false;

        Vector3 origin = viewTransform.position;
        Vector3 direction = viewTransform.forward;

        // Sphere cast from slightly in front of the eyes — avoids missing when inside/near collider.
        Vector3 castOrigin = origin + direction * Skin;
        if (Physics.SphereCast(castOrigin, SphereRadius, direction, out RaycastHit hit,
                maxRange, mask, QueryTriggerInteraction.Ignore))
        {
            package = hit.collider.GetComponentInParent<PackageData>();
            if (IsValid(package)) return true;
        }

        // Close range fallback: grab nearest package in front of the player.
        Vector3 probeCenter = origin + direction * CloseProbeDistance;
        Collider[] overlaps = Physics.OverlapSphere(probeCenter, CloseProbeRadius, mask,
            QueryTriggerInteraction.Ignore);

        float bestScore = float.MaxValue;
        foreach (Collider col in overlaps)
        {
            PackageData candidate = col.GetComponentInParent<PackageData>();
            if (!IsValid(candidate)) continue;

            Vector3 toPackage = col.bounds.center - origin;
            if (toPackage.sqrMagnitude > (maxRange + CloseProbeRadius) * (maxRange + CloseProbeRadius))
                continue;

            // Prefer boxes the player is actually looking at.
            float angle = Vector3.Angle(direction, toPackage);
            if (angle > 75f) continue;

            float score = angle + toPackage.magnitude * 0.25f;
            if (score < bestScore)
            {
                bestScore = score;
                package = candidate;
            }
        }

        return package != null;
    }

    public static bool RaycastView(Transform viewTransform, float maxRange, LayerMask mask, out RaycastHit hit)
    {
        hit = default;
        if (viewTransform == null) return false;

        Vector3 origin = viewTransform.position + viewTransform.forward * Skin;
        return Physics.SphereCast(origin, SphereRadius, viewTransform.forward, out hit,
            maxRange, mask, QueryTriggerInteraction.Ignore);
    }

    private static bool IsValid(PackageData package) =>
        package != null && !package.delivered;
}
