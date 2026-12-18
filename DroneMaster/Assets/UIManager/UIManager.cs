using UnityEngine;

public class UIManager : MonoBehaviour
{
    [SerializeField] private Canvas cctvMapCanvas;
    [SerializeField] private Canvas droneCanvas;

    [SerializeField, Tooltip("모든 레이더가 공유하는 월드 기준점")]
    private Transform radarOrigin;

    public Transform RadarOrigin => radarOrigin;
    public bool IsCCTVActive => cctvMapCanvas.gameObject.activeInHierarchy;

    public void ToggleCanvas()
    {
        bool showDrone = cctvMapCanvas.gameObject.activeSelf;
        Canvas current = showDrone ? cctvMapCanvas : droneCanvas;
        Canvas next = showDrone ? droneCanvas : cctvMapCanvas;
        current.gameObject.SetActive(false);
        next.gameObject.SetActive(true);
    }
}
