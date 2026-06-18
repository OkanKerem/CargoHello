using TMPro;
using UnityEngine;

/// <summary>
/// Minimal HUD crosshair that also shows context-sensitive interaction prompts.
/// </summary>
public class CrosshairUI : MonoBehaviour
{
    public TextMeshProUGUI interactHintText;
    public TextMeshProUGUI carryHintText;

    private void Awake()
    {
        if (interactHintText != null) interactHintText.text = string.Empty;
        if (carryHintText    != null) carryHintText.text    = string.Empty;
    }

    /// <summary>Context hint without an [E] prefix (pickup, delivery tray, etc.).</summary>
    public void SetContextPrompt(string prompt)
    {
        if (interactHintText == null) return;
        interactHintText.text = prompt ?? string.Empty;
    }

    /// <summary>E-key interactables only.</summary>
    public void SetInteractPrompt(string prompt)
    {
        if (interactHintText == null) return;
        interactHintText.text = !string.IsNullOrEmpty(prompt)
            ? $"[E]  {prompt}"
            : string.Empty;
    }

    /// <summary>Called by CarrySystem to show carry/drop hints.</summary>
    public void SetCarryHint(bool isCarrying)
    {
        if (carryHintText == null) return;
        carryHintText.text = isCarrying
            ? "[LMB] Drop    [RMB] Careful    [Scroll] Rotate"
            : "[LMB] Pick Up";
    }
}
