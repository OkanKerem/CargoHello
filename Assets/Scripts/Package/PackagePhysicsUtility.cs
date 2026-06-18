using UnityEngine;

/// <summary>
/// Shared package Physic Material — stable stacking, no bounce on drop.
/// </summary>
public static class PackagePhysicsUtility
{
    private const string MaterialResourcePath = "Physics/PackagePhysicMaterial";

    private static PhysicsMaterial _cachedMaterial;

    public static PhysicsMaterial PackageMaterial
    {
        get
        {
            if (_cachedMaterial == null)
                _cachedMaterial = Resources.Load<PhysicsMaterial>(MaterialResourcePath);

            return _cachedMaterial;
        }
    }

    public static void ApplyTo(GameObject packageRoot)
    {
        if (packageRoot == null) return;

        foreach (Collider col in packageRoot.GetComponentsInChildren<Collider>())
            ApplyTo(col);
    }

    public static void ApplyTo(Collider col)
    {
        if (col == null || PackageMaterial == null) return;
        col.material = PackageMaterial;
    }
}
