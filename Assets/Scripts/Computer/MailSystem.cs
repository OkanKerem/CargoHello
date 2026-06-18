using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Central registry for all packages that have arrived today.
/// Tracks which ones have had notifications sent to customers.
/// </summary>
public class MailSystem : MonoBehaviour
{
    private readonly List<PackageData> _arrivedPackages = new();

    public IReadOnlyList<PackageData> ArrivedPackages => _arrivedPackages;

    /// <summary>Fired when the player sends a notification for a package.</summary>
    public event Action<PackageData> OnNotificationSent;

    /// <summary>Fired when new packages arrive from a delivery wave.</summary>
    public event Action<IReadOnlyList<PackageData>> OnPackagesArrived;

    public void ClearDay()
    {
        _arrivedPackages.Clear();
    }

    public void RegisterPackage(PackageData package)
    {
        if (package == null || _arrivedPackages.Contains(package)) return;

        _arrivedPackages.Add(package);
        OnPackagesArrived?.Invoke(_arrivedPackages);
    }

    public void RegisterPackages(List<PackageData> packages)
    {
        ClearDay();
        if (packages == null) return;

        foreach (PackageData package in packages)
            RegisterPackage(package);
    }

    /// <summary>
    /// Mark a package as notified and fire the event so CustomerManager 
    /// schedules an arrival. Does nothing if already sent.
    /// </summary>
    public void SendNotification(PackageData package)
    {
        if (package == null || package.notificationSent) return;
        package.notificationSent = true;
        OnNotificationSent?.Invoke(package);
        Debug.Log($"[MailSystem] Notification sent for {package.customerName} ({package.trackingNumber})");
    }
}
