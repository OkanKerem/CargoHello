using System.Collections;
using UnityEngine;

/// <summary>
/// Small break area (chair, table). Press E to take a short break and reduce stress.
/// </summary>
[RequireComponent(typeof(Collider))]
public class BreakArea : MonoBehaviour, IInteractable
{
    [SerializeField] private float breakDuration   = 8f;
    [SerializeField] private float breakCooldown   = 30f;

    public StressSystem stressSystem;

    private bool _onBreak;
    private bool _onCooldown;

    public string InteractPrompt => _onBreak    ? "On break…"
                                  : _onCooldown ? "Break on cooldown"
                                  :               "Take a break";

    public void Interact(GameObject interactor)
    {
        if (_onBreak || _onCooldown) return;
        StartCoroutine(DoBreak());
    }

    private IEnumerator DoBreak()
    {
        _onBreak = true;
        stressSystem?.SetBreakArea(true);
        Debug.Log("[BreakArea] Break started.");

        yield return new WaitForSeconds(breakDuration);

        stressSystem?.SetBreakArea(false);
        _onBreak    = false;
        _onCooldown = true;
        Debug.Log("[BreakArea] Break ended.");

        yield return new WaitForSeconds(breakCooldown);
        _onCooldown = false;
    }
}
