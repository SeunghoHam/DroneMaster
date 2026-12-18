using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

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

    private readonly List<PanelEntry> dashboardEntries = new List<PanelEntry>();
    private CCTVMonitor monitor;
    private CCTVMonitorCanvas canvas;
    private int activeCameraIndex = -1;

    private sealed class PanelEntry
    {
        public CCTVPanel panel;
    }

    public GameObject FullscreenMapPanel => canvas != null ? canvas.FullscreenMapPanel : null;
    public bool IsFullscreenOpen
    {
        get
        {
            if (canvas == null) return false;
            foreach (GameObject fullscreenPanel in canvas.GetAllFullscreenPanels())
                if (fullscreenPanel != null && fullscreenPanel.activeSelf) return true;
            return false;
        }
    }

    public bool IsShowingMap => canvas != null && canvas.FullscreenMapPanel != null && canvas.FullscreenMapPanel.activeSelf;
    public int ActiveCameraIndex => activeCameraIndex;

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

        foreach (GameObject fullscreenPanel in canvas.GetAllFullscreenPanels())
            if (fullscreenPanel != null) fullscreenPanel.SetActive(false);

        SetDashboardPanelsActive(true);
        activeCameraIndex = -1;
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
        DoubleClickEvent doubleClick = panel.GetComponent<DoubleClickEvent>();
        if (doubleClick == null) doubleClick = panel.gameObject.AddComponent<DoubleClickEvent>();
        doubleClick.Initialize(monitor, panel);
        dashboardEntries.Add(new PanelEntry { panel = panel });
    }

    private void ConfigureFullscreenPanel(GameObject root, CCTVPanel.PanelType fallbackType, int titleIndex)
    {
        if (root == null)
        {
            Debug.LogError($"A prebuilt fullscreen panel for {fallbackType} is not assigned on CCTVMonitorCanvas.", canvas);
            return;
        }

        CCTVPanel[] panels = root.GetComponentsInChildren<CCTVPanel>(true);
        foreach (CCTVPanel panel in panels)
        {
            CCTVPanel.PanelType type = TypeFromPanelName(panel.gameObject.name, fallbackType);
            int panelTitleIndex = type == CCTVPanel.PanelType.CCTV ? 1 : TitleIndexFor(type, titleIndex);
            Sprite icon = IconAt(panelTitleIndex);
            panel.Configure(monitor, type, DisplayTitle(panelTitleIndex), icon, fullScreenPanelTitleStyle);
            DoubleClickEvent doubleClick = panel.GetComponent<DoubleClickEvent>();
            if (doubleClick == null) doubleClick = panel.gameObject.AddComponent<DoubleClickEvent>();
            doubleClick.Initialize(monitor, panel);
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

    public void OpenMap(GameObject assignedFullscreenPanel = null)
    {
        CloseFullscreen();
        SetDashboardPanelsActive(false);
        GameObject panel = assignedFullscreenPanel != null
            ? assignedFullscreenPanel
            : canvas != null ? canvas.fullscreenMapPanel : null;
        if (panel != null) panel.SetActive(true);
        activeCameraIndex = -1;
    }

    public void OpenCCTV(int cameraIndex, GameObject assignedFullscreenPanel = null)
    {
        if (canvas == null || canvas.cctvPanels == null || cameraIndex < 0 || cameraIndex >= canvas.cctvPanels.Length)
            return;

        CloseFullscreen();
        SetDashboardPanelsActive(false);

        GameObject fullscreenPanel = assignedFullscreenPanel != null
            ? assignedFullscreenPanel
            : canvas.fullscreenCCTVPanel;
        if (fullscreenPanel != null)
            fullscreenPanel.SetActive(true);

        Camera camera = cameraIndex < (monitor != null && monitor.Cameras != null ? monitor.Cameras.Length : 0)
            ? monitor.Cameras[cameraIndex]
            : null;
        if (canvas.fullscreenCCTVMainPanel != null)
            canvas.fullscreenCCTVMainPanel.Configure(monitor, CCTVPanel.PanelType.CCTV,
                DisplayTitle(cameraIndex + 1), IconAt(cameraIndex + 1), fullScreenPanelTitleStyle, camera);

        RawImage mainView = canvas.fullscreenCCTVMainView;
        if (mainView == null && canvas.fullscreenCCTVMainPanel != null)
            mainView = canvas.fullscreenCCTVMainPanel.GetComponentInChildren<RawImage>(true);
        if (mainView != null)
        {
            mainView.texture = camera != null ? camera.targetTexture : null;
            mainView.raycastTarget = true;
            CCTVFeedInput input = mainView.GetComponent<CCTVFeedInput>();
            if (input == null) input = mainView.gameObject.AddComponent<CCTVFeedInput>();
            input.Initialize(monitor, camera);
        }

        activeCameraIndex = cameraIndex;
    }

    public void RefreshActiveCCTVFeed()
    {
        if (canvas == null || activeCameraIndex < 0 || !IsFullscreenOpen || monitor == null || monitor.Cameras == null)
            return;

        if (activeCameraIndex >= monitor.Cameras.Length) return;
        Camera camera = monitor.Cameras[activeCameraIndex];
        if (camera == null || camera.targetTexture == null) return;

        RawImage mainView = canvas.fullscreenCCTVMainView;
        if (mainView == null && canvas.fullscreenCCTVMainPanel != null)
            mainView = canvas.fullscreenCCTVMainPanel.GetComponentInChildren<RawImage>(true);
        if (mainView == null) return;

        if (mainView.texture != camera.targetTexture)
            mainView.texture = camera.targetTexture;
        mainView.raycastTarget = true;

        CCTVFeedInput input = mainView.GetComponent<CCTVFeedInput>();
        if (input == null) input = mainView.gameObject.AddComponent<CCTVFeedInput>();
        input.Initialize(monitor, camera);
    }

    public void OpenSingle(CCTVPanel.PanelType type, GameObject assignedFullscreenPanel = null)
    {
        if (type == CCTVPanel.PanelType.Map || type == CCTVPanel.PanelType.CCTV || canvas == null) return;

        CloseFullscreen();
        SetDashboardPanelsActive(false);
        GameObject root = assignedFullscreenPanel != null
            ? assignedFullscreenPanel
            : canvas.GetFullscreenPanel(type);
        if (root != null) root.SetActive(true);
        activeCameraIndex = -1;
    }

    public void CloseFullscreen()
    {
        if (canvas != null)
        {
            foreach (GameObject fullscreenPanel in canvas.GetAllFullscreenPanels())
                if (fullscreenPanel != null) fullscreenPanel.SetActive(false);
        }

        SetDashboardPanelsActive(true);
        activeCameraIndex = -1;
    }

    private void SetDashboardPanelsActive(bool active)
    {
        foreach (PanelEntry entry in dashboardEntries)
            if (entry.panel != null)
                entry.panel.gameObject.SetActive(active);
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
