using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// End-of-day summary panel.
/// Shown automatically by DayManager when the day ends.
/// </summary>
public class DayReportUI : MonoBehaviour
{
    [Header("Panel")]
    public GameObject panelRoot;

    [Header("Text Fields")]
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI correctText;
    public TextMeshProUGUI wrongText;
    public TextMeshProUGUI damagedText;
    public TextMeshProUGUI brokenText;
    public TextMeshProUGUI avgWaitText;
    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI stressText;

    [Header("Close Button")]
    public Button closeButton;
    public FirstPersonController playerController;

    private void Awake()
    {
        // Panel starts disabled via scene builder — do NOT call SetActive(false) here.
        closeButton?.onClick.AddListener(Close);
    }

    public void Show(DayReport report)
    {
        if (panelRoot != null) panelRoot.SetActive(true);
        GameInput.Blocked = true;
        playerController?.SetCursorLocked(false);

        SetText(titleText,   "=== END OF DAY ===");
        SetText(correctText, $"Correct Deliveries:   {report.correctDeliveries}");
        SetText(wrongText,   $"Wrong Attempts:        {report.wrongAttempts}");
        SetText(damagedText, $"Damaged Deliveries:   {report.damagedDeliveries}");
        SetText(brokenText,  $"Broken Packages Left: {report.brokenPackages}");
        SetText(avgWaitText, $"Avg. Wait Time:        {report.averageWaitTime:F0}s");
        SetText(scoreText,   $"SCORE:  {report.finalScore:F0}");
        SetText(stressText,  $"Final Stress:  {report.stressLevel:F0} / 100");
    }

    private void Close()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
        GameInput.Blocked = false;
        playerController?.SetCursorLocked(true);
    }

    private static void SetText(TextMeshProUGUI label, string value)
    {
        if (label != null) label.text = value;
    }
}
