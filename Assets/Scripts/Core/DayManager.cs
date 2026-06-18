using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Drives the day lifecycle: Setup → Active → Ending → Report.
/// Work day runs 9:00 AM – 5:00 PM with two inbound delivery waves.
/// </summary>
public class DayManager : MonoBehaviour
{
    public enum DayState { Setup, Active, Ending, Report }

    [Header("Work Day")]
    [SerializeField] private float workDayStartHour = 9f;
    [SerializeField] private float workDayEndHour = 17f;
    [SerializeField] private float secondWaveHour = 13f;
    [Tooltip("Real-time seconds mapped to the full 9:00–17:00 work day.")]
    [SerializeField] private float workDayDurationSeconds = 480f;

    [Header("References")]
    public InboundDeliveryManager inboundDelivery;
    public PackageSpawner packageSpawner;
    public MailSystem mailSystem;
    public CustomerManager customerManager;
    public ScoreManager scoreManager;
    public DayReportUI dayReportUI;

    private DayState _state = DayState.Setup;
    private float _elapsed;
    private bool _wave1Started;
    private bool _wave2Started;

    public DayState State => _state;
    public float WorkDayStartHour => workDayStartHour;
    public float WorkDayEndHour => workDayEndHour;
    public float ElapsedTime => _elapsed;
    public float WorkDayDurationSeconds => workDayDurationSeconds;

    public float CurrentWorkHour =>
        workDayStartHour + (_elapsed / workDayDurationSeconds) * (workDayEndHour - workDayStartHour);

    public bool IsAfterWorkHours => CurrentWorkHour >= workDayEndHour - 0.001f;

    public float RemainingWorkSeconds =>
        Mathf.Max(0f, workDayDurationSeconds - _elapsed);

    public string FormattedWorkTime
    {
        get
        {
            float hour = CurrentWorkHour;
            int h = Mathf.FloorToInt(hour);
            int m = Mathf.FloorToInt((hour - h) * 60f);
            string suffix = h >= 12 ? "PM" : "AM";
            int displayHour = h > 12 ? h - 12 : (h == 0 ? 12 : h);
            return $"{displayHour:D2}:{m:D2} {suffix}";
        }
    }

    private void Start() => StartDay();

    private void Update()
    {
        if (_state != DayState.Active) return;

        _elapsed += Time.deltaTime;
        UpdateDeliveryWaves();
        TryFinishDay();
    }

    private void StartDay()
    {
        _state = DayState.Active;
        _elapsed = 0f;
        _wave1Started = false;
        _wave2Started = false;

        mailSystem?.ClearDay();

        int totalPackages = packageSpawner != null
            ? packageSpawner.RollDailyPackageCount()
            : 0;

        if (inboundDelivery == null)
            Debug.LogError("[DayManager] InboundDeliveryManager is not assigned.");
        else
            inboundDelivery.PrepareDay(totalPackages);

        Debug.Log($"[DayManager] Work day started at 9:00 AM — {totalPackages} packages scheduled in 2 waves.");
    }

    private void UpdateDeliveryWaves()
    {
        if (inboundDelivery == null) return;

        if (!_wave1Started)
        {
            _wave1Started = true;
            inboundDelivery.TryStartWave(0);
        }

        if (!_wave2Started && inboundDelivery.CanStartWave2
            && CurrentWorkHour >= secondWaveHour && !IsAfterWorkHours)
        {
            inboundDelivery.TryStartWave(1);
            _wave2Started = true;
        }

        if (IsAfterWorkHours)
            inboundDelivery.SkipRemainingWaves();
    }

    private void TryFinishDay()
    {
        if (!IsAfterWorkHours) return;
        if (inboundDelivery != null && inboundDelivery.IsBusy) return;
        if (inboundDelivery != null && inboundDelivery.HasPendingWaves) return;
        if (customerManager != null && customerManager.HasUnresolvedWork) return;

        EndDay();
    }

    public void EndDay()
    {
        if (_state == DayState.Ending || _state == DayState.Report) return;
        _state = DayState.Ending;

        int broken = 0;
        if (inboundDelivery != null)
        {
            foreach (PackageData pkg in inboundDelivery.AllSpawnedToday)
            {
                if (pkg != null && pkg.condition == PackageCondition.Broken)
                    broken++;
            }
        }

        scoreManager?.RegisterBrokenPackages(broken);

        Debug.Log("[DayManager] Work day finished at 5:00 PM.");
        StartCoroutine(ShowReportDelay(2f));
    }

    private IEnumerator ShowReportDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        _state = DayState.Report;

        DayReport report = scoreManager?.GetReport() ?? new DayReport();
        dayReportUI?.Show(report);
    }
}
