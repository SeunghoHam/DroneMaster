using System;
using System.Collections.Generic;
using DroneMaster.HQWalkthrough;
using DroneMaster.Station;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Connects CCTV feeds to prebuilt console panels and handles mode switching.</summary>
// After the station selects its textures (-20), before the feed HUD reads camera state.
[DefaultExecutionOrder(-10)]
public class CCTVMonitor : MonoBehaviour
{
    [SerializeField, Tooltip("게임 시작 시 CCTVobj를 이 Transform의 월드 위치로 이동합니다. 비워 두면 현재 위치를 유지합니다.")]
    private Transform baseCamp;
    [SerializeField] private Camera[] cameras;
    [Tooltip("CCTV 01–04 순서의 설치 위치와 방향입니다. 비어 있는 항목은 기존 카메라 배치를 유지합니다.")]
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private DroneHQ.HQDisplay[] screens;
    private Transform SpawnPoint(int index) =>
        index < (spawnPoints?.Length ?? 0) ? spawnPoints[index] : null;

    [Tooltip("Assign the CCTVMapCanvas instance from the active scene. A prefab-asset reference is detected and replaced with a scene instance at runtime.")]
    [SerializeField] private GameObject mapCanvas;
    [SerializeField, Min(128)] private int renderTextureSize = 512;
    [SerializeField, Min(0.01f)] private float rotationSensitivity = 0.15f;
    [SerializeField, Range(1f, 89f)] private float verticalRotationLimit = 80f;
    [SerializeField, Range(1f, 180f)] private float horizontalRotationLimit = 60f;

    [Header("CCTV Refresh Rates")]
    [SerializeField, Range(1, 120)] private int dashboardFps = 15;
    [SerializeField, Range(1, 120)] private int controlFps = 30;
    [SerializeField, Range(1, 120)] private int fullscreenFps = 60;
    [SerializeField, Min(0f)] private float controlHoldSeconds = .35f;

    private sealed class Feed
    {
        public Camera Camera;
        public DroneHQ.HQDisplay Screen;
        public MeshRenderer ScreenSurface;
        public RenderTexture Texture;
        public bool OwnsTexture;
        public bool Suspended;
        public int Rate;
        public long LastTick;
        public double ControlUntil;

        public bool ShouldRender(double now, int fps, double phase)
        {
            // Stagger steady-state updates. Never accumulate missed frames.
            long tick = (long)Math.Floor(now * fps + phase);
            bool due = fps > 0 && (Rate != fps || tick != LastTick);
            Rate = fps;
            LastTick = tick;
            return due;
        }
    }

    private Feed[] feeds = Array.Empty<Feed>();
    private RenderTexture fullscreenTexture;
    private Feed fullscreenFeed;
    private UIManager uiManager;
    private Camera roomCamera;
    private Plane[] roomFrustum;
    private readonly Dictionary<Camera, Quaternion> startingRotations = new Dictionary<Camera, Quaternion>();
    private readonly Dictionary<Camera, Vector2> rotationOffsets = new Dictionary<Camera, Vector2>();
    private readonly Dictionary<Camera, float> baseLens = new Dictionary<Camera, float>();
    private readonly HashSet<Camera> recordingFeeds = new HashSet<Camera>();

    // Called by the recorder when capture actually starts or stops.
    public void SetRecordingIndicator(Camera camera, bool recording)
    {
        if (!camera) return;
        if (recording) recordingFeeds.Add(camera);
        else recordingFeeds.Remove(camera);
    }

    public bool IsRecording(Camera camera) => recordingFeeds.Contains(camera);

    // A skipped render frame should not make the HUD report a disconnected camera.
    public bool IsFeedOnline(Camera camera)
    {
        if (!camera || !camera.gameObject.activeInHierarchy || !camera.targetTexture) return false;
        if (camera.enabled) return true;
        foreach (var feed in feeds)
            if (feed != null && feed.Camera == camera) return feed.Suspended && feed.Rate > 0;
        return false;
    }

    [SerializeField] private RectTransform operatorCanvas;
    private CCTVMonitorCanvas monitorCanvas;
    private MapView fullscreenMapView;
    private CCTVPanelLayoutController panelLayouts;

