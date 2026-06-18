using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runs inbound delivery waves: truck arrive → unload over time → wait for pickup → truck leave.
/// Does not instantiate the truck — only triggers animation on a scene reference.
/// </summary>
public class InboundDeliveryManager : MonoBehaviour
{
    [Header("References")]
    public DeliveryTruckController truck;
    public PackageSpawner packageSpawner;
    public MailSystem mailSystem;

    [Header("Unload")]
    [SerializeField] private float unloadDuration = 10f;

    private int _wave1Count;
    private int _wave2Count;
    private bool _wave1Done;
    private bool _wave2Done;
    private bool _wave2Skipped;

    private InboundWaveState _activeWave;
    private readonly List<PackageData> _allSpawnedToday = new();

    public bool IsBusy => _activeWave != null;

    public bool HasPendingWaves =>
        !_wave1Done || (_wave2Count > 0 && !_wave2Done && !_wave2Skipped);

    public bool CanStartWave2 =>
        _wave1Done && _wave2Count > 0 && !_wave2Done && !_wave2Skipped && !IsBusy;

    public IReadOnlyList<PackageData> AllSpawnedToday => _allSpawnedToday;

    public event Action<int> OnWaveStarted;
    public event Action<int> OnWaveCompleted;

    public void PrepareDay(int totalPackages)
    {
        _allSpawnedToday.Clear();
        _wave1Done = false;
        _wave2Done = false;
        _wave2Skipped = false;
        _activeWave = null;

        totalPackages = Mathf.Max(1, totalPackages);
        _wave1Count = Mathf.Max(1, totalPackages / 2);
        _wave2Count = Mathf.Max(0, totalPackages - _wave1Count);

        packageSpawner?.ResetDailySpawnState();
    }

    public void TryStartWave(int waveIndex)
    {
        if (IsBusy) return;

        if (waveIndex == 0)
        {
            if (_wave1Done) return;
            StartCoroutine(RunWave(0, _wave1Count));
            return;
        }

        if (waveIndex == 1)
        {
            if (_wave2Done || _wave2Skipped || _wave2Count <= 0) return;
            StartCoroutine(RunWave(1, _wave2Count));
        }
    }

    public void SkipRemainingWaves()
    {
        if (IsBusy) return;

        if (_wave2Count > 0 && !_wave2Done && !_wave2Skipped)
        {
            _wave2Skipped = true;
            _wave2Done = true;
            OnWaveCompleted?.Invoke(1);
            Debug.Log("[InboundDeliveryManager] Wave 2 skipped — work day ended.");
        }
    }

    public void NotifyPackageCollected(PackageData package)
    {
        if (package == null) return;
        package.collectedFromDelivery = true;
        _activeWave?.MarkCollected(package);
    }

    private IEnumerator RunWave(int waveIndex, int packageCount)
    {
        if (truck == null || packageSpawner == null)
        {
            Debug.LogError("[InboundDeliveryManager] Truck or PackageSpawner is not assigned.");
            yield break;
        }

        _activeWave = new InboundWaveState(waveIndex);
        OnWaveStarted?.Invoke(waveIndex);

        bool arriveDone = false;
        truck.TriggerArrive(() => arriveDone = true);
        while (!arriveDone)
            yield return null;

        truck.TriggerUnload();

        yield return packageSpawner.SpawnPackagesOverTime(packageCount, unloadDuration, pkg =>
        {
            if (pkg == null) return;

            _allSpawnedToday.Add(pkg);
            _activeWave.Register(pkg);
            mailSystem?.RegisterPackage(pkg);
        });

        _activeWave.MarkUnloadingComplete();

        while (!_activeWave.AllCollected)
            yield return null;

        bool leaveDone = false;
        truck.TriggerLeave(() => leaveDone = true);
        while (!leaveDone)
            yield return null;

        if (waveIndex == 0) _wave1Done = true;
        else _wave2Done = true;

        OnWaveCompleted?.Invoke(waveIndex);
        _activeWave = null;

        Debug.Log($"[InboundDeliveryManager] Wave {waveIndex + 1} complete.");
    }

    private sealed class InboundWaveState
    {
        private readonly HashSet<PackageData> _uncollected = new();

        public int WaveIndex { get; }
        public bool UnloadingComplete { get; private set; }

        public bool AllCollected => UnloadingComplete && _uncollected.Count == 0;

        public InboundWaveState(int waveIndex) => WaveIndex = waveIndex;

        public void Register(PackageData package) => _uncollected.Add(package);

        public void MarkUnloadingComplete() => UnloadingComplete = true;

        public void MarkCollected(PackageData package) => _uncollected.Remove(package);
    }
}
