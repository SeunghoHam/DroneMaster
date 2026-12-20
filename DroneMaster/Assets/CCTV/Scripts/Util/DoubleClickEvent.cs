using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Routes panel double-clicks and operator release gestures.</summary>
public class DoubleClickEvent : MonoBehaviour, IPointerClickHandler, IPointerDownHandler,
    IPointerUpHandler, IDragHandler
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
    [SerializeField, Min(1f), Tooltip("오퍼레이터 쓰다듬기로 인식할 최소 좌우 이동 폭 (화면 픽셀)")]
    private float strokeThreshold = 24f;

    /// <summary>Once per press: true during a stroke, false on a tap's release.</summary>
    public event System.Action<bool> TouchOperator;
    private int? operatorPointer;
    private Vector2 minPoint, maxPoint;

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
        => Initialize(owner, GetComponent<CCTVPanel>(), camera);

    public void Initialize(CCTVMonitor owner, CCTVPanel panel)
        => Initialize(owner, panel, panel != null ? panel.SourceCamera : null);

    private void Initialize(CCTVMonitor owner, CCTVPanel panel, Camera camera)
    {
        monitor = owner;
        targetPanel = panel;
        targetCamera = camera;
        targetRect = transform as RectTransform;
        lastClickTime = -1f;

        if (panel != null)
            eventType = EventTypeFor(panel.Type);

        AssignFullscreenPanels(owner != null ? owner.Canvas : null);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        HandlePointerClick(eventData);
    }

    private void OnDisable()
    {
        operatorPointer = null;
        lastClickTime = -1f;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (!targetPanel || targetPanel.Type != CCTVPanel.PanelType.Operator ||
            e.button != PointerEventData.InputButton.Left || operatorPointer.HasValue) return;
        operatorPointer = e.pointerId;
        minPoint = maxPoint = e.position;
    }

    public void OnDrag(PointerEventData e)
    {
        if (operatorPointer != e.pointerId || e.button != PointerEventData.InputButton.Left) return;
        minPoint = Vector2.Min(minPoint, e.position);
        maxPoint = Vector2.Max(maxPoint, e.position);
        Vector2 span = maxPoint - minPoint;
        if (span.x < strokeThreshold || span.x <= span.y || !IsPointInsidePanel(e.position)) return;

        // Consume the press so further drag events and release cannot also trigger a tap.
        operatorPointer = null;
        Debug.Log("오퍼레이터쓰다듬기", this);
        TouchOperator?.Invoke(true);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (operatorPointer != e.pointerId || e.button != PointerEventData.InputButton.Left) return;
        operatorPointer = null;
        if (!IsPointInsidePanel(e.position)) return;
        Vector2 span = Vector2.Max(maxPoint, e.position) - Vector2.Min(minPoint, e.position);
        if (span.x >= strokeThreshold || span.y >= strokeThreshold) return;
        Debug.Log("오퍼레이터클릭", this);
        TouchOperator?.Invoke(false);
    }

    /// <summary>Child feed images forward their click because they own CCTV drag input.</summary>
    public void HandlePointerClick(PointerEventData eventData)
    {
        if (eventType == EventType.OpenOperator || eventData == null ||
            eventData.button != PointerEventData.InputButton.Left) return;
        if (!IsPointInsidePanel(eventData.position))
        {
            lastClickTime = -1f;
            return;
        }
        RegisterClick(eventData.position);
    }

    private void RegisterClick(Vector2 pointerPosition)
    {
        if (!IsAllowedInCurrentMode())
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
