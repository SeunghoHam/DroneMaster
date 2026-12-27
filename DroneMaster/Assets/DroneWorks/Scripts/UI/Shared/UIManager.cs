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
    public bool IsCCTVActive => cctvMapCanvas && cctvMapCanvas.gameObject.activeInHierarchy;
    public bool IsDroneActive => droneCanvas && droneCanvas.gameObject.activeSelf;
    public RectTransform DroneContent => (RectTransform)droneCanvas.transform;
    public event Action<bool> DroneModeChanged;
    internal bool IsFieldTablet { get; private set; }
    internal bool TabletModalOpen { get; set; }

    internal void ConfigureTablet(Canvas content, Transform origin)
    {
        droneCanvas = content;
        radarOrigin = origin;
        IsFieldTablet = true;
    }

    internal void SetTabletOpen(bool open)
    {
        if (!IsFieldTablet || IsDroneActive == open) return;
        droneFeeds.Clear();
        droneCanvas.gameObject.SetActive(open);
        DroneModeChanged?.Invoke(open);
    }

    // A drone preview can reuse an existing CCTV render texture.
    private readonly HashSet<Texture> droneFeeds = new();
    public void BeginDroneFrame() => droneFeeds.Clear();
    public void UseDroneFeed(Texture texture) => droneFeeds.Add(texture);
    public bool UsesDroneFeed(Texture texture) => droneFeeds.Contains(texture);

    public void ToggleCanvas()
    {
        bool showDrone = !IsDroneActive;
        if (IsFieldTablet)
        {
            SetTabletOpen(showDrone);
            return;
        }
        Canvas current = showDrone ? cctvMapCanvas : droneCanvas;
        Canvas next = showDrone ? droneCanvas : cctvMapCanvas;
        current.gameObject.SetActive(false);
        droneFeeds.Clear();
        next.gameObject.SetActive(true);
        DroneModeChanged?.Invoke(showDrone);
    }
}
