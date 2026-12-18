using UnityEngine;

/// <summary>Marks the temporary orthographic camera used by MapBaker's height capture.</summary>
[DisallowMultipleComponent]
public sealed class MapHeightCaptureCamera : MonoBehaviour
{
    [HideInInspector] public float noHitHeight;
    [HideInInspector] public bool didCapture;
}
