using TMPro;
using UnityEngine;

/// <summary>
/// World-space package label on box quads + TextMeshPro 3D text.
/// Wire quad MeshRenderers and symbol objects manually — no Canvas.
/// </summary>
public class PackageLabel : MonoBehaviour
{
    [Header("Source")]
    [Tooltip("Package root. Auto-fills from parent if left empty.")]
    public PackageData packageData;

    [Header("Text (TextMeshPro 3D — not UI Canvas)")]
    public TextMeshPro customerNameText;
    public TextMeshPro trackingNumberText;
    [Tooltip("Optional stamp line, e.g. company name.")]
    public TextMeshPro stampText;

    [Header("Company Stamp (Quad MeshRenderer)")]
    [Tooltip("Quad that displays the cargo company logo texture.")]
    public Renderer companyLogoQuad;
    [Tooltip("URP Lit uses _BaseMap. Built-in uses _MainTex.")]
    public string logoTextureProperty = "_BaseMap";
    [Tooltip("If the property above is missing, also try _MainTex.")]
    public bool tryMainTexFallback = true;

    [Header("Symbols (quad objects you enable/disable)")]
    public GameObject postOfficeStamp;
    public GameObject fragileSymbol;
    public GameObject coldStorageSymbol;

    [Header("Options")]
    public GameObject labelRoot;
    public bool alwaysShowStamp = true;
    public bool hideStampWithoutLogo;

    private MaterialPropertyBlock _logoBlock;

    private void Awake()
    {
        if (packageData == null)
            packageData = GetComponentInParent<PackageData>();
    }

    private void Start() => Refresh();

    public void Refresh()
    {
        if (packageData == null)
        {
            SetLabelRootActive(false);
            return;
        }

        SetLabelRootActive(true);
        SetText(customerNameText, packageData.customerName);
        SetText(trackingNumberText, packageData.trackingNumber);

        ApplyCompanyBranding(packageData.cargoCompany);

        if (fragileSymbol != null)
            fragileSymbol.SetActive(packageData.isFragile);

        if (coldStorageSymbol != null)
            coldStorageSymbol.SetActive(packageData.requiresColdStorage);
    }

    private void ApplyCompanyBranding(CargoCompanySO company)
    {
        bool hasCompany = company != null;
        bool hasLogo = hasCompany && company.HasLogo;

        if (stampText != null)
            stampText.text = hasCompany ? company.companyName : string.Empty;

        if (postOfficeStamp != null)
        {
            bool showStamp = alwaysShowStamp || hasCompany;
            if (hideStampWithoutLogo)
                showStamp = hasLogo;
            postOfficeStamp.SetActive(showStamp);
        }

        if (companyLogoQuad == null) return;

        if (!hasLogo)
        {
            companyLogoQuad.gameObject.SetActive(false);
            return;
        }

        ApplyLogoTexture(companyLogoQuad, company.logo);
        companyLogoQuad.gameObject.SetActive(true);
    }

    private void ApplyLogoTexture(Renderer quad, Texture2D texture)
    {
        if (quad == null || texture == null) return;

        _logoBlock ??= new MaterialPropertyBlock();
        quad.GetPropertyBlock(_logoBlock);

        if (!string.IsNullOrEmpty(logoTextureProperty))
            _logoBlock.SetTexture(logoTextureProperty, texture);

        if (tryMainTexFallback)
            _logoBlock.SetTexture("_MainTex", texture);

        quad.SetPropertyBlock(_logoBlock);
    }

    private void SetLabelRootActive(bool active)
    {
        if (labelRoot != null)
            labelRoot.SetActive(active);
    }

    private static void SetText(TextMeshPro label, string value)
    {
        if (label == null) return;
        label.text = string.IsNullOrWhiteSpace(value) ? "—" : value;
    }
}
