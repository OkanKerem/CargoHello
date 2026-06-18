using UnityEngine;

/// <summary>
/// Logical shelf component. Can own multiple label signs (e.g. one per tier).
/// The maximum recommended weight is advisory only — no gameplay enforcement in MVP.
/// </summary>
public class Shelf : MonoBehaviour
{
    [SerializeField] private float maxRecommendedWeight = 25f;
    [SerializeField] private string defaultLabelText = "Shelf";
    [Tooltip("Optional per-sign defaults. Falls back to defaultLabelText when empty or missing.")]
    [SerializeField] private string[] defaultLabelTexts;
    public ShelfLabel[] shelfLabels;

    private void Awake()
    {
        EnsureLabelsCached();
    }

    private void Start()
    {
        ApplyDefaultLabels();
    }

    public float MaxRecommendedWeight => maxRecommendedWeight;

    public void EnsureLabelsCached()
    {
        if (shelfLabels != null && shelfLabels.Length > 0) return;
        shelfLabels = GetComponentsInChildren<ShelfLabel>(true);
    }

    public void ApplyDefaultLabels()
    {
        EnsureLabelsCached();
        if (shelfLabels == null) return;

        for (int i = 0; i < shelfLabels.Length; i++)
        {
            if (shelfLabels[i] == null) continue;
            shelfLabels[i].SetText(GetDefaultTextForIndex(i));
        }
    }

    private string GetDefaultTextForIndex(int index)
    {
        if (defaultLabelTexts != null
            && index < defaultLabelTexts.Length
            && !string.IsNullOrWhiteSpace(defaultLabelTexts[index]))
        {
            return defaultLabelTexts[index];
        }

        return defaultLabelText;
    }
}
