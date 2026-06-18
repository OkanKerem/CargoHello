using UnityEngine;

/// <summary>
/// Minimal balance indicator.
/// Shows a small circle with a dot that drifts when carrying is unstable.
/// Hides when balance is not active.
/// </summary>
public class BalanceUI : MonoBehaviour
{
    [Header("Refs")]
    public BalanceIndicator balanceIndicator;
    public GameObject panelRoot;
    public RectTransform indicatorDot;

    [Header("Settings")]
    [SerializeField] private float maxDotOffset = 38f;

    private void Awake()
    {
        // This component lives on an always-active host GameObject (not on panelRoot).
        // The actual visual panel (panelRoot) starts disabled via the scene builder.
        if (panelRoot != null) panelRoot.SetActive(false);

        if (balanceIndicator != null)
            balanceIndicator.OnBalanceChanged += HandleBalanceChanged;
    }

    private void OnDestroy()
    {
        if (balanceIndicator != null)
            balanceIndicator.OnBalanceChanged -= HandleBalanceChanged;
    }

    private void HandleBalanceChanged(Vector2 offset)
    {
        bool active = balanceIndicator != null && balanceIndicator.ShouldShowUi();
        if (panelRoot != null) panelRoot.SetActive(active);

        if (active && indicatorDot != null)
            indicatorDot.anchoredPosition = offset * maxDotOffset;
    }
}
