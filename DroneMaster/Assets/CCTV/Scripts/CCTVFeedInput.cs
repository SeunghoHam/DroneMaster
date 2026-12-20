using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using WarSim.Radar;

/// <summary>Handles input and updates the telemetry overlay for one CCTV feed.</summary>
public class CCTVFeedInput : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IPointerClickHandler, IScrollHandler
{
    [SerializeField] private CCTVMonitor monitor;
    [SerializeField] private Camera targetCamera;
    [SerializeField, Min(0f)] private float dragThreshold = 5f;

    private Vector2 pointerDownPosition;
    private bool dragging;
    [SerializeField] private TextMeshProUGUI link, clock, angles, zoom, warning;
    [SerializeField] private RectTransform marker;
    [SerializeField] private Image[] corners = new Image[8];
    [SerializeField] private Image[] frameEdges;
    private CCTVRangeInMap coverage;
    private int cameraIndex = -1;
    private float nextRefresh;
    private long displayedSecond = -1;
    private string displayedStatus;
    private Vector3 lastForward;
    private int displayedAzimuth = -1, displayedElevation;
    private float displayedZoom = -1f;
    private bool? showingThreat;
    private Vector2 lastThreatPoint;
    private static readonly Color Normal = new Color32(213, 251, 255, 220);
    private static readonly Color Alert = new Color32(255, 90, 73, 255);

    public void Initialize(CCTVMonitor owner, Camera camera)
    {
        if (monitor != owner || targetCamera != camera) nextRefresh = 0;
        monitor = owner;
        targetCamera = camera;
        coverage = GetComponentInParent<CCTVRangeInMap>(true);
        cameraIndex = owner && camera ? System.Array.IndexOf(owner.Cameras, camera) : -1;
        RefreshFrame();
    }

    private void RefreshFrame()
    {
        if (!coverage || cameraIndex < 0 || frameEdges == null) return;
        Color tint = coverage.GetCameraColor(cameraIndex);
        foreach (var edge in frameEdges)
            if (edge && edge.color != tint) edge.color = tint;
    }

    public void OnScroll(PointerEventData eventData)
    {
        if (monitor) monitor.ZoomCamera(targetCamera, eventData.scrollDelta.y);
        nextRefresh = 0;
    }

    private void OnEnable() => nextRefresh = 0;

    private void LateUpdate()
    {
        RefreshFrame();
        if (!link || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + .1f;

        var now = System.DateTime.Now;
        long second = now.Ticks / System.TimeSpan.TicksPerSecond;
        if (displayedSecond != second)
        {
            displayedSecond = second;
            clock.text = now.ToString("HH:mm:ss");
        }

        bool live = monitor && monitor.IsFeedOnline(targetCamera);
        RefreshReadouts(live);
        RefreshThreat(live);
    }

    private void RefreshReadouts(bool live)
    {
        bool recording = live && monitor && monitor.IsRecording(targetCamera);
        string status = !live ? "OFFLINE" : recording ? "REC" : "LIVE";
        if (displayedStatus != status)
        {
            displayedStatus = status;
            link.text = status;
            link.color = live && !recording ? new Color32(102, 245, 203, 255) : Alert;
            if (!live)
            {
                displayedAzimuth = -1;
                angles.text = "AZ ---   EL ---";
            }
        }

        float level = live && monitor ? monitor.GetZoom(targetCamera) : 0f;
        if (level != displayedZoom)
        {
            displayedZoom = level;
            zoom.text = level > 0f ? $"{level:0.00}x" : "--";
        }

        if (!live) return;
        Vector3 forward = targetCamera.transform.forward;
        if (displayedAzimuth >= 0 && lastForward.Equals(forward)) return;
        lastForward = forward;
        int azimuth = Mathf.RoundToInt(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg + 360) % 360;
        int elevation = Mathf.RoundToInt(Mathf.Asin(Mathf.Clamp(forward.y, -1, 1)) * Mathf.Rad2Deg);
        if (azimuth == displayedAzimuth && elevation == displayedElevation) return;
        displayedAzimuth = azimuth;
        displayedElevation = elevation;
        angles.text = $"AZ {azimuth:000}°   EL {elevation:+0;-0;0}°";
    }

    private void RefreshThreat(bool live)
    {
        Vector2 point = default;
        bool danger = live && FindThreat(out point);
        if (showingThreat == danger && (!danger || lastThreatPoint.Equals(point))) return;
        if (showingThreat != danger)
        {
            showingThreat = danger;
            warning.transform.parent.gameObject.SetActive(danger);
            marker.gameObject.SetActive(danger);
            foreach (var corner in corners) corner.color = danger ? Alert : Normal;
        }
        if (!danger) return;
        lastThreatPoint = point;
        marker.anchorMin = marker.anchorMax = point;
        marker.anchoredPosition = Vector2.zero;
    }

    private bool FindThreat(out Vector2 point)
    {
        point = default;
        float nearest = float.PositiveInfinity;
        foreach (var target in RadarTrackable.All)
        {
            if (!target || !target.cctvThreat ||
                (targetCamera.cullingMask & (1 << target.gameObject.layer)) == 0) continue;
            Vector3 position = target.transform.position;
            Vector3 view = targetCamera.WorldToViewportPoint(position);
            if (view.z < targetCamera.nearClipPlane || view.z > targetCamera.farClipPlane ||
                view.x < 0 || view.x > 1 || view.y < 0 || view.y > 1) continue;
            Ray ray = targetCamera.ViewportPointToRay(view);
            float distance = Vector3.Distance(ray.origin, position);
            if (distance >= nearest) continue;
            if (Physics.Raycast(ray, out RaycastHit hit, distance, targetCamera.cullingMask,
                QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(target.transform)) continue;
            nearest = distance;
            point = view;
        }
        return nearest < float.PositiveInfinity;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pointerDownPosition = eventData.position;
        dragging = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragging && Vector2.Distance(pointerDownPosition, eventData.position) >= dragThreshold)
        {
            dragging = true;
            eventData.eligibleForClick = false;
        }

        if (dragging && monitor != null)
            monitor.RotateCamera(targetCamera, eventData.delta);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        dragging = false;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        // The input module sends pointer-up before click, while its drag flag is still set.
        if (eventData.dragging) return;

        DoubleClickEvent doubleClick = GetComponentInParent<DoubleClickEvent>();
        if (doubleClick != null) doubleClick.HandlePointerClick(eventData);
    }
}