    public bool CanOpenMapFullscreenByDoubleClick => panelLayouts && (!panelLayouts.IsFullscreenOpen || panelLayouts.IsShowingMap);
    public bool CanOpenCCTVFullscreenByDoubleClick => !IsMapShowing();
    internal int MapCameraIndex => panelLayouts && panelLayouts.isActiveAndEnabled ? panelLayouts.ActiveCameraIndex : -1;
    internal bool IsControllingCamera => panelLayouts && panelLayouts.isActiveAndEnabled && panelLayouts.ActiveCameraIndex >= 0;
    public Camera[] Cameras => cameras;
    public CCTVMonitorCanvas Canvas => monitorCanvas;

    private void Awake()
    {
        if (baseCamp != null)
            transform.position = baseCamp.position;

        CCTVMonitorCanvas canvas = GetAssignedCanvas();
        if (canvas == null)
        {
            Debug.LogError("Assign a CCTVMapCanvas scene instance to CCTVMonitor or place one in the loaded scene.", this);
            return;
        }

        monitorCanvas = canvas;
        mapCanvas = canvas.gameObject;
        uiManager = canvas.GetComponentInParent<UIManager>(true);
        fullscreenMapView = canvas.FullscreenMapView;
        if (!canvas.fullscreenCCTVMainView || !fullscreenMapView)
        {
            Debug.LogError("Assign the main CCTV output and fullscreen map.", canvas);
            return;
        }
        var mapViews = canvas.GetComponentsInChildren<MapView>(true);
        foreach (var mapView in mapViews)
            mapView.SetInteractionEnabled(false);

        cameras = ResolveCameras();

        for (int i = 0; i < cameras.Length; i++)
        {
            Camera camera = cameras[i];
            if (camera == null) continue;
            var point = SpawnPoint(i);
            if (point) camera.transform.SetPositionAndRotation(point.position, point.rotation);
            startingRotations[camera] = camera.transform.localRotation;
            baseLens[camera] = LensSize(camera);
            rotationOffsets[camera] = Vector2.zero;
            AudioListener listener = camera.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = false;
        }

        BindCameraFeeds(canvas);

        panelLayouts = canvas.GetComponent<CCTVPanelLayoutController>();
        if (panelLayouts == null)
        {
            Debug.LogError("CCTVMapCanvas needs a CCTVPanelLayoutController.", canvas);
            return;
        }

        panelLayouts.Initialize(this, canvas);

        CCTVRangeInMap rangeInMap = canvas.GetComponent<CCTVRangeInMap>();
        if (rangeInMap != null)
            rangeInMap.Initialize(cameras, mapViews, this);
    }

    private void Start()
    {
        // The field tablet is created in TestPlayer.Awake, outside the CCTV canvas.
        if (!DroneFieldTablet.IsTestMap(gameObject.scene)) return;
        foreach (var tablet in FindObjectsByType<DroneFieldTablet>())
            if (tablet.gameObject.scene == gameObject.scene)
            {
                uiManager = tablet.GetComponent<UIManager>();
                break;
            }

        foreach (var walker in FindObjectsByType<FirstPersonWalk>())
            if (walker.gameObject.scene == gameObject.scene && walker.isActiveAndEnabled && walker.eyes &&
                walker.eyes.TryGetComponent(out roomCamera))
            {
                roomFrustum = new Plane[6];
                break;
            }
    }

    // A fullscreen map can suspend every video feed without disconnecting the cameras.
    public bool CanMonitor(int index)
    {
        if (index >= cameras.Length || !cameras[index] || !cameras[index].gameObject.activeInHierarchy)
            return false;
        return cameras[index].enabled || (index < feeds.Length && feeds[index]?.Suspended == true);
    }

    private Camera[] ResolveCameras()
    {
        if (cameras != null && cameras.Length > 0) return cameras;
        return Array.FindAll(GetComponentsInChildren<Camera>(true), c => c.transform != transform);
    }

#if UNITY_EDITOR
    public Vector3[] GetBakeOrigins()
    {
        var sources = ResolveCameras();
        var origins = new Vector3[Math.Min(4, sources.Length)];
        for (int i = 0; i < origins.Length; i++)
        {
            if (!sources[i]) throw new InvalidOperationException($"CCTV {i + 1} 카메라가 없습니다.");
            var point = SpawnPoint(i);
            if (point)
            {
                origins[i] = point.position;
                continue;
            }
            var pose = sources[i].transform;
            origins[i] = pose.position;
            if (!Application.isPlaying && baseCamp && pose.IsChildOf(transform))
                origins[i] += baseCamp.position - transform.position;
        }
        return origins;
    }
#endif

