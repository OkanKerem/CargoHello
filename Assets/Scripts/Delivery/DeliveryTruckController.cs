using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Scene-placed truck driven by animation. Does not spawn a truck prefab.
/// Wire an Animator and optional animation events to OnArriveAnimationFinished / OnLeaveAnimationFinished.
/// </summary>
public class DeliveryTruckController : MonoBehaviour
{
    [Header("Animation")]
    public Animator truckAnimator;
    [SerializeField] private string arriveTrigger = "Arrive";
    [SerializeField] private string unloadTrigger = "Unload";
    [SerializeField] private string leaveTrigger = "Leave";

    [Header("Fallback Timing")]
    [Tooltip("Used when truckAnimator is missing or animation events are not wired.")]
    [SerializeField] private float arriveFallbackSeconds = 5f;
    [SerializeField] private float leaveFallbackSeconds = 5f;

    [Header("Events")]
    public UnityEvent onArriveStarted;
    public UnityEvent onUnloadStarted;
    public UnityEvent onLeaveStarted;

    private Action _arriveCallback;
    private Action _leaveCallback;
    private Coroutine _fallbackRoutine;

    public void TriggerArrive(Action onComplete)
    {
        _arriveCallback = onComplete;
        onArriveStarted?.Invoke();

        if (truckAnimator != null && !string.IsNullOrEmpty(arriveTrigger))
            truckAnimator.SetTrigger(arriveTrigger);

        RestartFallback(arriveFallbackSeconds, CompleteArrive);
    }

    public void TriggerUnload()
    {
        onUnloadStarted?.Invoke();

        if (truckAnimator != null && !string.IsNullOrEmpty(unloadTrigger))
            truckAnimator.SetTrigger(unloadTrigger);
    }

    public void TriggerLeave(Action onComplete)
    {
        _leaveCallback = onComplete;
        onLeaveStarted?.Invoke();

        if (truckAnimator != null && !string.IsNullOrEmpty(leaveTrigger))
            truckAnimator.SetTrigger(leaveTrigger);

        RestartFallback(leaveFallbackSeconds, CompleteLeave);
    }

    /// <summary>Wire this from the arrive animation's final frame.</summary>
    public void OnArriveAnimationFinished() => CompleteArrive();

    /// <summary>Wire this from the leave animation's final frame.</summary>
    public void OnLeaveAnimationFinished() => CompleteLeave();

    private void CompleteArrive()
    {
        if (_arriveCallback == null) return;

        StopFallback();
        Action callback = _arriveCallback;
        _arriveCallback = null;
        callback.Invoke();
    }

    private void CompleteLeave()
    {
        if (_leaveCallback == null) return;

        StopFallback();
        Action callback = _leaveCallback;
        _leaveCallback = null;
        callback.Invoke();
    }

    private void RestartFallback(float seconds, Action complete)
    {
        StopFallback();
        _fallbackRoutine = StartCoroutine(FallbackWait(seconds, complete));
    }

    private IEnumerator FallbackWait(float seconds, Action complete)
    {
        yield return new WaitForSeconds(seconds);
        complete?.Invoke();
    }

    private void StopFallback()
    {
        if (_fallbackRoutine == null) return;
        StopCoroutine(_fallbackRoutine);
        _fallbackRoutine = null;
    }
}
