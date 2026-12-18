using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Displays each CCTV camera's location and horizontal coverage on its map views.</summary>
public class CCTVRangeInMap : MonoBehaviour
{
    [Header("Sources - 플레이시 자동으로 카메라 및 패널 획득")]
    public Camera[] cameras;
    public MapView[] mapViews;
    public Sprite sectorSprite;

    [Header("Coverage")]
    [Min(1f)] public float rangeMeters = 1000f;
    [Range(1f, 90f)] public float minimumDisplayedFov = 10f;
    public Color sectorColor = new Color(1f, 1f, 1f, 0.65f);

    private readonly List<SectorView> sectorViews = new List<SectorView>();
    private readonly HashSet<RectTransform> preparedMapContents = new HashSet<RectTransform>();

    private sealed class SectorView
    {
        public Camera camera;
        public MapView mapView;
        public RectTransform rect;
    }

    private void Awake()
    {
        if (sectorSprite == null)
        {
            sectorSprite = Resources.Load<Sprite>("Radar_Sector90");
            if (sectorSprite == null)
            {
                Sprite[] sprites = Resources.LoadAll<Sprite>("Radar_Sector90");
                foreach (Sprite sprite in sprites)
                {
                    if (sprite == null) continue;
                    if (sprite.name == "Radar_Sector90_0")
                    {
                        sectorSprite = sprite;
                        break;
                    }
                    if (sectorSprite == null) sectorSprite = sprite;
                }
            }
        }

        if (sectorSprite == null)
            Debug.LogError("[CCTVRangeInMap] Radar_Sector90 sprite is not assigned and could not be loaded from Resources.", this);

        if (cameras == null || cameras.Length == 0)
        {
            CCTVMonitor monitor = FindAnyObjectByType<CCTVMonitor>();
            if (monitor != null) cameras = monitor.Cameras;
        }
    }

    public void Initialize(Camera[] sourceCameras)
    {
        Initialize(sourceCameras, GetComponentsInChildren<MapView>(true));
    }

    public void Initialize(Camera[] sourceCameras, MapView[] sourceMapViews)
    {
        cameras = sourceCameras;
        mapViews = sourceMapViews;
        RefreshSectorViews();
    }

    private void LateUpdate()
    {
        RefreshSectorViews();
        foreach (SectorView sector in sectorViews)
            UpdateSector(sector);
    }

    private void RefreshSectorViews()
    {
        if (cameras == null || mapViews == null || sectorSprite == null) return;

        for (int mapIndex = 0; mapIndex < mapViews.Length; mapIndex++)
        {
            MapView mapView = mapViews[mapIndex];
            if (mapView == null || mapView.ContentRect == null) continue;
            RectTransform content = mapView.ContentRect;

            if (preparedMapContents.Add(content))
                DisableLegacyCoverageImages(content);

            for (int cameraIndex = 0; cameraIndex < cameras.Length; cameraIndex++)
            {
                Camera camera = cameras[cameraIndex];
                if (camera == null || FindSector(camera, mapView) != null) continue;
                RectTransform rect = FindOrCreateSectorRect(content, $"CCTVRange_{cameraIndex}_{camera.name}");
                if (rect == null) continue;
                rect.SetParent(content, false);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                // Radar_Sector90 is centered in its texture and its wedge begins at
                // the texture midpoint. A centered RectTransform pivot keeps that
                // origin on the camera's map position.
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = Vector2.one;
                rect.localScale = Vector3.one;
                rect.gameObject.SetActive(true);

                Image image = rect.GetComponent<Image>();
                if (image == null) image = rect.gameObject.AddComponent<Image>();
                image.sprite = sectorSprite;
                image.color = sectorColor;
                image.preserveAspect = false;
                image.raycastTarget = false;
                image.enabled = true;
                rect.SetAsLastSibling();
                sectorViews.Add(new SectorView { camera = camera, mapView = mapView, rect = rect });
            }
        }
    }

    private static void DisableLegacyCoverageImages(Transform parent)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name.EndsWith("_MapCoverage", System.StringComparison.Ordinal))
            {
                Image legacyImage = child.GetComponent<Image>();
                if (legacyImage != null) legacyImage.enabled = false;
            }

            DisableLegacyCoverageImages(child);
        }
    }

    private static RectTransform FindOrCreateSectorRect(RectTransform content, string objectName)
    {
        RectTransform firstMatch = null;
        for (int i = 0; i < content.childCount; i++)
        {
            Transform child = content.GetChild(i);
            if (child.name != objectName) continue;

            RectTransform candidate = child as RectTransform;
            if (candidate == null) continue;
            if (firstMatch == null)
                firstMatch = candidate;
            else
                candidate.gameObject.SetActive(false);
        }

        if (firstMatch != null)
        {
            firstMatch.gameObject.SetActive(true);
            return firstMatch;
        }

        GameObject sectorObject = new GameObject(objectName,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        return sectorObject.GetComponent<RectTransform>();
    }

    private SectorView FindSector(Camera camera, MapView mapView)
    {
        for (int i = 0; i < sectorViews.Count; i++)
            if (sectorViews[i].camera == camera && sectorViews[i].mapView == mapView)
                return sectorViews[i];
        return null;
    }

    private void UpdateSector(SectorView sector)
    {
        if (sector.camera == null || sector.mapView == null || sector.rect == null ||
            sector.mapView.Info == null || sector.mapView.Info.mapSize <= 0f) return;

        RectTransform content = sector.mapView.ContentRect;
        if (content == null) return;

        Vector3 forward = sector.camera.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) return;
        forward.Normalize();

        float bearing = Mathf.Repeat(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, 360f);
        sector.rect.anchoredPosition = sector.mapView.WorldToContentPosition(sector.camera.transform.position);
        sector.rect.localEulerAngles = new Vector3(0f, 0f, -bearing);

        float aspect = Mathf.Max(0.01f, sector.camera.aspect);
        float horizontalFov = 2f * Mathf.Atan(Mathf.Tan(sector.camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * aspect) * Mathf.Rad2Deg;
        horizontalFov = Mathf.Clamp(horizontalFov, minimumDisplayedFov, 90f);
        float diameter = 2f * rangeMeters / sector.mapView.Info.mapSize * content.rect.width;
        sector.rect.sizeDelta = new Vector2(diameter * horizontalFov / 90f, diameter);
        Image image = sector.rect.GetComponent<Image>();
        if (image != null) image.color = sectorColor;
    }
}
