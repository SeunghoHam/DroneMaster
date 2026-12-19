using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Connects CCTV feeds to prebuilt dashboard/fullscreen panels and handles mode switching.</summary>
public class CCTVMonitor : MonoBehaviour
{
    [SerializeField, Tooltip("게임 시작 시 CCTVobj를 이 Transform의 월드 위치로 이동합니다. 비워 두면 현재 위치를 유지합니다.")]
    private Transform baseCamp;
    [SerializeField] private Camera[] cameras;
    [Tooltip("Assign the CCTVMapCanvas instance from the active scene. A prefab-asset reference is detected and replaced with a scene instance at runtime.")]
    [SerializeField] private GameObject mapCanvas;
    [SerializeField, Min(128)] private int renderTextureSize = 512;
    [SerializeField, Min(0.01f)] private float rotationSensitivity = 0.15f;
    [SerializeField, Range(1f, 89f)] private float verticalRotationLimit = 80f;
    [SerializeField, Range(1f, 180f)] private float horizontalRotationLimit = 60f;

    private readonly List<RenderTexture> renderTextures = new List<RenderTexture>();
    private readonly List<bool> ownsRenderTextures = new List<bool>();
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

    private CCTVMonitorCanvas monitorCanvas;
    private RawImage[] dashboardFeedViews = new RawImage[0];
    private MapView dashboardMapView;
    private MapView fullscreenMapView;
    private CCTVPanelLayoutController panelLayouts;
    private int fullscreenFeedIndex = -1;
    private bool showingMap;
    private CCTVPanel.PanelType? fullscreenPanelType;

    public bool CanOpenMapFullscreenByDoubleClick => fullscreenFeedIndex < 0 && !HasNonMapFullscreen();
    public bool CanOpenCCTVFullscreenByDoubleClick => !showingMap;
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
        dashboardMapView = canvas.DashboardMapView;
        fullscreenMapView = canvas.FullscreenMapView;
        if (dashboardMapView == null || fullscreenMapView == null)
        {
            Debug.LogError("Assign MapView components in the dashboard and FullScreenMapPanel prefabs.", canvas);
            return;
        }
        dashboardMapView.SetInteractionEnabled(false);
        fullscreenMapView.SetInteractionEnabled(false);
        foreach (MapView mapView in canvas.GetAllMapViews())
        {
            if (mapView != null && mapView != dashboardMapView && mapView != fullscreenMapView)
                mapView.SetInteractionEnabled(false);
        }

        if (cameras == null || cameras.Length == 0)
        {
            Camera[] found = GetComponentsInChildren<Camera>(true);
            List<Camera> children = new List<Camera>();
            foreach (Camera camera in found)
                if (camera != null && camera.transform != transform) children.Add(camera);
            cameras = children.ToArray();
        }

        foreach (Camera camera in cameras)
        {
            if (camera == null) continue;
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

        panelLayouts.Initialize(this, canvas, cameras);

        CCTVRangeInMap rangeInMap = canvas.GetComponent<CCTVRangeInMap>();
        if (rangeInMap != null)
            rangeInMap.Initialize(cameras);
    }

    private void Start()
    {
        // Re-apply the runtime textures after all panel Awake/OnEnable callbacks have run.
        RefreshCameraFeedBindings();
    }

    private void LateUpdate()
    {
        // Keep the dashboard and active fullscreen view bound if a panel is re-enabled or rebuilt.
        RefreshCameraFeedBindings();
    }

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
        int expectedCount = cameras != null ? cameras.Length : 0;
        int assignedCount = Mathf.Min(expectedCount, canvas.cctvPanels != null ? canvas.cctvPanels.Length : 0);
        dashboardFeedViews = new RawImage[assignedCount];
        renderTextures.Clear();
        ownsRenderTextures.Clear();
        for (int i = 0; i < assignedCount; i++)
        {
            renderTextures.Add(null);
            ownsRenderTextures.Add(false);
        }

