using System;
using UnityEngine;

[Serializable]
public class PackagePrefabEntry
{
    [Tooltip("Box prefab to spawn (mesh + collider + rigidbody).")]
    public GameObject prefab;

    [Tooltip("Random logical weight range (kg) for this box type.")]
    public Vector2 weightRange = new(1f, 8f);

    [Tooltip("Uniform random scale applied on spawn (1 = prefab size).")]
    public Vector2 scaleRange = new(0.9f, 1.1f);

    [Tooltip("Optional extra scale multiplier for this box type.")]
    public float scaleMultiplier = 1f;
}
