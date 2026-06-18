using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Small input panel for renaming shelf labels.
/// Opens when player presses E on a ShelfLabel.
/// </summary>
public class ShelfLabelUI : MonoBehaviour
{
    public GameObject panelRoot;
    public InputField inputField;
    public Button confirmButton;
    public FirstPersonController playerController;

    [Header("Debug")]
    [SerializeField] private bool verboseDebugLog = true;
    [SerializeField] private bool autoWireShelfLabelsOnStart = true;
    [SerializeField] private bool tryAutoFindPanelOnStart = true;

    private ShelfLabel _target;
    private bool _isOpen;

    private void Awake()
    {
        confirmButton?.onClick.AddListener(Confirm);
    }

    private void Start()
    {
        if (tryAutoFindPanelOnStart)
            TryAutoFindPanel();

        if (autoWireShelfLabelsOnStart)
            WireAllShelfLabels();

        LogSetupState("Start");
    }

    private void Update()
    {
        if (!_isOpen) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.escapeKey.wasPressedThisFrame) Close();
        if (kb.enterKey.wasPressedThisFrame) Confirm();
    }

    public void Open(ShelfLabel label)
    {
        if (label == null)
        {
            Debug.LogError("[ShelfLabelUI] Open called with null ShelfLabel.", this);
            return;
        }

        if (panelRoot == null && tryAutoFindPanelOnStart)
            TryAutoFindPanel();

        if (panelRoot == null)
        {
            Debug.LogError("[ShelfLabelUI] panelRoot is not assigned. Drag ShelfLabelPanel into panelRoot on this component.", this);
            return;
        }

        _target = label;
        _isOpen = true;
        GameInput.Blocked = true;

        if (verboseDebugLog)
        {
            Debug.Log(
                $"[ShelfLabelUI] Opening for label '{label.name}'. " +
                $"Before SetActive — panelRoot='{panelRoot.name}', " +
                $"activeSelf={panelRoot.activeSelf}, activeInHierarchy={panelRoot.activeInHierarchy}\n" +
                $"Hierarchy: {DescribeHierarchy(panelRoot)}",
                this);
        }

        panelRoot.SetActive(true);

        if (verboseDebugLog)
        {
            Debug.Log(
                $"[ShelfLabelUI] After SetActive(true) — activeSelf={panelRoot.activeSelf}, " +
                $"activeInHierarchy={panelRoot.activeInHierarchy}, " +
                $"inputField={(inputField != null ? inputField.name : "MISSING")}, " +
                $"playerController={(playerController != null ? playerController.name : "MISSING")}",
                this);
        }

        if (!panelRoot.activeInHierarchy)
        {
            Debug.LogWarning(
                "[ShelfLabelUI] Panel is still not visible. A parent Canvas/UIManager is probably disabled. " +
                $"Check: {DescribeHierarchy(panelRoot)}",
                this);
        }

        if (inputField != null)
        {
            inputField.text = label.GetText();
            inputField.ActivateInputField();
        }
        else
        {
            Debug.LogWarning("[ShelfLabelUI] inputField is not assigned.", this);
        }

        if (playerController != null)
            playerController.SetCursorLocked(false);
        else
            Debug.LogWarning("[ShelfLabelUI] playerController is not assigned — cursor may stay locked.", this);
    }

    private void Confirm()
    {
        if (_target != null && inputField != null)
            _target.SetText(inputField.text);
        Close();
    }

    private void Close()
    {
        _isOpen = false;
        GameInput.Blocked = false;
        panelRoot?.SetActive(false);
        playerController?.SetCursorLocked(true);

        if (verboseDebugLog)
            Debug.Log("[ShelfLabelUI] Closed.", this);
    }

    public void WireAllShelfLabels()
    {
        ShelfLabel[] labels = FindObjectsByType<ShelfLabel>(FindObjectsSortMode.None);
        int wired = 0;

        foreach (ShelfLabel label in labels)
        {
            if (label == null || label.shelfLabelUI == this) continue;

            if (label.shelfLabelUI == null)
            {
                label.shelfLabelUI = this;
                wired++;
            }
        }

        if (verboseDebugLog)
            Debug.Log($"[ShelfLabelUI] Wired {wired} ShelfLabel(s) to this UI (total labels in scene: {labels.Length}).", this);
    }

    private void TryAutoFindPanel()
    {
        if (panelRoot != null) return;

        Transform direct = transform.Find("ShelfLabelPanel");
        if (direct != null)
        {
            panelRoot = direct.gameObject;
            if (verboseDebugLog)
                Debug.Log($"[ShelfLabelUI] Auto-found panelRoot: {panelRoot.name}", this);
        }

        if (panelRoot == null)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name != "ShelfLabelPanel") continue;
                panelRoot = child.gameObject;
                if (verboseDebugLog)
                    Debug.Log($"[ShelfLabelUI] Auto-found panelRoot in children: {panelRoot.name}", this);
                break;
            }
        }

        if (panelRoot != null && inputField == null)
            inputField = panelRoot.GetComponentInChildren<InputField>(true);

        if (panelRoot != null && confirmButton == null)
            confirmButton = panelRoot.GetComponentInChildren<Button>(true);
    }

    private void LogSetupState(string context)
    {
        if (!verboseDebugLog) return;

        Debug.Log(
            $"[ShelfLabelUI] {context} on '{name}' — " +
            $"panelRoot={(panelRoot != null ? panelRoot.name : "MISSING")}, " +
            $"inputField={(inputField != null ? "OK" : "MISSING")}, " +
            $"confirmButton={(confirmButton != null ? "OK" : "MISSING")}, " +
            $"playerController={(playerController != null ? playerController.name : "MISSING")}, " +
            $"canvas={(FindParentCanvas() != null ? FindParentCanvas().name : "MISSING")}",
            this);

        if (panelRoot != null && !panelRoot.activeInHierarchy && panelRoot.activeSelf)
            Debug.LogWarning($"[ShelfLabelUI] panelRoot exists but parent chain is inactive: {DescribeHierarchy(panelRoot)}", this);
    }

    private Canvas FindParentCanvas()
    {
        if (panelRoot != null)
            return panelRoot.GetComponentInParent<Canvas>();

        return GetComponentInParent<Canvas>();
    }

    private static string DescribeHierarchy(GameObject go)
    {
        if (go == null) return "null";

        var chain = go.name;
        Transform parent = go.transform.parent;
        while (parent != null)
        {
            chain += $" <- {parent.name} (self={parent.gameObject.activeSelf}, inHierarchy={parent.gameObject.activeInHierarchy})";
            parent = parent.parent;
        }

        return chain;
    }
}
