using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Single row in the ComputerUI package list.
/// Shows package info and a "Send Notification" button.
/// </summary>
public class PackageRowUI : MonoBehaviour
{
    public TextMeshProUGUI packageInfoText;
    public TextMeshProUGUI statusText;
    public Image companyLogoImage;
    public Button sendButton;

    private PackageData _package;
    private MailSystem _mailSystem;
    private System.Action _onSent;

    public void Setup(PackageData package, MailSystem mailSystem, System.Action onListRefresh)
    {
        _package   = package;
        _mailSystem = mailSystem;
        _onSent     = onListRefresh;

        sendButton?.onClick.AddListener(OnSendClicked);
        Refresh();
    }

    private void Refresh()
    {
        if (packageInfoText != null)
        {
            string fragile = _package.isFragile ? "  [FRAGILE]" : "";
            string company = _package.cargoCompany != null ? _package.cargoCompany.companyName : "Unknown";
            packageInfoText.text =
                $"<b>{_package.trackingNumber}</b>  —  {_package.customerName}{fragile}\n" +
                $"{company}  |  {_package.weight:F1} kg  |  {_package.condition}";
        }

        if (statusText != null)
            statusText.text = _package.notificationSent ? "<color=green>Notified</color>" : "<color=grey>Pending</color>";

        if (companyLogoImage != null)
        {
            Sprite logo = _package.cargoCompany != null ? _package.cargoCompany.GetUiSprite() : null;
            companyLogoImage.sprite = logo;
            companyLogoImage.gameObject.SetActive(logo != null);
        }

        if (sendButton != null)
            sendButton.interactable = !_package.notificationSent && !_package.delivered;
    }

    private void OnSendClicked()
    {
        _mailSystem.SendNotification(_package);
        Refresh();
        _onSent?.Invoke();
    }
}