    private CCTVMonitorCanvas GetAssignedCanvas()
    {
        if (mapCanvas != null)
        {
            CCTVMonitorCanvas assigned = mapCanvas.GetComponent<CCTVMonitorCanvas>();
            if (assigned == null) assigned = mapCanvas.GetComponentInChildren<CCTVMonitorCanvas>(true);
            if (assigned != null && assigned.gameObject.scene.IsValid()) return assigned;

            // A prefab asset is not a scene object. Ignore that reference and resolve
            // the unique loaded scene instance below; the runtime field is then updated.
        }

        CCTVMonitorCanvas[] sceneCanvases = FindObjectsByType<CCTVMonitorCanvas>(FindObjectsInactive.Include);
        CCTVMonitorCanvas activeSceneCanvas = null;
        foreach (CCTVMonitorCanvas sceneCanvas in sceneCanvases)
        {
            if (sceneCanvas == null || !sceneCanvas.gameObject.scene.IsValid() || !sceneCanvas.isActiveAndEnabled)
                continue;

            if (activeSceneCanvas != null)
            {
                Debug.LogError("Multiple active CCTVMonitorCanvas scene instances were found. Assign the intended scene instance to CCTVMonitor.", this);
                return null;
            }

            activeSceneCanvas = sceneCanvas;
        }
        if (activeSceneCanvas != null) return activeSceneCanvas;

        CCTVMonitorCanvas inactiveSceneCanvas = null;
        foreach (CCTVMonitorCanvas sceneCanvas in sceneCanvases)
        {
            if (sceneCanvas == null || !sceneCanvas.gameObject.scene.IsValid()) continue;
            if (inactiveSceneCanvas != null)
            {
                Debug.LogError("Multiple CCTVMonitorCanvas scene instances were found. Assign the intended scene instance to CCTVMonitor.", this);
                return null;
            }

            inactiveSceneCanvas = sceneCanvas;
        }

        return inactiveSceneCanvas;
    }

    private void BindCameraFeeds(CCTVMonitorCanvas canvas)
    {
        int count = cameras.Length;
        feeds = new Feed[count];
        for (int i = 0; i < count; i++)
        {
            var camera = cameras[i];
            if (!camera) continue;

            var feed = feeds[i] = new Feed
            {
                Camera = camera,
                Screen = i < (screens?.Length ?? 0) ? screens[i] : null,
                Texture = i < (canvas.cameraFeedTextures?.Length ?? 0) ? canvas.cameraFeedTextures[i] : null
            };
            if (feed.Screen) feed.ScreenSurface = feed.Screen.GetComponent<MeshRenderer>();
            BindTexture(feed, i);
        }

    }

    internal void BindFeedInput(RawImage view, Camera camera)
    {
        view.raycastTarget = true;
        if (!view.TryGetComponent(out CCTVFeedInput input))
            input = view.gameObject.AddComponent<CCTVFeedInput>();
        input.Initialize(this, camera);
    }

    private void BindTexture(Feed feed, int index)
    {
        if (!feed.Texture)
        {
            int height = Mathf.RoundToInt(renderTextureSize * 9f / 16f);
            feed.Texture = new RenderTexture(renderTextureSize, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "CCTV_RenderTexture_" + (index + 1)
            };
            feed.OwnsTexture = true;
        }
        if (!feed.Texture.IsCreated() && !feed.Texture.Create())
            Debug.LogError($"Could not create render texture for CCTV camera {index + 1}.", this);
        feed.Camera.targetTexture = feed.Texture;
        if (feed.Screen) feed.Screen.SetFeed(feed.Texture);
    }

