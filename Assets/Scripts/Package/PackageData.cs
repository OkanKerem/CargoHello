using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
public class PackageData : MonoBehaviour
{
    [Header("Identity")]
    public string customerName;
    public string trackingNumber;
    public CargoCompanySO cargoCompany;

    [Header("Physical Properties")]
    [Tooltip("Logical weight; also sets Rigidbody.mass on Awake.")]
    public float weight = 1f;
    public bool isFragile;
    public bool requiresColdStorage;

    [Header("State")]
    public PackageCondition condition = PackageCondition.Good;
    public bool notificationSent;
    public bool delivered;
    public bool collectedFromDelivery;

    public event Action<PackageCondition> OnConditionChanged;

    private Renderer _renderer;
    private Collider _collider;
    private Color _originalColor;

    private void Awake()
    {
        ApplyPhysicalProperties();

        _collider = GetComponent<Collider>();
        _renderer = GetComponentInChildren<Renderer>();
        if (_renderer != null && _renderer.material != null)
        {
            if (_renderer.material.HasProperty("_BaseColor"))
                _originalColor = _renderer.material.GetColor("_BaseColor");
            else
                _originalColor = _renderer.material.color;
        }
    }

    /// <summary>Apply rigidbody mass/damping and package collider physics material from logical weight.</summary>
    public void ApplyPhysicalProperties()
    {
        Rigidbody rb = GetComponent<Rigidbody>();
        rb.mass = Mathf.Max(0.1f, weight);
        rb.linearDamping = 0.5f;
        rb.angularDamping = 0.05f;
        PackagePhysicsUtility.ApplyTo(gameObject);
    }

    /// <summary>Refresh wired PackageLabel children after identity or flags change.</summary>
    public void RefreshLabel()
    {
        PackageLabel[] labels = GetComponentsInChildren<PackageLabel>(true);
        foreach (PackageLabel label in labels)
            label.Refresh();
    }

    private Vector3 PhysicalSize
    {
        get
        {
            if (_collider == null)
                _collider = GetComponent<Collider>();
            if (_collider != null)
                return _collider.bounds.size;
            return transform.lossyScale;
        }
    }

    /// <summary>
    /// Upgrade condition (only worsens; never heals). Fires OnConditionChanged.
    /// </summary>
    public void SetCondition(PackageCondition newCondition)
    {
        if (newCondition <= condition) return;
        condition = newCondition;
        UpdateVisuals();
        OnConditionChanged?.Invoke(condition);
    }

    /// <summary>Footprint area used for stack stability (wider = easier).</summary>
    public float FootprintArea
    {
        get
        {
            Vector3 s = PhysicalSize;
            return Mathf.Max(0.01f, s.x * s.z);
        }
    }

    /// <summary>
    /// Higher values make a package harder to keep on a moving stack.
    /// Thin, tall, heavy, or fragile boxes score higher.
    /// </summary>
    public float StackAwkwardness
    {
        get
        {
            Vector3 s = PhysicalSize;
            float footprint = FootprintArea;
            float tallness = s.y / Mathf.Sqrt(footprint);
            float weightFactor = weight / 12f;
            float fragileFactor = isFragile ? 0.25f : 0f;
            return Mathf.Clamp(tallness * 0.55f + weightFactor * 0.45f + fragileFactor, 0.35f, 2.2f);
        }
    }

    /// <summary>
    /// Higher values make a package easier to stack (wide, light, low profile).
    /// </summary>
    public float StackStabilityBonus
    {
        get
        {
            Vector3 s = PhysicalSize;
            float footprint = FootprintArea;
            float lowProfile = 1f / Mathf.Max(0.35f, s.y);
            float lightFactor = 1f / Mathf.Max(0.5f, weight);
            return Mathf.Clamp(footprint * 1.35f * lowProfile * lightFactor, 0.45f, 2.5f);
        }
    }

    private void UpdateVisuals()
    {
        if (_renderer == null) return;

        Color tint = condition switch
        {
            PackageCondition.SlightlyDamaged => Color.Lerp(_originalColor, Color.yellow, 0.35f),
            PackageCondition.Damaged         => Color.Lerp(_originalColor, new Color(1f, 0.45f, 0f), 0.55f),
            PackageCondition.Broken          => Color.Lerp(_originalColor, Color.red, 0.65f),
            _                                => _originalColor
        };

        // Use MaterialPropertyBlock to avoid material instance proliferation
        var block = new MaterialPropertyBlock();
        _renderer.GetPropertyBlock(block);
        block.SetColor("_BaseColor", tint);
        _renderer.SetPropertyBlock(block);
    }
}
