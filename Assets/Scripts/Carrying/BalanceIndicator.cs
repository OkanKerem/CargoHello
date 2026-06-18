using System;
using UnityEngine;

/// <summary>
/// Balance UI for stacked carrying only.
/// Displays a warning offset that grows before packages fall off the held box.
/// </summary>
public class BalanceIndicator : MonoBehaviour
{
    [Header("UI Mapping")]
    [Tooltip("How quickly the displayed offset follows instability.")]
    [SerializeField] private float displaySmoothing = 8f;

    private Vector2 _offset;
    private Vector2 _displayOffset;
    private Vector2 _warningDirection = Vector2.up;
    private bool _isActive;
    private float _instability;
    private float _fallThreshold = 1f;

    public Vector2 Offset        => _displayOffset;
    public bool    IsActive      => _isActive;
    public float   Instability   => _instability;
    public float   FallThreshold => _fallThreshold;

    /// <summary>Fired every frame while stacked carrying. Arg is a clamped [-1,1] 2D offset.</summary>
    public event Action<Vector2> OnBalanceChanged;

    private void Update()
    {
        if (!_isActive)
        {
            _displayOffset = Vector2.Lerp(_displayOffset, Vector2.zero, displaySmoothing * Time.deltaTime);
            if (_displayOffset.sqrMagnitude > 0.0001f)
                OnBalanceChanged?.Invoke(_displayOffset);
            return;
        }

        float warningRatio = _fallThreshold > 0.001f
            ? Mathf.Clamp01(_instability / _fallThreshold)
            : 0f;

        _offset = _warningDirection * warningRatio;
        _displayOffset = Vector2.Lerp(_displayOffset, _offset, displaySmoothing * Time.deltaTime);
        OnBalanceChanged?.Invoke(_displayOffset);
    }

    /// <summary>Activate balance UI for stacked carrying.</summary>
    public void BeginStackBalance(float fallThreshold)
    {
        _isActive       = true;
        _instability    = 0f;
        _offset         = Vector2.zero;
        _displayOffset  = Vector2.zero;
        _fallThreshold  = Mathf.Max(0.01f, fallThreshold);
        _warningDirection = Vector2.up;
        OnBalanceChanged?.Invoke(Vector2.zero);
    }

    /// <summary>Update instability from CarrySystem each frame.</summary>
    public void SetInstability(float instability, Vector2 warningDirection)
    {
        if (!_isActive) return;

        _instability = Mathf.Max(0f, instability);

        if (warningDirection.sqrMagnitude > 0.0001f)
            _warningDirection = warningDirection.normalized;
    }

    public bool ShouldShowUi() => _isActive;

    /// <summary>Called when stacked carrying ends or only one box remains.</summary>
    public void EndStackBalance()
    {
        _isActive      = false;
        _instability   = 0f;
        _offset        = Vector2.zero;
        _displayOffset = Vector2.zero;
        OnBalanceChanged?.Invoke(Vector2.zero);
    }
}
