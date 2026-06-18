using UnityEngine;

/// <summary>
/// Interactable computer desk. Press E to open the mail/notification UI.
/// </summary>
[RequireComponent(typeof(Collider))]
public class ComputerTerminal : MonoBehaviour, IInteractable
{
    public MailSystem mailSystem;
    public ComputerUI computerUI;
    public FirstPersonController playerController;

    [Header("Debug")]
    [SerializeField] private bool verboseDebugLog = true;

    public string InteractPrompt => "Use Computer";

    public void Interact(GameObject interactor)
    {
        ComputerUI ui = ResolveUI();
        MailSystem mail = ResolveMailSystem();
        FirstPersonController player = ResolvePlayerController(interactor);

        if (ui == null)
        {
            Debug.LogError(
                $"[ComputerTerminal] Cannot open UI from '{name}' — computerUI is not assigned and none was found in the scene. " +
                "Assign ComputerUI on this terminal, or add one ComputerUI under your Canvas/UIManager.",
                this);
            return;
        }

        if (mail == null)
        {
            Debug.LogError(
                $"[ComputerTerminal] Cannot open UI from '{name}' — mailSystem is not assigned and none was found in the scene.",
                this);
            return;
        }

        if (verboseDebugLog)
        {
            Debug.Log(
                $"[ComputerTerminal] E pressed on '{name}' -> opening ComputerUI on '{ui.name}', " +
                $"mailSystem='{mail.name}', player='{(player != null ? player.name : "MISSING")}'.",
                this);
        }

        ui.Open(mail, player);
    }

    private ComputerUI ResolveUI()
    {
        if (computerUI != null)
            return computerUI;

        computerUI = FindFirstObjectByType<ComputerUI>();
        if (computerUI != null && verboseDebugLog)
            Debug.LogWarning($"[ComputerTerminal] '{name}' had no computerUI assigned — auto-found '{computerUI.name}'.", this);

        return computerUI;
    }

    private MailSystem ResolveMailSystem()
    {
        if (mailSystem != null)
            return mailSystem;

        mailSystem = FindFirstObjectByType<MailSystem>();
        if (mailSystem != null && verboseDebugLog)
            Debug.LogWarning($"[ComputerTerminal] '{name}' had no mailSystem assigned — auto-found '{mailSystem.name}'.", this);

        return mailSystem;
    }

    private FirstPersonController ResolvePlayerController(GameObject interactor)
    {
        if (playerController != null)
            return playerController;

        if (interactor != null)
        {
            playerController = interactor.GetComponent<FirstPersonController>();
            if (playerController == null)
                playerController = interactor.GetComponentInParent<FirstPersonController>();
        }

        if (playerController == null)
            playerController = FindFirstObjectByType<FirstPersonController>();

        if (playerController != null && verboseDebugLog)
            Debug.LogWarning($"[ComputerTerminal] '{name}' had no playerController assigned — auto-found '{playerController.name}'.", this);

        return playerController;
    }
}
