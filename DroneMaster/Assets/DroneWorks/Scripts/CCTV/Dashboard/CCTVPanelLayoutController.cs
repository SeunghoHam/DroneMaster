using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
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

    [SerializeField] private TitleStyle panelTitleStyle = new TitleStyle();

    [SerializeField] private TitleStyle fullScreenPanelTitleStyle = new TitleStyle();

    [Header("Panel Header Icons")]
    public Sprite mapIcon;
    public Sprite cctvNorthIcon;
    public Sprite cctvWestIcon;
    public Sprite cctvEastIcon;
    public Sprite cctvSouthIcon;
    public Sprite soundSenseIcon;
    public Sprite operatorIcon;
    public Sprite statusIcon;
    public Sprite radarIcon;

    // Keep existing prefab assignments available as a fallback.
    [HideInInspector]
    public Sprite[] panelIcons = new Sprite[9];

    private readonly List<CCTVPanel> dashboardEntries = new();
    private CCTVMonitor monitor;
    private CCTVMonitorCanvas canvas;
    private GameObject activePanel;
    private RawImage fullscreenFeed;
    private bool? dashboardVisible;

    public GameObject FullscreenMapPanel => canvas != null ? canvas.FullscreenMapPanel : null;
    public bool IsFullscreenOpen => activePanel && activePanel.activeSelf;
    public bool IsShowingMap => ActiveType == CCTVPanel.PanelType.Map;
    public CCTVPanel.PanelType? ActiveType { get; private set; }
    public int ActiveCameraIndex { get; private set; } = -1;

    public void Initialize(CCTVMonitor owner, CCTVMonitorCanvas monitorCanvas, Camera[] cameras)
    {
        monitor = owner;
        canvas = monitorCanvas;
        dashboardEntries.Clear();

        if (canvas == null)
        {
            Debug.LogError("Assign a CCTVMonitorCanvas to CCTVPanelLayoutController.", this);
            return;
        }

        AddDashboardEntry(canvas.mapPanel, CCTVPanel.PanelType.Map, 0, null);
        for (int i = 0; canvas.cctvPanels != null && i < canvas.cctvPanels.Length; i++)
            AddDashboardEntry(canvas.cctvPanels[i], CCTVPanel.PanelType.CCTV, i + 1,
                cameras != null && i < cameras.Length ? cameras[i] : null);
        AddDashboardEntry(canvas.soundSensePanel, CCTVPanel.PanelType.SoundSense, 5, null);
        AddDashboardEntry(canvas.operatorPanel, CCTVPanel.PanelType.Operator, 6, null);
        AddDashboardEntry(canvas.statusPanel, CCTVPanel.PanelType.Status, 7, null);
        AddDashboardEntry(canvas.radarPanel, CCTVPanel.PanelType.Radar, 8, null);

        ConfigureFullscreenPanel(canvas.fullscreenMapPanel, CCTVPanel.PanelType.Map, 0);
        ConfigureFullscreenPanel(canvas.fullscreenCCTVPanel, CCTVPanel.PanelType.CCTV, 1);
        ConfigureFullscreenPanel(canvas.fullscreenSoundSensePanel, CCTVPanel.PanelType.SoundSense, 5);
        ConfigureFullscreenPanel(canvas.fullscreenOperatorPanel, CCTVPanel.PanelType.Operator, 6);
        ConfigureFullscreenPanel(canvas.fullscreenStatusPanel, CCTVPanel.PanelType.Status, 7);
        ConfigureFullscreenPanel(canvas.fullscreenRadarPanel, CCTVPanel.PanelType.Radar, 8);

        activePanel = null;
        ActiveType = null;
        ActiveCameraIndex = -1;
        dashboardVisible = null;
        fullscreenFeed = canvas.fullscreenCCTVMainView;
        if (!fullscreenFeed && canvas.fullscreenCCTVMainPanel)
            fullscreenFeed = canvas.fullscreenCCTVMainPanel.GetComponentInChildren<RawImage>(true);

        BindDashboard();
        operatorViews.Clear();
        BindOperatorView(canvas.operatorPanel);
        if (canvas.fullscreenOperatorPanel)
            BindOperatorView(canvas.fullscreenOperatorPanel.GetComponentInChildren<CCTVPanel>(true));
        SetDashboardPanelsActive(true);
    }

    private void AddDashboardEntry(CCTVPanel panel, CCTVPanel.PanelType type, int titleIndex, Camera camera)
    {
        if (panel == null)
        {
            Debug.LogError($"A prebuilt dashboard panel for {type} is not assigned on CCTVMonitorCanvas.", canvas);
            return;
        }

        Sprite icon = IconAt(titleIndex);
        panel.Configure(monitor, type, DisplayTitle(titleIndex), icon, panelTitleStyle, camera);
        // Sliding instruments are shown separately by the preview controller.
        if (type == CCTVPanel.PanelType.Map || type == CCTVPanel.PanelType.CCTV || type == CCTVPanel.PanelType.Operator)
            dashboardEntries.Add(panel);
        else
            panel.gameObject.SetActive(false);
    }

    private void ConfigureFullscreenPanel(GameObject root, CCTVPanel.PanelType fallbackType, int titleIndex)
    {
        if (root == null)
        {
            Debug.LogError($"A prebuilt fullscreen panel for {fallbackType} is not assigned on CCTVMonitorCanvas.", canvas);
            return;
        }

        root.SetActive(false);
        CCTVPanel[] panels = root.GetComponentsInChildren<CCTVPanel>(true);
        foreach (CCTVPanel panel in panels)
        {
            CCTVPanel.PanelType type = TypeFromPanelName(panel.gameObject.name, fallbackType);
            int panelTitleIndex = type == CCTVPanel.PanelType.CCTV ? 1 : TitleIndexFor(type, titleIndex);
            Sprite icon = IconAt(panelTitleIndex);
            panel.Configure(monitor, type, DisplayTitle(panelTitleIndex), icon, fullScreenPanelTitleStyle);
        }
    }

    private static CCTVPanel.PanelType TypeFromPanelName(string objectName, CCTVPanel.PanelType fallbackType)
    {
        if (objectName.IndexOf("Map", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return CCTVPanel.PanelType.Map;
        if (objectName.IndexOf("CCTV", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return CCTVPanel.PanelType.CCTV;
        if (objectName.IndexOf("Sound", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return CCTVPanel.PanelType.SoundSense;
        if (objectName.IndexOf("Operator", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return CCTVPanel.PanelType.Operator;
        if (objectName.IndexOf("Status", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return CCTVPanel.PanelType.Status;
        if (objectName.IndexOf("Radar", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return CCTVPanel.PanelType.Radar;
        return fallbackType;
    }

    private static int TitleIndexFor(CCTVPanel.PanelType type, int fallback)
    {
        switch (type)
        {
            case CCTVPanel.PanelType.Map: return 0;
            case CCTVPanel.PanelType.CCTV: return 1;
            case CCTVPanel.PanelType.SoundSense: return 5;
            case CCTVPanel.PanelType.Operator: return 6;
            case CCTVPanel.PanelType.Status: return 7;
            case CCTVPanel.PanelType.Radar: return 8;
            default: return fallback;
        }
    }

    private string DisplayTitle(int index)
    {
        string title = panelTitles != null && index >= 0 && index < panelTitles.Length
            ? panelTitles[index]
            : "PANEL";
        return (index + 1).ToString("00") + " | " + title;
    }

    private void ShowPanel(GameObject panel, CCTVPanel.PanelType type, int cameraIndex = -1)
    {
        if (!panel) return;
        if (zoomPanel) EndZoom();
        if (activePanel && activePanel != panel) activePanel.SetActive(false);
        ResetPreview();
        SetDashboardPanelsActive(true);
        activePanel = panel;
        ActiveType = type;
        ActiveCameraIndex = cameraIndex;
        CCTVPanel source = type == CCTVPanel.PanelType.Map ? canvas.mapPanel :
            type == CCTVPanel.PanelType.CCTV ? canvas.cctvPanels[cameraIndex] : null;
        if (source)
            BeginZoom((RectTransform)panel.transform, (RectTransform)source.transform);
        else
        {
            SetDashboardPanelsActive(false);
            panel.SetActive(true);
        }
    }

    public void OpenMap(GameObject assignedFullscreenPanel = null)
    {
        ShowPanel(assignedFullscreenPanel ? assignedFullscreenPanel : canvas.fullscreenMapPanel, CCTVPanel.PanelType.Map);
    }

    public void OpenCCTV(int cameraIndex, GameObject assignedFullscreenPanel = null)
    {
        if (!canvas || !monitor || cameraIndex < 0 || cameraIndex >= monitor.Cameras.Length ||
            cameraIndex >= canvas.cctvPanels.Length) return;

        var panel = assignedFullscreenPanel ? assignedFullscreenPanel : canvas.fullscreenCCTVPanel;
        if (!panel) return;
        Camera camera = monitor.Cameras[cameraIndex];
        ShowPanel(panel, CCTVPanel.PanelType.CCTV, cameraIndex);
        if (canvas.fullscreenCCTVMainPanel)
            canvas.fullscreenCCTVMainPanel.Configure(monitor, CCTVPanel.PanelType.CCTV,
                DisplayTitle(cameraIndex + 1), IconAt(cameraIndex + 1), fullScreenPanelTitleStyle, camera);
        if (fullscreenFeed) monitor.BindFeedInput(fullscreenFeed, camera);
        if (camera) SetFullscreenTexture(camera.targetTexture);
    }

    // The enlarged view can lose its binding independently of the camera and dashboard.
    internal void SetFullscreenTexture(RenderTexture texture)
    {
        if (fullscreenFeed && fullscreenFeed.texture != texture)
            fullscreenFeed.texture = texture;
    }

    internal bool DisplaysOperatorFeed(RenderTexture texture) =>
        operatorFeed && operatorFeed == texture &&
        (ActiveType == CCTVPanel.PanelType.Operator || (canvas.operatorPanel && canvas.operatorPanel.isActiveAndEnabled));

    public void OpenSingle(CCTVPanel.PanelType type, GameObject assignedFullscreenPanel = null)
    {
        if (type == CCTVPanel.PanelType.Map || type == CCTVPanel.PanelType.CCTV ||
            type == CCTVPanel.PanelType.Operator || !canvas) return;
        var root = assignedFullscreenPanel ? assignedFullscreenPanel : canvas.GetFullscreenPanel(type);
        if (!root) return;
        if (!activePanel && selected >= 0 && instruments[selected].Type == type)
        {
            activePanel = root;
            ActiveType = type;
            BeginZoom((RectTransform)root.transform);
            return;
        }
        ShowPanel(root, type);
    }

    public void CloseFullscreen()
    {
        if (zoomPanel)
        {
            if (closing) return;
            // Restore the same preview before the reverse transition starts.
            SetDashboardPanelsActive(true);
            closing = true;
            return;
        }
        if (activePanel) activePanel.SetActive(false);
        activePanel = null;
        ActiveType = null;
        ActiveCameraIndex = -1;
        SetDashboardPanelsActive(true);
    }

    private void SetDashboardPanelsActive(bool active)
    {
        if (dashboardVisible == active) return;
        dashboardVisible = active;
        if (consoleRoot) consoleRoot.gameObject.SetActive(active);
        foreach (var panel in dashboardEntries)
            if (panel) panel.gameObject.SetActive(active);
    }

    [SerializeField] private RectTransform consoleRoot;
    [SerializeField, Min(.01f)] private float slideDuration = .22f;
    private const float InstrumentHeight = .22f;
    [SerializeField] private RectTransform[] instrumentTiles = new RectTransform[3];
    [SerializeField] private RectTransform previewWindow;
    [SerializeField] private RectTransform slide;
    private CCTVPanel[] instruments;
    private int selected = -1;
    private float progress;

    [SerializeField, Min(.01f)] private float zoomDuration = .32f;
    private RectTransform zoomPanel;
    private RectTransform zoomSource;
    private Vector3 originalScale;
    private Vector2 originalPosition;
    [SerializeField] private RectTransform inputShield;
    private Vector2 originalMin, originalMax;
    private float zoomProgress;
    private bool closing;

    private void BeginZoom(RectTransform panel, RectTransform source = null)
    {
        zoomPanel = panel;
        zoomSource = source;
        originalScale = panel.localScale;
        originalPosition = panel.anchoredPosition;
        originalMin = panel.offsetMin;
        originalMax = panel.offsetMax;
        zoomProgress = 0;
        closing = false;
        inputShield.gameObject.SetActive(true);
        inputShield.SetAsLastSibling();
        panel.SetAsLastSibling();
        ApplyZoom();
        panel.gameObject.SetActive(true);
    }

    private void ApplyZoom()
    {
        var parent = (RectTransform)zoomPanel.parent;
        float t = Mathf.SmoothStep(0, 1, zoomProgress);
        if (zoomSource)
        {
            // Keep the fullscreen map's layout at its final size while the panel animates.
            Rect from = zoomSource.rect;
            Vector2 min = parent.InverseTransformPoint(zoomSource.TransformPoint(from.min));
            Vector2 max = parent.InverseTransformPoint(zoomSource.TransformPoint(from.max));
            var size = zoomPanel.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            var startScale = new Vector3((max.x - min.x) / size.x, (max.y - min.y) / size.y, originalScale.z);
            Vector2 pivot = zoomPanel.pivot;
            Vector2 startPosition = min + Vector2.Scale(max - min, pivot)
                - parent.rect.min - Vector2.Scale(parent.rect.size,
                    zoomPanel.anchorMin + Vector2.Scale(zoomPanel.anchorMax - zoomPanel.anchorMin, pivot));
            zoomPanel.localScale = Vector3.Lerp(startScale, originalScale, t);
            zoomPanel.anchoredPosition = Vector2.Lerp(startPosition, originalPosition, t);
            return;
        }
        // Sliding instruments start at the visible portion of their column.
        Vector2 low = parent.InverseTransformPoint(previewWindow.TransformPoint(previewWindow.rect.min));
        Vector2 high = parent.InverseTransformPoint(slide.TransformPoint(slide.rect.max));
        zoomPanel.offsetMin = Vector2.Lerp(low - parent.rect.min, originalMin, t);
        zoomPanel.offsetMax = Vector2.Lerp(high - parent.rect.max, originalMax, t);
    }

    private void EndZoom()
    {
        if (!zoomPanel) return;
        zoomPanel.gameObject.SetActive(false);
        zoomPanel.localScale = originalScale;
        zoomPanel.offsetMin = originalMin;
        zoomPanel.offsetMax = originalMax;
        zoomSource = null;
        zoomPanel = null;
        activePanel = null;
        ActiveType = null;
        ActiveCameraIndex = -1;
        inputShield.gameObject.SetActive(false);
    }

    private Camera mouseCamera;

    private void ReleaseMouseLook()
    {
        if (ReferenceEquals(mouseCamera, null)) return;
        mouseCamera = null;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void UpdateMouseLook()
    {
        var mouse = Mouse.current;
        if (closing || !IsFullscreenOpen || ActiveCameraIndex < 0 || !monitor ||
            !monitor.CanMonitor(ActiveCameraIndex) || mouse == null ||
            (!Application.isFocused && !Application.isBatchMode))
        {
            ReleaseMouseLook();
            return;
        }

        var camera = monitor.Cameras[ActiveCameraIndex];
        if (mouseCamera != camera)
        {
            mouseCamera = camera;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            return; // Ignore the delta generated by locking the pointer.
        }

        Vector2 delta = mouse.delta.ReadValue();
        if (delta != Vector2.zero) monitor.RotateCamera(camera, delta);
        monitor.ZoomCamera(camera, mouse.scroll.ReadValue().y);
    }

    private void OnDisable()
    {
        ReleaseMouseLook();
        if (zoomPanel)
        {
            EndZoom();
            SetDashboardPanelsActive(true);
        }
        ResetPreview();
    }

    private void ResetPreview()
    {
        if (selected >= 0 && instruments[selected]) instruments[selected].gameObject.SetActive(false);
        selected = -1;
        progress = 0;
        if (slide) slide.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (zoomPanel)
        {
            if (!closing && zoomProgress >= 1f) return;
            zoomProgress = Mathf.MoveTowards(zoomProgress, closing ? 0 : 1,
                Time.unscaledDeltaTime / Mathf.Max(.01f, zoomDuration));
            ApplyZoom();
            if (closing && zoomProgress <= 0) EndZoom();
            else if (!closing && zoomProgress >= 1f) SetDashboardPanelsActive(false);
            return;
        }
        if (!consoleRoot || !consoleRoot.gameObject.activeInHierarchy) return;
        RefreshHistory();
        RefreshInstruments();
        int hovered = -1;
        bool overSlide = false;
        // Shared boundary includes the visual padding between the buttons and the log.
        if (Application.isFocused && Mouse.current != null &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(consoleRoot,
                Mouse.current.position.ReadValue(), null, out Vector2 point) && consoleRoot.rect.Contains(point))
        {
            Vector2 uv = Rect.PointToNormalized(consoleRoot.rect, point);
            if (uv.y < InstrumentHeight)
                hovered = Mathf.Min(instruments.Length - 1, (int)(uv.x * instruments.Length));
            else
            {
                if (selected >= 0)
                {
                    Vector3 local = previewWindow.InverseTransformPoint(consoleRoot.TransformPoint(point));
                    Rect bounds = previewWindow.rect;
                    // Include the small gap above the button, but only in this column.
                    overSlide = local.x >= bounds.xMin && local.x <= bounds.xMax &&
                        local.y <= bounds.yMax + slide.anchoredPosition.y;
                }
                if (!overSlide)
                {
                    float wheel = Mouse.current.scroll.ReadValue().y;
                    if (wheel != 0) ScrollHistory(wheel > 0 ? 3 : -3);
                }
            }
        }

        if (hovered >= 0 && hovered != selected && instruments[hovered])
        {
            ResetPreview();
            selected = hovered;
            var tile = instrumentTiles[selected];
            Place(previewWindow, tile.anchorMin.x, InstrumentHeight, tile.anchorMax.x, 1);
            slide.gameObject.SetActive(true);
            instruments[selected].gameObject.SetActive(true);
        }
        if (selected < 0) return;
        bool keepOpen = hovered == selected || overSlide;
        progress = Mathf.MoveTowards(progress, keepOpen ? 1f : 0f,
            Time.unscaledDeltaTime / Mathf.Max(.01f, slideDuration));
        slide.anchoredPosition = Vector2.down * slide.rect.height * (1f - Mathf.SmoothStep(0, 1, progress));
        if (!keepOpen && progress <= 0) ResetPreview();
    }
    public enum CommandStatus { Waiting, InProgress, Completed, Failed, Cancelled }

    private sealed class CommandEntry
    {
        public string time, unit, description;
        public CommandStatus status;
    }

    private const int VisibleRows = 9;
    private readonly List<CommandEntry> commands = new List<CommandEntry>();
    [SerializeField] private TextMeshProUGUI[] cells = new TextMeshProUGUI[VisibleRows * 4];
    [SerializeField] private TextMeshProUGUI historyRange;
    private int rowsFromLatest;
    private bool historyDirty = true;

    public void RecordCommand(string command)
    {
        RecordCommand("-", command);
    }

    // IDs are one-based and stable for the lifetime of this dashboard.
    public int RecordCommand(string unit, string command, CommandStatus status = CommandStatus.Waiting)
    {
        if (string.IsNullOrWhiteSpace(command)) return 0;
        commands.Add(new CommandEntry
        {
            time = System.DateTime.Now.ToString("HH:mm:ss"),
            unit = string.IsNullOrWhiteSpace(unit) ? "-" : unit.Trim(),
            description = command.Trim(),
            status = status
        });
        if (rowsFromLatest > 0) rowsFromLatest++;
        historyDirty = true;
        return commands.Count;
    }

    public bool UpdateCommandStatus(int id, CommandStatus status)
    {
        if (id <= 0 || id > commands.Count) return false;
        commands[id - 1].status = status;
        historyDirty = true;
        return true;
    }

    private void ScrollHistory(int rows)
    {
        rowsFromLatest = Mathf.Clamp(rowsFromLatest + rows, 0, Mathf.Max(0, commands.Count - VisibleRows));
        historyDirty = true;
        RefreshHistory();
    }

    private void RefreshHistory()
    {
        if (!historyDirty || !historyRange) return;
        historyDirty = false;
        int end = commands.Count - rowsFromLatest;
        int start = Mathf.Max(0, end - VisibleRows);
        historyRange.text = end == 0 ? "명령 기록 없음" : $"{start + 1} - {end} / {commands.Count}";
        for (int row = 0; row < VisibleRows; row++)
        {
            if (start + row >= end)
            {
                for (int col = 0; col < 4; col++) cells[row * 4 + col].text = "";
                continue;
            }
            var command = commands[start + row];
            var (state, color) = command.status switch
            {
                CommandStatus.InProgress => ("진행 중", new Color32(99, 193, 255, 255)),
                CommandStatus.Completed => ("완료", new Color32(104, 231, 171, 255)),
                CommandStatus.Failed => ("실패", new Color32(255, 117, 120, 255)),
                CommandStatus.Cancelled => ("취소", new Color32(163, 173, 190, 255)),
                _ => ("대기 중", new Color32(255, 199, 111, 255))
            };
            cells[row * 4 + 0].text = command.time;
            cells[row * 4 + 1].text = command.unit;
            cells[row * 4 + 2].text = command.description;
            cells[row * 4 + 3].text = state;
            cells[row * 4 + 2].color = cells[row * 4 + 3].color = color;
        }
    }

    private static void Place(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = new Vector2(left, bottom);
        rect.anchorMax = new Vector2(right, top);
        rect.offsetMin = new Vector2(3, 3);
        rect.offsetMax = new Vector2(-3, -3);
    }

    private void BindDashboard()
    {
        instruments = new[] { canvas.radarPanel, canvas.soundSensePanel, canvas.statusPanel };
        radarSource = canvas.radarPanel ? canvas.radarPanel.GetComponentInChildren<WarSim.Radar.RadarController>(true) : null;
        var expand = slide.Find("ExpandInstrument").GetComponent<Button>();
        expand.onClick.RemoveListener(ExpandSelected);
        expand.onClick.AddListener(ExpandSelected);
        foreach (var panel in instruments)
        {
            if (!panel) continue;
            var root = canvas.GetFullscreenPanel(panel.Type);
            if (!root) continue;
            var close = root.transform.Find("CloseInstrument").GetComponent<Button>();
            close.onClick.RemoveListener(CloseInstrument);
            close.onClick.AddListener(CloseInstrument);
        }
        BindIcon(0, radarBarIcon);
        BindIcon(1, soundBarIcon);
        BindIcon(2, batteryBarIcon);
        if (soundDb.HasValue) soundValue.text = $"{soundDb} dB";
        if (batteryPercent.HasValue) batteryValue.text = $"배터리 {batteryPercent}%";
        RefreshHistory();
        RefreshInstruments();
    }

    private void BindIcon(int slot, Sprite sprite)
    {
        if (sprite) instrumentTiles[slot].Find("Icon").GetComponent<Image>().sprite = sprite;
    }

    private void ExpandSelected()
    {
        if (selected < 0 || zoomPanel) return;
        var panel = instruments[selected];
        monitor.OpenPanelFullscreen(panel, panel.Type, null);
    }

    private void CloseInstrument() => monitor.ExitFullscreen();

    [Header("Operator")]
    [SerializeField] private RenderTexture operatorFeed;
    [SerializeField] private AudioSource operatorVoice;

    private sealed class OperatorView
    {
        public TextMeshProUGUI state;
        public readonly RectTransform[] bars = new RectTransform[32];
        public bool receiving;
    }

    private readonly List<OperatorView> operatorViews = new List<OperatorView>(2);
    private readonly float[] voiceSamples = new float[1024];
    private float nextVoiceRefresh;

    private void BindOperatorView(CCTVPanel panel)
    {
        if (!panel) return;
        var body = panel.Body;
        var portrait = body.Find("OperatorPortrait");
        var feed = portrait.Find("LiveFeed").GetComponent<RawImage>();
        feed.texture = operatorFeed;
        feed.gameObject.SetActive(operatorFeed != null);
        portrait.GetComponent<Image>().enabled = !operatorFeed;
        if (operatorFeed)
            feed.GetComponent<AspectRatioFitter>().aspectRatio = (float)operatorFeed.width / operatorFeed.height;
        var strip = body.Find("OperatorComms");
        var view = new OperatorView { state = strip.Find("State").GetComponent<TextMeshProUGUI>() };
        var wave = strip.Find("Waveform");
        for (int i = 0; i < view.bars.Length; i++)
            view.bars[i] = (RectTransform)wave.GetChild(i);
        operatorViews.Add(view);
    }

    private void LateUpdate()
    {
        UpdateMouseLook();
        if (Time.unscaledTime < nextVoiceRefresh) return;
        nextVoiceRefresh = Time.unscaledTime + 1f / 30f;
        foreach (var view in operatorViews)
        {
            if (!view.state || !view.state.isActiveAndEnabled) continue;
            bool playing = operatorVoice && operatorVoice.isActiveAndEnabled &&
                operatorVoice.isPlaying && !operatorVoice.mute;
            if (!playing && !view.receiving) continue;
            if (playing) operatorVoice.GetOutputData(voiceSamples, 0);
            int stride = voiceSamples.Length / view.bars.Length;
            bool receiving = false;
            for (int i = 0; i < view.bars.Length; i++)
            {
                float peak = 0;
                if (playing)
                    for (int j = i * stride; j < (i + 1) * stride; j++)
                        peak = Mathf.Max(peak, Mathf.Abs(voiceSamples[j]));
                if (peak < .001f) peak = 0;
                receiving |= peak > 0;
                float half = .48f * Mathf.Clamp01(Mathf.Sqrt(peak) * 1.6f);
                var bar = view.bars[i];
                bar.anchorMin = new Vector2(bar.anchorMin.x, .5f - half);
                bar.anchorMax = new Vector2(bar.anchorMax.x, .5f + half);
            }
            if (view.receiving == receiving) continue;
            view.receiving = receiving;
            view.state.text = receiving ? "COMMS  /  수신 중" : "COMMS  /  대기";
            view.state.color = receiving ? new Color32(106, 228, 216, 255) : new Color32(148, 177, 196, 255);
        }
    }

    [Header("Instrument Bar Icons")]
    [SerializeField] private Sprite radarBarIcon;
    [SerializeField] private Sprite soundBarIcon;
    [SerializeField] private Sprite batteryBarIcon;

    [SerializeField] private TextMeshProUGUI radarValue, soundValue, batteryValue;
    private WarSim.Radar.RadarController radarSource;
    private float nextRadarRefresh;
    private int? previousCount;
    private int? soundDb, batteryPercent;

    public void SetSoundLevel(float decibels)
    {
        int value = Mathf.RoundToInt(decibels);
        if (soundDb == value && soundValue) return;
        soundDb = value;
        if (soundValue) soundValue.text = $"{value} dB";
    }

    public void SetBatteryPercent(float percent)
    {
        int value = Mathf.Clamp(Mathf.RoundToInt(percent), 0, 100);
        if (batteryPercent == value && batteryValue) return;
        batteryPercent = value;
        if (batteryValue) batteryValue.text = $"배터리 {value}%";
    }

    private void RefreshInstruments()
    {
        if (!radarSource || Time.unscaledTime < nextRadarRefresh) return;
        nextRadarRefresh = Time.unscaledTime + .25f;
        int? count = radarSource.CountTargetsInRange();
        if (previousCount == count) return;
        previousCount = count;
        radarValue.text = count.HasValue ? $"범위 내 {count.Value:00}개" : "범위 내 --개";
    }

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
            case 6: icon = operatorIcon; break;
            case 7: icon = statusIcon; break;
            case 8: icon = radarIcon; break;
            default: return null;
        }

        if (icon != null) return icon;
        return panelIcons != null && index < panelIcons.Length ? panelIcons[index] : null;
    }
}
