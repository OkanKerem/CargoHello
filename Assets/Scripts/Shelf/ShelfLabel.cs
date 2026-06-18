using TMPro;
using UnityEngine;

/// <summary>
/// A small label sign on a shelf.  
/// Press E to open a text-input UI and write a custom label (e.g. "Fragile", "Aras A-F").
/// </summary>
public class ShelfLabel : MonoBehaviour, IInteractable
{
    public TextMeshPro  labelText3D;
    public ShelfLabelUI shelfLabelUI;

    [Header("Debug")]
    [SerializeField] private bool verboseDebugLog = true;

    private string _currentText = "Shelf";

    public string InteractPrompt => "Edit Label";

    public void Interact(GameObject interactor)
    {
        ShelfLabelUI ui = ResolveUI();
        if (ui == null)
        {
            Debug.LogError(
                $"[ShelfLabel] Cannot open UI from '{name}' — shelfLabelUI is not assigned and none was found in the scene. " +
                "Assign ShelfLabelUI on the ShelfLabel component, or add one ShelfLabelUI under your Canvas/UIManager.",
                this);
            return;
        }

        if (verboseDebugLog)
            Debug.Log($"[ShelfLabel] E pressed on '{name}' -> opening ShelfLabelUI on '{ui.name}'.", this);

        ui.Open(this);
    }

    private ShelfLabelUI ResolveUI()
    {
        if (shelfLabelUI != null)
            return shelfLabelUI;

        shelfLabelUI = FindFirstObjectByType<ShelfLabelUI>();
        if (shelfLabelUI != null && verboseDebugLog)
            Debug.LogWarning($"[ShelfLabel] '{name}' had no shelfLabelUI assigned — auto-found '{shelfLabelUI.name}'.", this);

        return shelfLabelUI;
    }

    public void SetText(string text)
    {
        _currentText = text;
        if (labelText3D != null) labelText3D.text = text;
    }

    public string GetText() => _currentText;
}
