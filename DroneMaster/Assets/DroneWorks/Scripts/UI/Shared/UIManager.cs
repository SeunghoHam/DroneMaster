using System;
using System.Collections.Generic;
using UnityEngine;

public class UIManager : MonoBehaviour
{
    [SerializeField] private Canvas cctvMapCanvas;
    [SerializeField] private Canvas droneCanvas;

    [SerializeField, Tooltip("모든 레이더가 공유하는 월드 기준점")]
    private Transform radarOrigin;

    public Transform RadarOrigin => radarOrigin;
    public bool IsCCTVActive => cctvMapCanvas.gameObject.activeInHierarchy;
    public bool IsDroneActive => droneCanvas && droneCanvas.gameObject.activeSelf;
    public RectTransform DroneContent => (RectTransform)droneCanvas.transform;
    public event Action<bool> DroneModeChanged;

    // A drone preview can reuse an existing CCTV render texture.
    private readonly HashSet<Texture> droneFeeds = new();
    public void BeginDroneFrame() => droneFeeds.Clear();
    public void UseDroneFeed(Texture texture) => droneFeeds.Add(texture);
    public bool UsesDroneFeed(Texture texture) => droneFeeds.Contains(texture);

    public void ToggleCanvas()
    {
        bool showDrone = !IsDroneActive;
        Canvas current = showDrone ? cctvMapCanvas : droneCanvas;
        Canvas next = showDrone ? droneCanvas : cctvMapCanvas;
        current.gameObject.SetActive(false);
        droneFeeds.Clear();
        next.gameObject.SetActive(true);
        DroneModeChanged?.Invoke(showDrone);
    }
}
