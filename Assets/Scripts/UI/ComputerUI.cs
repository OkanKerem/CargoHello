using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Full-screen computer panel showing the package list.
/// Player can send email notifications from here.
/// Close with E or Escape.
/// </summary>
public class ComputerUI : MonoBehaviour
{
    public GameObject panelRoot;
    public Transform packageListContainer;
    public GameObject packageRowPrefab;
    public FirstPersonController playerController;

    [Header("Debug")]
    [SerializeField] private bool verboseDebugLog = true;
    [SerializeField] private bool autoWireTerminalsOnStart = true;
    [SerializeField] private bool tryAutoFindPanelOnStart = true;

    private MailSystem _mailSystem;
    private FirstPersonController _player;
    private bool _isOpen;

    private void Start()
    {
        if (tryAutoFindPanelOnStart)
            TryAutoFindReferences();

        if (autoWireTerminalsOnStart)
            WireAllComputerTerminals();

        LogSetupState("Start");
    }

    private void Update()
    {
        if (!_isOpen) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.escapeKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)
            Close();
    }

    public void Open(MailSystem mailSystem, FirstPersonController player)
    {
        if (tryAutoFindPanelOnStart)
            TryAutoFindReferences();

        if (panelRoot == null)
        {
            Debug.LogError("[ComputerUI] panelRoot is not assigned. Drag ComputerPanel into panelRoot on this component.", this);
            return;
        }

        if (mailSystem == null)
        {
            Debug.LogError("[ComputerUI] mailSystem is null. Assign MailSystem on ComputerTerminal.", this);
            return;
        }

        if (_mailSystem != null)
            _mailSystem.OnPackagesArrived -= HandlePackagesArrived;

        _mailSystem = mailSystem;
        _mailSystem.OnPackagesArrived += HandlePackagesArrived;

        _player = player != null ? player : playerController;
        _isOpen = true;
        GameInput.Blocked = true;

        if (verboseDebugLog)
        {
            Debug.Log(
                $"[ComputerUI] Opening — before SetActive panelRoot='{panelRoot.name}', " +
                $"activeSelf={panelRoot.activeSelf}, activeInHierarchy={panelRoot.activeInHierarchy}\n" +
                $"Hierarchy: {DescribeHierarchy(panelRoot)}",
                this);
        }

        panelRoot.SetActive(true);
        _player?.SetCursorLocked(false);

        if (verboseDebugLog)
        {
            Debug.Log(
                $"[ComputerUI] After SetActive(true) — activeInHierarchy={panelRoot.activeInHierarchy}, " +
                $"packageListContainer={(packageListContainer != null ? packageListContainer.name : "MISSING")}, " +
                $"packageRowPrefab={(packageRowPrefab != null ? packageRowPrefab.name : "MISSING")}, " +
                $"player={( _player != null ? _player.name : "MISSING")}, " +
                $"packages={mailSystem.ArrivedPackages.Count}",
                this);
        }

        if (!panelRoot.activeInHierarchy)
        {
            Debug.LogWarning(
                "[ComputerUI] Panel is still not visible. A parent Canvas/UIManager is probably disabled. " +
                $"Check: {DescribeHierarchy(panelRoot)}",
                this);
        }

        if (packageListContainer == null)
            Debug.LogWarning("[ComputerUI] packageListContainer is not assigned.", this);

        if (packageRowPrefab == null)
            Debug.LogWarning("[ComputerUI] packageRowPrefab is not assigned.", this);

        if (_player == null)
            Debug.LogWarning("[ComputerUI] playerController is not assigned — cursor may stay locked.", this);

        RebuildList();
    }

    public void Close()
    {
        if (_mailSystem != null)
            _mailSystem.OnPackagesArrived -= HandlePackagesArrived;

        _isOpen = false;
        GameInput.Blocked = false;
        panelRoot?.SetActive(false);
        _player?.SetCursorLocked(true);

        if (verboseDebugLog)
            Debug.Log("[ComputerUI] Closed.", this);
    }

    public void WireAllComputerTerminals()
    {
        ComputerTerminal[] terminals = FindObjectsByType<ComputerTerminal>(FindObjectsSortMode.None);
        MailSystem mail = FindFirstObjectByType<MailSystem>();
        FirstPersonController player = playerController != null
            ? playerController
            : FindFirstObjectByType<FirstPersonController>();

        int wired = 0;
        foreach (ComputerTerminal terminal in terminals)
        {
            if (terminal == null) continue;

            bool changed = false;
            if (terminal.computerUI == null)
            {
                terminal.computerUI = this;
                changed = true;
            }

            if (terminal.mailSystem == null && mail != null)
            {
                terminal.mailSystem = mail;
                changed = true;
            }

            if (terminal.playerController == null && player != null)
            {
                terminal.playerController = player;
                changed = true;
            }

            if (changed) wired++;
        }

        if (verboseDebugLog)
            Debug.Log($"[ComputerUI] Wired {wired} ComputerTerminal(s) (total terminals in scene: {terminals.Length}).", this);
    }

    private void HandlePackagesArrived(IReadOnlyList<PackageData> _)
    {
        if (_isOpen)
            RebuildList();
    }

    private void RebuildList()
    {
        if (packageListContainer == null)
        {
            if (verboseDebugLog)
                Debug.LogWarning("[ComputerUI] RebuildList skipped — packageListContainer is null.", this);
            return;
        }

        foreach (Transform child in packageListContainer)
            Destroy(child.gameObject);

        if (_mailSystem == null || packageRowPrefab == null)
        {
            if (verboseDebugLog)
                Debug.LogWarning("[ComputerUI] RebuildList skipped — mailSystem or packageRowPrefab is null.", this);
            return;
        }

        int rowCount = 0;
        foreach (PackageData pkg in _mailSystem.ArrivedPackages)
        {
            if (pkg == null || pkg.delivered) continue;

            GameObject rowObj = Instantiate(packageRowPrefab, packageListContainer);
            PackageRowUI row = rowObj.GetComponent<PackageRowUI>();
            row?.Setup(pkg, _mailSystem, RebuildList);
            rowCount++;
        }

        if (verboseDebugLog)
            Debug.Log($"[ComputerUI] Rebuilt list with {rowCount} row(s).", this);
    }

    private void TryAutoFindReferences()
    {
        if (panelRoot == null)
        {
            Transform direct = transform.Find("ComputerPanel");
            if (direct != null)
                panelRoot = direct.gameObject;

            if (panelRoot == null)
            {
                foreach (Transform child in GetComponentsInChildren<Transform>(true))
                {
                    if (child.name != "ComputerPanel") continue;
                    panelRoot = child.gameObject;
                    break;
                }
            }

            if (panelRoot != null && verboseDebugLog)
                Debug.Log($"[ComputerUI] Auto-found panelRoot: {panelRoot.name}", this);
        }

        if (panelRoot != null && packageListContainer == null)
        {
            Transform content = panelRoot.transform.Find("Scroll/Viewport/Content");
            if (content != null)
            {
                packageListContainer = content;
                if (verboseDebugLog)
                    Debug.Log($"[ComputerUI] Auto-found packageListContainer: {content.name}", this);
            }
        }

        if (playerController == null)
            playerController = FindFirstObjectByType<FirstPersonController>();
    }

    private void LogSetupState(string context)
    {
        if (!verboseDebugLog) return;

        Debug.Log(
            $"[ComputerUI] {context} on '{name}' — " +
            $"panelRoot={(panelRoot != null ? panelRoot.name : "MISSING")}, " +
            $"packageListContainer={(packageListContainer != null ? packageListContainer.name : "MISSING")}, " +
            $"packageRowPrefab={(packageRowPrefab != null ? packageRowPrefab.name : "MISSING")}, " +
            $"playerController={(playerController != null ? playerController.name : "MISSING")}, " +
            $"canvas={(FindParentCanvas() != null ? FindParentCanvas().name : "MISSING")}",
            this);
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
