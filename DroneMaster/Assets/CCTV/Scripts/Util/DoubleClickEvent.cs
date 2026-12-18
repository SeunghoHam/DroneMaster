using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Opens the matching prebuilt fullscreen panel when a panel is double-clicked.</summary>
public class DoubleClickEvent : MonoBehaviour, IPointerClickHandler
{
    public enum EventType
    {
        OpenMap,
        OpenCCTV,
        OpenOperator,
        OpenStatus,
        OpenRadar,
        OpenSound
    }

    [SerializeField] private EventType eventType;
    [SerializeField, Min(0.1f)] private float doubleClickInterval = 0.5f;
    [SerializeField, Min(1f)] private float clickDistanceThreshold = 30f;

    [Header("Fullscreen panels by event type")]
    public GameObject mapFullscreenPanel;
    public GameObject cctvFullscreenPanel;
    public GameObject operatorFullscreenPanel;
    public GameObject statusFullscreenPanel;
    public GameObject radarFullscreenPanel;
    public GameObject soundFullscreenPanel;

    private CCTVMonitor monitor;
    private Camera targetCamera;
    private RectTransform targetRect;
    private CCTVPanel targetPanel;
    private float lastClickTime = -1f;
    private Vector2 lastClickPosition;

    public EventType Type => eventType;

    public void Initialize(CCTVMonitor owner, Camera camera = null)
    {
        monitor = owner;
        targetCamera = camera;
        targetPanel = GetComponent<CCTVPanel>();
        targetRect = GetComponent<RectTransform>();
        lastClickTime = -1f;
        AssignFullscreenPanels(owner != null ? owner.Canvas : null);
        if (targetPanel != null)
            eventType = EventTypeFor(targetPanel.Type);
    }

    public void Initialize(CCTVMonitor owner, CCTVPanel panel)
    {
        monitor = owner;
        targetPanel = panel;
        targetCamera = panel != null ? panel.SourceCamera : null;
        targetRect = GetComponent<RectTransform>();
        lastClickTime = -1f;

        if (panel != null)
            eventType = EventTypeFor(panel.Type);

        AssignFullscreenPanels(owner != null ? owner.Canvas : null);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        HandlePointerClick(eventData);
    }

    /// <summary>Child feed images forward their click because they own CCTV drag input.</summary>
    public void HandlePointerClick(PointerEventData eventData)
    {
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left) return;
        if (!IsPointInsidePanel(eventData.position))
        {
            lastClickTime = -1f;
            return;
        }
        RegisterClick(eventData.position);
    }

    private void RegisterClick(Vector2 pointerPosition)
    {
        if (monitor == null || targetPanel == null || !IsAllowedInCurrentMode())
        {
            lastClickTime = -1f;
            return;
        }

        bool isDoubleClick = lastClickTime >= 0f
            && Time.unscaledTime - lastClickTime <= Mathf.Max(doubleClickInterval, 0.1f)
            && Vector2.Distance(pointerPosition, lastClickPosition) <= clickDistanceThreshold;

        if (!isDoubleClick)
        {
            lastClickTime = Time.unscaledTime;
            lastClickPosition = pointerPosition;
            return;
        }

        lastClickTime = -1f;
        InvokeDoubleClickAction();
    }

    private void InvokeDoubleClickAction()
    {
        if (monitor == null || targetPanel == null) return;

        GameObject fullscreenPanel = GetFullscreenPanelForEvent();
        if (fullscreenPanel == null && monitor.Canvas != null)
            fullscreenPanel = monitor.Canvas.GetFullscreenPanel(targetPanel.Type);

        if (fullscreenPanel == null)
        {
            Debug.LogError($"No runtime fullscreen panel is assigned for {targetPanel.Type}.", this);
            return;
        }

        monitor.OpenPanelFullscreen(targetPanel, targetPanel.Type, targetCamera, fullscreenPanel);
    }

    private bool IsAllowedInCurrentMode()
    {
        if (monitor == null || targetPanel == null) return false;

        if (targetPanel.Type == CCTVPanel.PanelType.Map)
            return monitor.CanOpenMapFullscreenByDoubleClick;

        if (targetPanel.Type == CCTVPanel.PanelType.CCTV)
            return monitor.CanOpenCCTVFullscreenByDoubleClick;

        return true;
    }

    private bool IsPointInsidePanel(Vector2 screenPosition)
    {
        if (targetRect == null) return false;

        Canvas canvas = GetComponentInParent<Canvas>();
        Camera eventCamera = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.rootCanvas.worldCamera
            : null;
        return RectTransformUtility.RectangleContainsScreenPoint(targetRect, screenPosition, eventCamera);
    }

    private GameObject GetFullscreenPanelForEvent()
    {
        switch (eventType)
        {
            case EventType.OpenMap: return mapFullscreenPanel;
            case EventType.OpenCCTV: return cctvFullscreenPanel;
            case EventType.OpenOperator: return operatorFullscreenPanel;
            case EventType.OpenStatus: return statusFullscreenPanel;
            case EventType.OpenRadar: return radarFullscreenPanel;
            case EventType.OpenSound: return soundFullscreenPanel;
            default: return null;
        }
    }

    private void AssignFullscreenPanels(CCTVMonitorCanvas canvas)
    {
        if (canvas == null) return;

        // Panel prefabs may reference prefab assets; use the matching runtime instances
        // owned by this CCTVMapCanvas so SetActive changes the visible scene objects.
        mapFullscreenPanel = canvas.fullscreenMapPanel;
        cctvFullscreenPanel = canvas.fullscreenCCTVPanel;
        operatorFullscreenPanel = canvas.fullscreenOperatorPanel;
        statusFullscreenPanel = canvas.fullscreenStatusPanel;
        radarFullscreenPanel = canvas.fullscreenRadarPanel;
        soundFullscreenPanel = canvas.fullscreenSoundSensePanel;
    }

    private static EventType EventTypeFor(CCTVPanel.PanelType type)
    {
        switch (type)
        {
            case CCTVPanel.PanelType.Map: return EventType.OpenMap;
            case CCTVPanel.PanelType.CCTV: return EventType.OpenCCTV;
            case CCTVPanel.PanelType.Operator: return EventType.OpenOperator;
            case CCTVPanel.PanelType.Status: return EventType.OpenStatus;
            case CCTVPanel.PanelType.Radar: return EventType.OpenRadar;
            case CCTVPanel.PanelType.SoundSense: return EventType.OpenSound;
            default: return EventType.OpenMap;
        }
    }
}
