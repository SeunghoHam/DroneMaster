using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using WarSim.Radar;

/// <summary>Routes pointer drag input to one CCTV camera.</summary>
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
    private float nextRefresh;
    private static readonly Color Normal = new Color32(213, 251, 255, 220);
    private static readonly Color Alert = new Color32(255, 90, 73, 255);

    public void Initialize(CCTVMonitor owner, Camera camera)
    {
        monitor = owner;
        if (targetCamera != camera) nextRefresh = 0;
        targetCamera = camera;

    }

    public void OnScroll(PointerEventData eventData)
    {
        if (monitor) monitor.ZoomCamera(targetCamera, eventData.scrollDelta.y);
        nextRefresh = 0;
    }

    private void OnEnable() => nextRefresh = 0;

    private void LateUpdate()
    {
        if (!link || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + .1f;
        bool live = targetCamera && targetCamera.isActiveAndEnabled && targetCamera.targetTexture;
        bool recording = live && monitor && monitor.IsRecording(targetCamera);
        link.text = !live ? "OFFLINE" : recording ? "REC" : "LIVE";
        link.color = live && !recording ? new Color32(102, 245, 203, 255) : Alert;
        clock.text = System.DateTime.Now.ToString("HH:mm:ss");
        Vector3 forward = live ? targetCamera.transform.forward : Vector3.forward;
        int azimuth = Mathf.RoundToInt(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg + 360) % 360;
        int elevation = Mathf.RoundToInt(Mathf.Asin(Mathf.Clamp(forward.y, -1, 1)) * Mathf.Rad2Deg);
        angles.text = live ? $"AZ {azimuth:000}°   EL {elevation:+0;-0;0}°" : "AZ ---   EL ---";
        zoom.text = live && monitor ? $"{monitor.GetZoom(targetCamera):0.00}x" : "--";
        Vector2 point = default;
        bool danger = live && FindThreat(out point);
        warning.transform.parent.gameObject.SetActive(danger);
        marker.gameObject.SetActive(danger);
        foreach (var corner in corners) corner.color = danger ? Alert : Normal;
        if (!danger) return;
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
