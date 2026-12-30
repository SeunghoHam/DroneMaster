using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Switches between panel instances already placed in the CCTVMapCanvas prefab.</summary>
public class CCTVPanelLayoutController : MonoBehaviour
{
    [Tooltip("Displayed title text in Map, CCTV 1-4, SoundSense, Operator, Status, Radar order.")]
    public string[] panelTitles =
    {
        "MAP & TACTICAL TERRAIN", "CCTV 01 - NORTH", "CCTV 02 - WEST", "CCTV 03 - EAST",
        "CCTV 04 - SOUTH", "SOUND SENSE", "OPERATOR", "STATUS", "MAIN TACTICAL RADAR"
    };

    [System.Serializable]
    public sealed class TitleStyle
    {
        public TMP_FontAsset font;
        public Color color = new Color(0.86f, 0.93f, 0.96f, 1f);
        [Min(1f)] public float fontSize = 16f;
    }

    [SerializeField] private TitleStyle fullScreenPanelTitleStyle = new TitleStyle();

    [Header("Panel Header Icons")]
    public Sprite mapIcon;
    public Sprite cctvNorthIcon;
    public Sprite cctvWestIcon;
    public Sprite cctvEastIcon;
    public Sprite cctvSouthIcon;
    public Sprite soundSenseIcon;
    public Sprite radarIcon;

    // Keep existing prefab assignments available as a fallback.
    [HideInInspector]
    public Sprite[] panelIcons = new Sprite[9];

    private CCTVMonitor monitor;
    private CCTVMonitorCanvas canvas;
    private Camera mouseCamera;
    private int lastCamera;
    private CursorLockMode previousLock;
    private bool previousVisibility;
    public int ActiveCameraIndex { get; private set; } = -1;
    [Header("Map Transition")]
    [SerializeField, Min(0), Tooltip("전체 지도 확대 및 축소 시간(초). 0은 즉시 전환합니다.")]
    private float mapTransitionDuration = .3f;
    private RectTransform mapRoot, miniMap;
    private CanvasGroup mapGroup;
    private float mapProgress;
    private bool mapTargetOpen;
    public bool IsShowingMap => mapTargetOpen;
    public event System.Action StandaloneMapClosed;
    public bool IsFullscreenOpen => ActiveCameraIndex >= 0 || IsShowingMap;

    public void Initialize(CCTVMonitor owner, CCTVMonitorCanvas views)
    {
        monitor = owner;
        canvas = views;
        signalView = canvas.fullscreenCCTVPanel.GetComponent<CCTVSignalView>();
        mapRoot = (RectTransform)canvas.fullscreenMapPanel.transform;
        mapGroup = mapRoot.GetComponent<CanvasGroup>();
        miniMap = (RectTransform)canvas.fullscreenCCTVPanel.GetComponentInChildren<MapView>(true).transform;
        CloseFullscreen();
        foreach (var panel in canvas.GetComponentsInChildren<CCTVPanel>(true))
        {
            if (panel == canvas.fullscreenCCTVMainPanel) continue;
            var type = panel.GetComponentInChildren<MapView>(true) ? CCTVPanel.PanelType.Map :
                panel.GetComponentInChildren<WarSim.Radar.RadarController>(true)
                    ? CCTVPanel.PanelType.Radar : CCTVPanel.PanelType.SoundSense;
            int slot = type == CCTVPanel.PanelType.Map ? 0 : type == CCTVPanel.PanelType.Radar ? 8 : 5;
            panel.Configure(monitor, type, DisplayTitle(slot), IconAt(slot), fullScreenPanelTitleStyle);
        }
    }

    private void OnEnable()
    {
        previousLock = Cursor.lockState;
        previousVisibility = Cursor.visible;
        CaptureCursor();
    }