    // Keep the four shared wall textures intact. Only the selected camera borrows this target.
    private void SetFullscreenFeed(Feed next)
    {
        if (next == fullscreenFeed && (next == null || (fullscreenTexture && fullscreenTexture.IsCreated())))
            return;

        if (fullscreenFeed != null)
        {
            var previous = fullscreenFeed;
            fullscreenFeed = null;
            if (previous.Camera && previous.Camera.targetTexture == fullscreenTexture)
                previous.Camera.targetTexture = previous.Texture;
            if (monitorCanvas && monitorCanvas.fullscreenCCTVMainView &&
                monitorCanvas.fullscreenCCTVMainView.texture == fullscreenTexture)
                monitorCanvas.fullscreenCCTVMainView.texture = previous.Texture;
            previous.Rate = 0;
        }

        if (next == null)
        {
            if (fullscreenTexture) fullscreenTexture.Release();
            return;
        }

        if (!fullscreenTexture)
            fullscreenTexture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32)
            {
                name = "CCTV Full HD",
                filterMode = FilterMode.Bilinear,
                useDynamicScale = false
            };
        if (!fullscreenTexture.IsCreated() && !fullscreenTexture.Create()) return;
        fullscreenFeed = next;
        next.Rate = 0;
    }

    private void OnDisable() => SetFullscreenFeed(null);

    private void LateUpdate()
    {
        if (panelLayouts) panelLayouts.UpdateOperator(operatorCanvas);
        double now = Time.unscaledTimeAsDouble;
        bool showingConsole = panelLayouts && panelLayouts.isActiveAndEnabled;
        int enlarged = showingConsole && monitorCanvas && monitorCanvas.fullscreenCCTVPanel.activeInHierarchy &&
                       monitorCanvas.fullscreenCCTVMainView.isActiveAndEnabled
            ? panelLayouts.ActiveCameraIndex : -1;
        SetFullscreenFeed(enlarged >= 0 && enlarged < feeds.Length && CanMonitor(enlarged)
            ? feeds[enlarged] : null);
        // A wall monitor can be hidden by a full-screen view, or outside the player's
        // frustum. Renderer.isVisible also counts Scene View and the CCTV feeds themselves.
        bool covered = roomCamera && ((uiManager && uiManager.IsDroneActive) || enlarged >= 0 ||
                                      (showingConsole && panelLayouts.IsShowingMap));
        bool testFrustum = !covered && roomCamera && roomCamera.isActiveAndEnabled;
        if (testFrustum) GeometryUtility.CalculateFrustumPlanes(roomCamera, roomFrustum);
        for (int i = 0; i < feeds.Length; i++)
        {
            var feed = feeds[i];
            if (feed == null || !feed.Camera) continue;

            bool selected = i == enlarged;
            bool onWall = !covered && feed.Screen && feed.Screen.isActiveAndEnabled &&
                          (!testFrustum || !feed.ScreenSurface ||
                           GeometryUtility.TestPlanesAABB(roomFrustum, feed.ScreenSurface.bounds));
            bool needed = selected || recordingFeeds.Contains(feed.Camera)
                          || onWall
                          || (uiManager && uiManager.UsesDroneFeed(feed.Texture));
            int fps = !needed ? 0 : selected
                ? fullscreenFps : now < feed.ControlUntil ? controlFps : dashboardFps;
            if (!feed.ShouldRender(now, fps, (double)i / feeds.Length))
            {
                // Only resume cameras we suspended. A disabled source must remain offline.
                if (feed.Camera.enabled)
                {
                    feed.Camera.enabled = false;
                    feed.Suspended = true;
                }
                // The project's four shared .renderTexture assets belong to their callers.
                if (!needed && roomCamera && feed.OwnsTexture && feed.Texture && feed.Texture.IsCreated())
                    feed.Texture.Release();
                continue;
            }

            if (feed.Suspended)
            {
                feed.Camera.enabled = true;
                feed.Suspended = false;
            }

            // Render textures can lose their backing store when the display changes.
            if (feed == fullscreenFeed)
            {
                if (feed.Camera.targetTexture != fullscreenTexture)
                    feed.Camera.targetTexture = fullscreenTexture;
                panelLayouts.SetFullscreenTexture(fullscreenTexture);
                continue;
            }
            if (!feed.Texture || !feed.Texture.IsCreated() || feed.Camera.targetTexture != feed.Texture)
                BindTexture(feed, i);
            if (i == enlarged) panelLayouts.SetFullscreenTexture(feed.Texture);
        }
    }

    public void OpenPanelFullscreen(CCTVPanel panel, CCTVPanel.PanelType type, Camera camera,
        GameObject assignedFullscreenPanel = null)
    {
        if (!panel || !panelLayouts) return;
        if (type == CCTVPanel.PanelType.Map)
        {
            if (IsMapShowing()) HandleCancel();
            else ShowMap(true, assignedFullscreenPanel);
        }
        else if (IsMapShowing()) return;
        else if (type == CCTVPanel.PanelType.CCTV)
            ToggleFullscreen(camera, assignedFullscreenPanel);
    }

    public bool IsMapShowing() => panelLayouts && panelLayouts.IsShowingMap;
    public void ToggleMap() => ShowMap(!IsMapShowing());
    public void ShowMap(bool show) => ShowMap(show, null);

    private void ShowMap(bool show, GameObject assignedFullscreenPanel)
    {
        if (!panelLayouts || show == IsMapShowing()) return;
        if (!show)
        {
            fullscreenMapView.SetInteractionEnabled(false);
            panelLayouts.CloseMap();
            return;
        }
        panelLayouts.OpenMap();
        fullscreenMapView.BeginInteraction(lockPointer: true);
    }

    public void HandleCancel()
    {
        if (!panelLayouts || !panelLayouts.IsFullscreenOpen) return;
        bool resetMap = IsMapShowing();
        ExitFullscreen();
        // C preserves the current zoom, while Cancel returns to the initial view.
        if (resetMap) fullscreenMapView.ResetView();
    }

    public void ToggleFullscreen(Camera camera) => ToggleFullscreen(camera, null);

    private void ToggleFullscreen(Camera camera, GameObject assignedFullscreenPanel)
    {
        if (!panelLayouts || IsMapShowing() || !camera) return;
        int index = Array.IndexOf(cameras, camera);
        if (index < 0) return;
        if (panelLayouts.ActiveCameraIndex == index)
            ExitFullscreen();
        else
            panelLayouts.OpenCCTV(index);
    }

    public void ExitFullscreen()
    {
        if (!panelLayouts) return;
        if (IsMapShowing()) fullscreenMapView.SetInteractionEnabled(false);
        panelLayouts.CloseFullscreen();
    }

    private static float LensSize(Camera camera) => camera.orthographic
        ? camera.orthographicSize : Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);

    public float GetZoom(Camera camera) => baseLens.TryGetValue(camera, out float size)
        ? size / Mathf.Max(.0001f, LensSize(camera)) : 1f;

    public void ZoomCamera(Camera camera, float scroll)
    {
        if (!camera || scroll == 0 || !baseLens.TryGetValue(camera, out float size)) return;
        MarkControlled(camera);
        float zoom = Mathf.Clamp(GetZoom(camera) + Mathf.Sign(scroll) * .25f, 1f, 4f);
        if (camera.orthographic) camera.orthographicSize = size / zoom;
        else camera.fieldOfView = 2f * Mathf.Atan(size / zoom) * Mathf.Rad2Deg;
    }

    private void MarkControlled(Camera camera)
    {
        foreach (var feed in feeds)
            if (feed != null && feed.Camera == camera)
                feed.ControlUntil = Time.unscaledTimeAsDouble + controlHoldSeconds;
    }

    public void RotateCamera(Camera camera, Vector2 pointerDelta)
    {
        if (camera == null || !startingRotations.TryGetValue(camera, out Quaternion startRotation)) return;
        MarkControlled(camera);

        Vector2 offset = rotationOffsets[camera];
        offset.x = Mathf.Clamp(offset.x + pointerDelta.x * rotationSensitivity, -horizontalRotationLimit, horizontalRotationLimit);
        offset.y = Mathf.Clamp(offset.y - pointerDelta.y * rotationSensitivity, -verticalRotationLimit, verticalRotationLimit);
        rotationOffsets[camera] = offset;
        camera.transform.localRotation = startRotation * Quaternion.Euler(offset.y, offset.x, 0f);
    }

    private void OnDestroy()
    {
        SetFullscreenFeed(null);
        if (fullscreenTexture) Destroy(fullscreenTexture);
        foreach (var feed in feeds)
        {
            if (feed == null) continue;
            if (feed.Camera)
            {
                if (feed.Suspended) feed.Camera.enabled = true;
                if (feed.Camera.targetTexture == feed.Texture) feed.Camera.targetTexture = null;
            }
            if (feed.Screen) feed.Screen.SetFeed(null);
            if (!feed.OwnsTexture || !feed.Texture) continue;
            feed.Texture.Release();
            Destroy(feed.Texture);
        }
    }
}