        for (int i = 0; i < assignedCount; i++)
        {
            Camera camera = cameras[i];
            RawImage view = canvas.GetCCTVFeedView(i);
            if (camera == null || view == null) continue;

            dashboardFeedViews[i] = view;
            RenderTexture texture = canvas.cameraFeedTextures != null && i < canvas.cameraFeedTextures.Length
                ? canvas.cameraFeedTextures[i]
                : null;
            if (texture == null)
            {
                texture = CreateRenderTexture(i);
                ownsRenderTextures[i] = true;
            }
            else if (!texture.IsCreated())
            {
                texture.Create();
            }
            renderTextures[i] = texture;

            CCTVFeedInput dragInput = view.GetComponent<CCTVFeedInput>();
            if (dragInput == null) dragInput = view.gameObject.AddComponent<CCTVFeedInput>();
            dragInput.Initialize(this, camera);
        }

        RefreshCameraFeedBindings();

        if (assignedCount != 4 || expectedCount != 4)
            Debug.LogWarning($"CCTV monitor expects 4 cameras and 4 prebuilt CCTV panels; found {expectedCount} cameras and {assignedCount} assigned panels.", this);
    }

    private RenderTexture CreateRenderTexture(int index)
    {
        int textureHeight = Mathf.RoundToInt(renderTextureSize * 9f / 16f);
        RenderTexture texture = new RenderTexture(renderTextureSize, textureHeight, 24, RenderTextureFormat.ARGB32)
        {
            name = "CCTV_RenderTexture_" + (index + 1)
        };

        if (!texture.Create())
            Debug.LogError($"Could not create render texture for CCTV camera {index + 1}.", this);

        return texture;
    }

    private void RefreshCameraFeedBindings()
    {
        if (cameras == null || monitorCanvas == null) return;

        int count = Mathf.Min(cameras.Length, dashboardFeedViews.Length);
        EnsureRenderTextureSlots(count);
        for (int i = 0; i < count; i++)
        {
            Camera camera = cameras[i];
            RawImage view = dashboardFeedViews[i];
            if (camera == null || view == null) continue;

            RenderTexture texture = i < renderTextures.Count ? renderTextures[i] : null;
            if (texture == null)
            {
                texture = CreateRenderTexture(i);
                renderTextures[i] = texture;
                ownsRenderTextures[i] = true;
            }
            else if (!texture.IsCreated())
            {
                texture.Create();
            }

            if (camera.targetTexture != texture) camera.targetTexture = texture;
            if (view.texture != texture) view.texture = texture;
            if (!view.raycastTarget) view.raycastTarget = true;
        }

        if (panelLayouts != null)
            panelLayouts.RefreshActiveCCTVFeed();
    }

    private void EnsureRenderTextureSlots(int count)
    {
        while (renderTextures.Count < count)
        {
            renderTextures.Add(null);
            ownsRenderTextures.Add(false);
        }
    }

    public void OpenPanelFullscreen(CCTVPanel panel, CCTVPanel.PanelType type, Camera camera)
    {
        OpenPanelFullscreen(panel, type, camera, null);
    }

    public void OpenPanelFullscreen(CCTVPanel panel, CCTVPanel.PanelType type, Camera camera,
        GameObject assignedFullscreenPanel)
    {
        if (panel == null || panelLayouts == null) return;

        if (type == CCTVPanel.PanelType.Map)
        {
            if (showingMap) HandleCancel();
            else ShowMap(true, assignedFullscreenPanel);
            return;
        }

        if (showingMap) return;
        if (type == CCTVPanel.PanelType.CCTV)
        {
            ToggleFullscreen(camera, assignedFullscreenPanel);
            return;
        }

        if (fullscreenPanelType == type)
        {
            ExitFullscreen();
            return;
        }

        if (panelLayouts.IsFullscreenOpen) ExitFullscreen();
        panelLayouts.OpenSingle(type, assignedFullscreenPanel);
        fullscreenPanelType = type;
        fullscreenFeedIndex = -1;
    }

    public void ToggleStance()
    {

    }
    public void ToggleMap()
    {
        ShowMap(!showingMap);
    }

    public bool IsMapShowing() => showingMap;

    public void ShowMap(bool show)
    {
        ShowMap(show, null);
    }

    private void ShowMap(bool show, GameObject assignedFullscreenPanel)
    {
        if (panelLayouts == null) return;
        if (show)
        {
            ExitFullscreen();
            showingMap = true;
            panelLayouts.OpenMap(assignedFullscreenPanel);
            if (dashboardMapView != null) dashboardMapView.SetInteractionEnabled(false);
            if (fullscreenMapView != null)
            {
                fullscreenMapView.RefreshViewportSize();
                fullscreenMapView.SetInteractionEnabled(true);
            }
            return;
        }

        showingMap = false;
        if (fullscreenMapView != null) fullscreenMapView.SetInteractionEnabled(false);
        panelLayouts.CloseFullscreen();
        if (dashboardMapView != null) dashboardMapView.SetInteractionEnabled(false);
    }

    public void HandleCancel()
    {
        if (showingMap)
        {
            if (fullscreenMapView != null) fullscreenMapView.ResetView();
            ShowMap(false);
        }
        else if (panelLayouts != null && panelLayouts.IsFullscreenOpen)
            ExitFullscreen();
    }

    public void ToggleFullscreen(Camera camera)
    {
        ToggleFullscreen(camera, null);
    }

    private void ToggleFullscreen(Camera camera, GameObject assignedFullscreenPanel)
    {
        if (showingMap || panelLayouts == null || camera == null) return;
        int index = Array.IndexOf(cameras, camera);
        if (index < 0) return;

        if (fullscreenFeedIndex == index)
        {
            ExitFullscreen();
            return;
        }

        ExitFullscreen();
        panelLayouts.OpenCCTV(index, assignedFullscreenPanel);
        fullscreenFeedIndex = index;
    }

    public void ExitFullscreen()
    {
        if (panelLayouts != null) panelLayouts.CloseFullscreen();
        showingMap = false;
        fullscreenFeedIndex = -1;
        fullscreenPanelType = null;
        if (fullscreenMapView != null) fullscreenMapView.SetInteractionEnabled(false);
        if (dashboardMapView != null) dashboardMapView.SetInteractionEnabled(false);
    }

    private bool HasNonMapFullscreen()
    {
        return fullscreenPanelType.HasValue;
    }

    private static float LensSize(Camera camera) => camera.orthographic
        ? camera.orthographicSize : Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);

    public float GetZoom(Camera camera) => baseLens.TryGetValue(camera, out float size)
        ? size / Mathf.Max(.0001f, LensSize(camera)) : 1f;

    public void ZoomCamera(Camera camera, float scroll)
    {
        if (!camera || scroll == 0 || !baseLens.TryGetValue(camera, out float size)) return;
        float zoom = Mathf.Clamp(GetZoom(camera) + Mathf.Sign(scroll) * .25f, 1f, 4f);
        if (camera.orthographic) camera.orthographicSize = size / zoom;
        else camera.fieldOfView = 2f * Mathf.Atan(size / zoom) * Mathf.Rad2Deg;
    }

    public void RotateCamera(Camera camera, Vector2 pointerDelta)
    {
        if (camera == null || !startingRotations.TryGetValue(camera, out Quaternion startRotation)) return;

        Vector2 offset = rotationOffsets[camera];
        offset.x = Mathf.Clamp(offset.x + pointerDelta.x * rotationSensitivity, -horizontalRotationLimit, horizontalRotationLimit);
        offset.y = Mathf.Clamp(offset.y - pointerDelta.y * rotationSensitivity, -verticalRotationLimit, verticalRotationLimit);
        rotationOffsets[camera] = offset;
        camera.transform.localRotation = startRotation * Quaternion.Euler(offset.y, offset.x, 0f);
    }

    private void OnDestroy()
    {
        for (int i = 0; i < renderTextures.Count; i++)
        {
            RenderTexture texture = renderTextures[i];
            if (texture == null) continue;
            if (cameras != null && i < cameras.Length && cameras[i] != null && cameras[i].targetTexture == texture)
                cameras[i].targetTexture = null;
            if (i < ownsRenderTextures.Count && ownsRenderTextures[i])
            {
                texture.Release();
                Destroy(texture);
            }
        }
    }
}