    private static void CaptureCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (focused && isActiveAndEnabled)
        {
            mouseCamera = null;
            CaptureCursor();
        }
    }

    // In field mode the first-person controller takes ownership directly.
    public bool ReturnToPlayer { get; set; }

    private void OnDisable()
    {
        if (canvas) CloseFullscreen();
        mouseCamera = null;
        if (ReturnToPlayer)
        {
            ReturnToPlayer = false;
            return;
        }
        Cursor.lockState = previousLock;
        Cursor.visible = previousVisibility;
    }

    public void OpenCCTV(int index)
    {
        if (!monitor || index < 0 || index >= monitor.Cameras.Length) return;
        var camera = monitor.Cameras[index];
        if (!camera) return;
        ActiveCameraIndex = lastCamera = index;
        mouseCamera = null;
        ResetMap();
        canvas.fullscreenCCTVPanel.SetActive(true);
        string title = DisplayTitle(index + 1);
        canvas.fullscreenCCTVMainPanel.Configure(monitor, CCTVPanel.PanelType.CCTV,
            title, IconAt(index + 1), fullScreenPanelTitleStyle, camera);
        monitor.BindFeedInput(canvas.fullscreenCCTVMainView, camera);
        SetFullscreenTexture(camera.targetTexture);
        signalView.Connect(signalDuration, title);
    }

    internal void SetFullscreenTexture(RenderTexture texture)
    {
        if (canvas.fullscreenCCTVMainView.texture != texture)
            canvas.fullscreenCCTVMainView.texture = texture;
    }

    public bool MapOpenedFromCCTV { get; private set; }

    public void OpenMap()
    {
        // A second press during the reverse animation resumes from its current size.
        if (!mapRoot.gameObject.activeSelf)
            MapOpenedFromCCTV = ActiveCameraIndex >= 0;
        mapTargetOpen = true;
        ActiveCameraIndex = -1;
        mouseCamera = null;
        mapRoot.SetAsLastSibling();
        mapRoot.gameObject.SetActive(true);
        if (mapTransitionDuration <= 0) AnimateMap();
    }

    public void CloseMap()
    {
        mapTargetOpen = false;
        if (MapOpenedFromCCTV) canvas.fullscreenCCTVPanel.SetActive(true);
        if (mapTransitionDuration <= 0) AnimateMap();
    }

    private void ResetMap()
    {
        mapTargetOpen = MapOpenedFromCCTV = false;
        mapProgress = 0;
        mapRoot.gameObject.SetActive(false);
        mapRoot.localScale = Vector3.one;
        mapRoot.anchoredPosition = Vector2.zero;
        mapGroup.alpha = 1;
    }

    private void AnimateMap()
    {
        float target = mapTargetOpen ? 1 : 0;
        mapProgress = mapTransitionDuration <= 0 ? target :
            Mathf.MoveTowards(mapProgress, target, Time.unscaledDeltaTime / mapTransitionDuration);
        float t = Mathf.SmoothStep(0, 1, mapProgress);
        Vector2 origin = Vector2.zero;
        float startScale = .85f;
        if (MapOpenedFromCCTV && t < 1)
        {
            // Use the live minimap bounds so letterboxing and safe-area offsets are included.
            var parent = (RectTransform)mapRoot.parent;
            var bounds = miniMap.rect;
            Vector2 min = parent.InverseTransformPoint(miniMap.TransformPoint(bounds.min));
            Vector2 max = parent.InverseTransformPoint(miniMap.TransformPoint(bounds.max));
            origin = (min + max) * .5f - parent.rect.center;
            var size = mapRoot.rect.size;
            if (size.x > 0 && size.y > 0)
                startScale = Mathf.Min((max.x - min.x) / size.x, (max.y - min.y) / size.y);
        }
        mapRoot.localScale = Vector3.one * Mathf.Lerp(startScale, 1, t);
        mapRoot.anchoredPosition = Vector2.Lerp(origin, Vector2.zero, t);
        mapGroup.alpha = MapOpenedFromCCTV ? Mathf.SmoothStep(0, 1, mapProgress * 4) : t;

        if (mapProgress == 1 && mapTargetOpen)
            canvas.fullscreenCCTVPanel.SetActive(false);
        else if (mapProgress == 0 && !mapTargetOpen)
        {
            bool resume = MapOpenedFromCCTV;
            ResetMap();
            if (resume) ActiveCameraIndex = lastCamera;
            else StandaloneMapClosed?.Invoke();
        }
    }

    public void CloseFullscreen()
    {
        ResetMap();
        signalView.ResetSignal();
        ActiveCameraIndex = -1;
        mouseCamera = null;
        canvas.fullscreenCCTVPanel.SetActive(false);
    }

    private void LateUpdate()
    {
        if (!monitor) return;
        if (mapRoot.gameObject.activeSelf)
        {
            if (!mapTargetOpen || mapProgress < 1) AnimateMap();
            return;
        }
        // Scenes that start directly on this canvas have no interaction zone selection.
        if (ActiveCameraIndex < 0) OpenCCTV(lastCamera);
        var mouse = Mouse.current;
        if (ActiveCameraIndex < 0 || !monitor.CanMonitor(ActiveCameraIndex) || mouse == null ||
            (!Application.isFocused && !Application.isBatchMode)) return;

        var camera = monitor.Cameras[ActiveCameraIndex];
        if (mouseCamera != camera)
        {
            mouseCamera = camera;
            return;
        }
        if (signalView.Connecting) return;
        var delta = mouse.delta.ReadValue();
        if (delta != Vector2.zero) monitor.RotateCamera(camera, delta);
        monitor.ZoomCamera(camera, mouse.scroll.ReadValue().y);
    }

    public void RecordCommand(string message) => ShowOperatorEvent(message);

    private string DisplayTitle(int index)
    {
        string title = panelTitles != null && index >= 0 && index < panelTitles.Length
            ? panelTitles[index]
            : "PANEL";
        return (index + 1).ToString("00") + " | " + title;
    }

    [Header("CCTV Signal")]
    [SerializeField, Min(0), Tooltip("신호 연결 시간(초). 0이면 즉시 표시합니다.")]
    private float signalDuration = .25f;
    [SerializeField, Min(.1f)] private float transmissionDuration = 5f;
    private CCTVSignalView signalView;

    internal void UpdateOperator(RectTransform fieldRoot)
    {
        if (!signalView) return;
        bool field = !isActiveAndEnabled && fieldRoot;
        bool console = isActiveAndEnabled && ActiveCameraIndex >= 0;
        if ((field || console) && Keyboard.current?.oKey.wasPressedThisFrame == true)
            signalView.ToggleOperatorTest();
        signalView.UpdateOperator(field ? fieldRoot : null, console);
    }

    public void ShowOperatorEvent(string message)
    {
        if (signalView)
            signalView.ShowTransmission(message, transmissionDuration);
    }

    public void HideOperatorEvent() => ShowOperatorEvent(null);

    private Sprite IconAt(int index)
    {
        Sprite icon;
        switch (index)
        {
            case 0: icon = mapIcon; break;
            case 1: icon = cctvNorthIcon; break;
            case 2: icon = cctvWestIcon; break;
            case 3: icon = cctvEastIcon; break;
            case 4: icon = cctvSouthIcon; break;
            case 5: icon = soundSenseIcon; break;
            case 8: icon = radarIcon; break;
            default: return null;
        }

        if (icon != null) return icon;
        return panelIcons != null && index < panelIcons.Length ? panelIcons[index] : null;
    }
}
