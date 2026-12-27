using UnityEngine;

/// <summary>Combines the four baked line-of-sight channels with current camera frusta.</summary>
public class CCTVRangeInMap : MonoBehaviour
{
    [Header("Sources")]
    public Camera[] cameras;
    public MapView[] mapViews;
    [Min(1f)] public float rangeMeters = 1000f;

    [Header("Map Coverage")]
    [Tooltip("Element 0~3 = CCTV 01~04. 지도와 CameraView 테두리가 같은 RGBA 색상을 사용합니다.")]
    [SerializeField] private Color[] cameraColors =
    {
        new(.16f, 1f, .55f, .35f), new(.16f, .65f, 1f, .35f),
        new(1f, .66f, .12f, .35f), new(.85f, .38f, 1f, .35f)
    };
    [SerializeField, Range(0, 1), Tooltip("미감시 영역의 검정색 불투명도. 0은 원래 지도, 1은 완전한 검정입니다.")]
    private float unseenAlpha = .85f;

    [SerializeField] private CCTVMonitor monitor;
    private Terrain mapTerrain;
    private readonly Matrix4x4[] projections = new Matrix4x4[4];
    private readonly Vector4[] origins = new Vector4[4];
    private readonly Vector4[] colors = new Vector4[4];
    private bool warned;

    public Color GetCameraColor(int index) =>
        index >= 0 && index < cameraColors.Length ? cameraColors[index] : Color.white;

    public void Initialize(Camera[] sourceCameras, MapView[] sourceMaps, CCTVMonitor owner = null)
    {
        cameras = sourceCameras;
        mapViews = sourceMaps;
        monitor = owner;
        mapTerrain = null;
        var scene = owner ? owner.gameObject.scene : gameObject.scene;
        foreach (var terrain in Terrain.activeTerrains)
        {
            if (terrain.gameObject.scene != scene || !terrain.terrainData) continue;
            mapTerrain = terrain;
            break;
        }
    }

    public void Initialize(Camera[] sourceCameras) =>
        Initialize(sourceCameras, GetComponentsInChildren<MapView>(true));

    private void OnDisable()
    {
        if (mapViews == null) return;
        foreach (var map in mapViews)
            if (map && map.DisplayMaterial) map.DisplayMaterial.SetFloat("_CoverageEnabled", 0);
    }

    private void LateUpdate()
    {
        if (mapViews == null || cameras == null) return;
        bool hasTerrain = mapTerrain && mapTerrain.isActiveAndEnabled && mapTerrain.terrainData;
        Vector4 bounds = default;
        if (hasTerrain)
        {
            Vector3 origin = mapTerrain.GetPosition();
            Vector3 end = origin + mapTerrain.terrainData.size;
            bounds = new Vector4(origin.x, origin.z, end.x, end.z);
        }
        foreach (var map in mapViews)
        {
            if (!map || !map.isActiveAndEnabled || !map.DisplayMaterial || !map.Info) continue;
            var material = map.DisplayMaterial;
            var info = map.Info;
            // Mesh-based scenes use the baked map footprint instead of Terrain bounds.
            if (!hasTerrain)
            {
                var min = info.originXZ;
                bounds = new Vector4(min.x, min.y, min.x + info.mapSize, min.y + info.mapSize);
            }
            if (!info.visibilityMap || info.visibilityOrigins == null || info.visibilityOrigins.Length == 0)
            {
                material.SetFloat("_CoverageEnabled", 0);
                WarnBake();
                continue;
            }

            for (int i = 0; i < 4; i++)
            {
                origins[i] = Vector4.zero;
                if (i >= cameras.Length || !cameras[i]) continue;
                var camera = cameras[i];
                if (monitor ? !monitor.CanMonitor(i) : !camera.isActiveAndEnabled) continue;
                Vector3 eye = camera.transform.position;
                if (i >= info.visibilityOrigins.Length ||
                    (eye - info.visibilityOrigins[i]).sqrMagnitude > .0001f)
                {
                    WarnBake();
                    continue;
                }

                // CPU projection uses symmetric clip bounds on all three axes.
                projections[i] = camera.projectionMatrix * camera.worldToCameraMatrix;
                origins[i] = new Vector4(eye.x, eye.y, eye.z, rangeMeters * rangeMeters);
                colors[i] = GetCameraColor(i);
            }

            material.SetTexture("_VisibilityMap", info.visibilityMap);
            material.SetVector("_CoverageBoundsXZ", bounds);
            material.SetVector("_CoverageOrigin", new Vector4(info.originXZ.x, info.originXZ.y, 0, 0));
            material.SetMatrixArray("_CoverageVP", projections);
            material.SetVectorArray("_CoverageEyes", origins);
            material.SetVectorArray("_CoverageColors", colors);
            material.SetFloat("_UnseenAlpha", unseenAlpha);
            material.SetFloat("_CoverageEnabled", 1);
        }
    }

    private void WarnBake()
    {
        if (warned) return;
        warned = true;
        Debug.LogWarning("[CCTV] 가시성 데이터가 없거나 카메라 설치 위치가 달라졌습니다. Bake Map을 다시 실행하세요.", this);
    }
}
