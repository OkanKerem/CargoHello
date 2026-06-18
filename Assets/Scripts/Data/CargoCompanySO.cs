using UnityEngine;

[CreateAssetMenu(menuName = "CargoDepot/Cargo Company", fileName = "NewCargoCompany")]
public class CargoCompanySO : ScriptableObject
{
    [Header("Identity")]
    public string companyName = "Company";
    public Color brandColor = Color.white;
    [Tooltip("Company logo texture for package quads and UI.")]
    public Texture2D logo;

    [Header("Behaviour")]
    [Tooltip("Multiplier on customer patience timer. <1 = less patient (FastEx).")]
    [Range(0.3f, 2f)] public float patienceMultiplier = 1f;

    [Tooltip("Chance a package from this company arrives already slightly damaged.")]
    [Range(0f, 1f)] public float damagedChance = 0.1f;

    [Tooltip("Chance a package from this company is fragile.")]
    [Range(0f, 1f)] public float fragileChance = 0.2f;

    [Tooltip("Multiplier on notification-to-arrival delay. <1 = arrives faster.")]
    [Range(0.3f, 2f)] public float arrivalDelayMultiplier = 1f;

    public bool HasLogo => logo != null;

    [System.NonSerialized] private Sprite _uiSpriteCache;

    /// <summary>Cached sprite for UI Image rows. Quads should use logo directly.</summary>
    public Sprite GetUiSprite()
    {
        if (logo == null) return null;

        if (_uiSpriteCache == null)
        {
            _uiSpriteCache = Sprite.Create(
                logo,
                new Rect(0f, 0f, logo.width, logo.height),
                new Vector2(0.5f, 0.5f),
                100f);
        }

        return _uiSpriteCache;
    }

    private void OnValidate() => _uiSpriteCache = null;
}
