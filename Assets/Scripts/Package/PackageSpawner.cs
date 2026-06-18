using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PackageSpawner : MonoBehaviour
{
    [Header("Spawn Settings")]
    [Tooltip("Centre of the receiving area where packages land.")]
    public Transform spawnArea;
    [SerializeField] private float spawnAreaRadius = 2f;
    [SerializeField] private float spawnHeight = 0.8f;
    [SerializeField] private int minPackages = 10;
    [SerializeField] private int maxPackages = 15;

    [Header("Box Prefabs")]
    [Tooltip("Assign your box prefabs here. Weight is randomized per entry, then applied to Rigidbody.")]
    public PackagePrefabEntry[] boxPrefabs;

    [Header("Companies")]
    public CargoCompanySO[] availableCompanies;

    private static readonly string[] CustomerNames =
    {
        "Alex Yilmaz", "Berke Kaya", "Ceren Demir", "Deniz Arslan", "Emre Sahin",
        "Fatma Ozturk", "Gokhan Celik", "Hande Yildiz", "Ibrahim Kurt", "Jasmine Polat",
        "Kemal Acar", "Leyla Erdogan", "Murat Simsek", "Nadia Ozkan", "Okan Bulut"
    };

    private int _spawnIndex;
    private List<string> _namePool;

    public int RollDailyPackageCount() => Random.Range(minPackages, maxPackages + 1);

    public void ResetDailySpawnState()
    {
        _spawnIndex = 0;
        _namePool = new List<string>(CustomerNames);
    }

    public IEnumerator SpawnPackagesOverTime(int count, float duration, System.Action<PackageData> onSpawned)
    {
        if (count <= 0)
            yield break;

        EnsureNamePool();
        float interval = duration / count;

        for (int i = 0; i < count; i++)
        {
            PackageData pkg = SpawnSinglePackage();
            if (pkg != null)
                onSpawned?.Invoke(pkg);

            if (i < count - 1)
                yield return new WaitForSeconds(interval);
        }
    }

    private PackageData SpawnSinglePackage()
    {
        EnsureNamePool();

        if (availableCompanies == null || availableCompanies.Length == 0)
        {
            Debug.LogWarning("[PackageSpawner] No cargo companies assigned.");
            return null;
        }

        if (boxPrefabs == null || boxPrefabs.Length == 0)
        {
            Debug.LogWarning("[PackageSpawner] No box prefabs assigned.");
            return null;
        }

        PackagePrefabEntry boxEntry = PickRandomBoxEntry();
        if (boxEntry?.prefab == null)
            return null;

        CargoCompanySO company = availableCompanies[Random.Range(0, availableCompanies.Length)];
        float weight = Random.Range(boxEntry.weightRange.x, boxEntry.weightRange.y);
        bool isFragile = Random.value < company.fragileChance;
        bool preDamaged = Random.value < company.damagedChance;

        Vector2 circle = Random.insideUnitCircle * spawnAreaRadius;
        Vector3 spawnPos = (spawnArea != null ? spawnArea.position : Vector3.zero)
                           + new Vector3(circle.x, spawnHeight + _spawnIndex * 0.08f, circle.y);
        Quaternion spawnRot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        float spawnScale = Random.Range(boxEntry.scaleRange.x, boxEntry.scaleRange.y) * boxEntry.scaleMultiplier;

        GameObject pkgObject = Instantiate(boxEntry.prefab, spawnPos, spawnRot);
        pkgObject.transform.localScale = boxEntry.prefab.transform.localScale * spawnScale;
        pkgObject.name = $"Pkg_{_spawnIndex:D2}";

        if (spawnArea != null)
            pkgObject.transform.SetParent(spawnArea, true);

        PackageData data = EnsurePackageComponents(pkgObject);
        data.cargoCompany = company;
        float volumeScale = spawnScale * spawnScale * spawnScale;
        data.weight = Mathf.Max(0.1f, weight * volumeScale);
        data.isFragile = isFragile;
        data.customerName = _namePool.Count > 0
            ? _namePool[Random.Range(0, _namePool.Count)]
            : $"Customer {_spawnIndex}";
        if (_namePool.Contains(data.customerName))
            _namePool.Remove(data.customerName);
        data.trackingNumber = BuildTrackingNumber(company, _spawnIndex);
        data.ApplyPhysicalProperties();

        if (preDamaged)
            data.SetCondition(PackageCondition.SlightlyDamaged);

        ApplyPackageLayer(pkgObject);
        data.RefreshLabel();

        _spawnIndex++;
        return data;
    }

    private void EnsureNamePool()
    {
        if (_namePool == null || _namePool.Count == 0)
            _namePool = new List<string>(CustomerNames);
    }

    private PackagePrefabEntry PickRandomBoxEntry()
    {
        int attempts = boxPrefabs.Length;
        while (attempts-- > 0)
        {
            var entry = boxPrefabs[Random.Range(0, boxPrefabs.Length)];
            if (entry != null && entry.prefab != null)
                return entry;
        }

        return null;
    }

    private static PackageData EnsurePackageComponents(GameObject pkg)
    {
        if (pkg.GetComponent<Rigidbody>() == null)
            pkg.AddComponent<Rigidbody>();

        if (pkg.GetComponent<Collider>() == null)
            pkg.AddComponent<BoxCollider>();

        PackageData data = pkg.GetComponent<PackageData>();
        if (data == null)
            data = pkg.AddComponent<PackageData>();

        if (pkg.GetComponent<PackageDamage>() == null)
            pkg.AddComponent<PackageDamage>();

        return data;
    }

    private static void ApplyPackageLayer(GameObject pkg)
    {
        int packageLayer = LayerMask.NameToLayer("Package");
        if (packageLayer < 0) return;

        pkg.layer = packageLayer;
        foreach (Transform child in pkg.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = packageLayer;
    }

    private string BuildTrackingNumber(CargoCompanySO company, int index)
    {
        string prefix = company.companyName.Length >= 3
            ? company.companyName.Substring(0, 3).ToUpper()
            : company.companyName.ToUpper();
        return $"{prefix}{Random.Range(10000, 99999)}{index:D2}";
    }
}
