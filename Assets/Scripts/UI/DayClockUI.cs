using TMPro;
using UnityEngine;

/// <summary>
/// Displays the in-game work day clock (9:00 AM – 5:00 PM).
/// </summary>
public class DayClockUI : MonoBehaviour
{
    public DayManager dayManager;
    public TextMeshProUGUI clockText;

    private void Update()
    {
        if (dayManager == null || clockText == null) return;
        clockText.text = dayManager.FormattedWorkTime;
    }
}
