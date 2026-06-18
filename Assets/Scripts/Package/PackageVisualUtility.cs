using UnityEngine;

/// <summary>
/// Creates URP-compatible materials for runtime-spawned package primitives.
/// </summary>
public static class PackageVisualUtility
{
    private static Material _baseMaterial;

    public static Material CreatePackageMaterial(Color color)
    {
        if (_baseMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            _baseMaterial = new Material(shader);
        }

        var mat = new Material(_baseMaterial);
        mat.SetColor("_BaseColor", color);
        mat.color = color;
        return mat;
    }

    public static void ApplyColor(Renderer renderer, Color color)
    {
        if (renderer == null) return;
        renderer.material = CreatePackageMaterial(color);
    }
}
