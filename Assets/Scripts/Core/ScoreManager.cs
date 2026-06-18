using UnityEngine;

[System.Serializable]
public class DayReport
{
    public int   correctDeliveries;
    public int   wrongAttempts;
    public int   damagedDeliveries;
    public int   brokenPackages;
    public float averageWaitTime;
    public float finalScore;
    public float stressLevel;
}

/// <summary>
/// Tracks all scoring events during a day and produces a DayReport on request.
/// </summary>
public class ScoreManager : MonoBehaviour
{
    public StressSystem stressSystem;

    private int   _correct;
    private int   _wrong;
    private int   _damaged;
    private int   _broken;
    private float _totalWaitTime;
    private int   _waitTimeSamples;

    public void RegisterCorrectDelivery(Customer customer, bool packageDamaged)
    {
        _correct++;
        if (packageDamaged) _damaged++;

        // Estimate wait time from patience ratio (lower ratio = waited longer)
        var pkg    = customer.ExpectedPackage;
        float maxT = (pkg?.cargoCompany != null) ? 120f * pkg.cargoCompany.patienceMultiplier : 120f;
        float waited = (1f - customer.PatienceRatio) * maxT;
        _totalWaitTime += waited;
        _waitTimeSamples++;
    }

    public void RegisterWrongDelivery() => _wrong++;

    public void RegisterBrokenPackages(int count) => _broken += count;

    public DayReport GetReport()
    {
        float avgWait = _waitTimeSamples > 0 ? _totalWaitTime / _waitTimeSamples : 0f;

        float score = _correct  * 100f
                    - _wrong    *  20f
                    - _damaged  *  30f
                    - _broken   *  50f;

        return new DayReport
        {
            correctDeliveries  = _correct,
            wrongAttempts      = _wrong,
            damagedDeliveries  = _damaged,
            brokenPackages     = _broken,
            averageWaitTime    = avgWait,
            finalScore         = Mathf.Max(0f, score),
            stressLevel        = stressSystem != null ? stressSystem.StressLevel : 0f
        };
    }
}
