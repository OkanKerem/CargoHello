using System;
using UnityEngine;

/// <summary>
/// Tracks the player's stress level (0-100).  
/// High stress reduces carry stability and adds camera shake.
/// </summary>
public class StressSystem : MonoBehaviour
{
    [Header("Limits")]
    [SerializeField] private float maxStress = 100f;

    [Header("Decay")]
    [Tooltip("Stress lost per second passively.")]
    [SerializeField] private float passiveDecayRate = 0.5f;
    [Tooltip("Extra stress lost per second when the player is in the break area.")]
    [SerializeField] private float breakAreaDecayBonus = 25f;

    private float _stress;
    private bool _inBreakArea;

    // How much this stress level penalises movement speed (0 = none, up to 0.20 at max stress).
    public float CarryPenalty => Mathf.Lerp(0f, 0.20f, StressRatio);

    // 0–1 normalised stress ratio
    public float StressRatio => _stress / maxStress;
    public float StressLevel => _stress;

    public event Action<float> OnStressChanged;

    private void Update()
    {
        float decayRate = _inBreakArea
            ? passiveDecayRate + breakAreaDecayBonus
            : passiveDecayRate;

        AddStress(-decayRate * Time.deltaTime);
    }

    public void AddStress(float amount)
    {
        float prev = _stress;
        _stress = Mathf.Clamp(_stress + amount, 0f, maxStress);
        if (!Mathf.Approximately(prev, _stress))
            OnStressChanged?.Invoke(_stress);
    }

    public void SetBreakArea(bool inBreak) => _inBreakArea = inBreak;
}
