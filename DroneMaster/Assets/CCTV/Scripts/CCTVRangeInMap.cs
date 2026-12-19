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

    [Header("RadarOption")]
    [Min(1f)] public float rangeMeters = 1000f;
    [Range(1f, 90f)] public float minimumDisplayedFov = 10f;
    public Color sectorColor = new Color(1f, 1f, 1f, 0.65f);

    private readonly List<SectorView> sectorViews = new List<SectorView>();
    private readonly Dictionary<RectTransform, (int first, int end)> mapSectors = new();
    private int cameraCount;

    private sealed class SectorView
    {
        public int cameraIndex;
        public Camera camera;
        public RectTransform rect;
        public Image image;
        public (Vector3 position, Vector3 forward, float fov, float aspect) cameraState;
        public (Vector2 size, Vector2 origin, float mapSize, float range, float minimumFov,
            Color color, Sprite sprite) mapState;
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
        foreach (var sector in sectorViews)
            if (sector.rect) sector.rect.gameObject.SetActive(false);
        sectorViews.Clear();
        mapSectors.Clear();
        cameras = sourceCameras;
        cameraCount = cameras?.Length ?? 0;
        mapViews = sourceMapViews;
    }

    private void LateUpdate()
    {
        if (cameraCount != (cameras?.Length ?? 0)) Initialize(cameras, mapViews);
        if (cameraCount == 0 || mapViews == null || !sectorSprite) return;

        foreach (var map in mapViews)
        {
            // Fullscreen views get their content only on the first Start.
            if (!map || !map.isActiveAndEnabled || !map.ContentRect || !map.ContentRect.gameObject.activeInHierarchy)
                continue;
            var content = map.ContentRect;
            var info = map.Info;
            if (!info || info.mapSize <= 0f) continue;
            if (!mapSectors.TryGetValue(content, out var slots))
                mapSectors[content] = slots = BindMap(content);

            var mapState = (content.rect.size, info.originXZ, info.mapSize, rangeMeters,
                minimumDisplayedFov, sectorColor, sectorSprite);
            for (int i = slots.first; i < slots.end; i++)
            {
                var sector = sectorViews[i];
                if (!sector.image) continue;
                var camera = cameras[sector.cameraIndex];
                if (!camera)
                {
                    sector.camera = null;
                    if (sector.rect.gameObject.activeSelf) sector.rect.gameObject.SetActive(false);
                    continue;
                }

                // Coverage still represents the camera when its video is not rendering.
                var pose = camera.transform;
                var cameraState = (pose.position, pose.forward, camera.fieldOfView, camera.aspect);
                if (sector.camera == camera && sector.cameraState == cameraState && sector.mapState == mapState)
                    continue;

                sector.camera = camera;
                sector.cameraState = cameraState;
                sector.mapState = mapState;
                if (!sector.rect.gameObject.activeSelf) sector.rect.gameObject.SetActive(true);
                UpdateSector(sector, map);
            }
        }
    }

    private (int first, int end) BindMap(RectTransform content)
    {
        DisableLegacyCoverageImages(content);
        int first = sectorViews.Count;
        for (int i = 0; i < cameras.Length; i++)
        {
            var rect = content.Find($"CCTVRange_{i}") as RectTransform;
            if (!rect) continue;
            // The wedge starts at the texture midpoint, so keep its pivot at the camera.
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
            rect.SetAsLastSibling();

            if (!rect.TryGetComponent(out Image image)) image = rect.gameObject.AddComponent<Image>();
            image.preserveAspect = false;
            image.raycastTarget = false;
            image.enabled = true;
            sectorViews.Add(new SectorView { cameraIndex = i, rect = rect, image = image });
        }
        return (first, sectorViews.Count);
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

    private static void UpdateSector(SectorView sector, MapView map)
    {
        var (position, forward, fov, aspect) = sector.cameraState;
        var state = sector.mapState;
        sector.image.sprite = state.sprite;
        sector.image.color = state.color;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) return;
        float bearing = Mathf.Repeat(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, 360f);
        sector.rect.anchoredPosition = map.WorldToContentPosition(position);
        sector.rect.localEulerAngles = new Vector3(0f, 0f, -bearing);

        float horizontalFov = 2f * Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * Mathf.Max(0.01f, aspect)) * Mathf.Rad2Deg;
        horizontalFov = Mathf.Clamp(horizontalFov, state.minimumFov, 90f);
        float diameter = 2f * state.range / state.mapSize * state.size.x;
        sector.rect.sizeDelta = new Vector2(diameter * horizontalFov / 90f, diameter);
    }
}
