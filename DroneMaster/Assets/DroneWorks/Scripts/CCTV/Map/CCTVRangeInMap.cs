using UnityEngine;
using UnityEngine.Serialization;

/// <summary>Combines the four baked line-of-sight channels with current camera frusta.</summary>
public class CCTVRangeInMap : MonoBehaviour
{
    [Header("Sources")]
    public Camera[] cameras;
    public MapView[] mapViews;
    [Min(1f)] public float rangeMeters = 1000f;

    [Header("Map Coverage")]
    [SerializeField, Range(0f, 3f), Tooltip("선택한 CCTV의 지도 색상 알파 배율입니다. 1은 원래 농도입니다.")]
    private float activeCameraOpacityMultiplier = 1.6f;
    [SerializeField, Range(0f, 1f), Tooltip("CCTV 사용 중 나머지 카메라의 지도 색상 알파 배율입니다.")]
    private float otherCameraOpacityMultiplier = .25f;

    [FormerlySerializedAs("cameraColors")]
    [Tooltip("CCTV 01~04 순서. 실제 감시 영역과 카메라 화면 테두리 색상입니다.")]
    [SerializeField] private Color[] cameraShowColors =
    {
        new(.16f, 1f, .55f, .35f), new(.16f, .65f, 1f, .35f),
        new(1f, .66f, .12f, .35f), new(.85f, .38f, 1f, .35f)
    };
    [SerializeField, Tooltip("CCTV 01~04 순서. 수평 화각 안에서 가려지거나 화면 밖인 지형의 색상입니다. 알파 0은 방향 표시를 끕니다.")]
    private Color[] cameraNoShowColors =
    {
        new(.16f, 1f, .55f, .10f), new(.16f, .65f, 1f, .10f),
        new(1f, .66f, .12f, .10f), new(.85f, .38f, 1f, .10f)
    };

    [SerializeField, Range(0, 1), Tooltip("미감시 영역의 검정색 불투명도. 0은 원래 지도, 1은 완전한 검정입니다.")]
    private float unseenAlpha = .85f;

    [SerializeField] private CCTVMonitor monitor;
    private Terrain mapTerrain;
    private readonly Matrix4x4[] projections = new Matrix4x4[4];
    private readonly Vector4[] origins = new Vector4[4];
    private readonly Vector4[] directions = new Vector4[4];
    private readonly Vector4[] show = new Vector4[4];
    private readonly Vector4[] noShow = new Vector4[4];
    private readonly Vector4[] validEyes = new Vector4[4];
    private int revision;
    private struct ViewState
    {
        public Material material;
        public Texture visibility;
        public Vector4 bounds;
        public Vector2 origin;
        public float alpha;
        public int revision, mask;
    }
    private ViewState[] views;

    private static readonly int EnabledId = Shader.PropertyToID("_CoverageEnabled");
    private static readonly int VisibilityId = Shader.PropertyToID("_VisibilityMap");
    private static readonly int BoundsId = Shader.PropertyToID("_CoverageBoundsXZ");
    private static readonly int OriginId = Shader.PropertyToID("_CoverageOrigin");
    private static readonly int VPId = Shader.PropertyToID("_CoverageVP");
    private static readonly int EyesId = Shader.PropertyToID("_CoverageEyes");
    private static readonly int DirectionId = Shader.PropertyToID("_CoverageDirections");
    private static readonly int ShowId = Shader.PropertyToID("_CameraShowColors");
    private static readonly int NoShowId = Shader.PropertyToID("_CameraNoShowColors");
    private static readonly int AlphaId = Shader.PropertyToID("_UnseenAlpha");
    private bool warned;

    public Color GetCameraColor(int index) =>
        index >= 0 && index < cameraShowColors.Length ? cameraShowColors[index] : Color.white;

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
        revision++;
        if (mapViews == null) return;
        foreach (var map in mapViews)
            if (map && map.DisplayMaterial) map.DisplayMaterial.SetFloat(EnabledId, 0);
    }

    // Calculate each camera once, even when both maps are visible during the transition.
    private void RefreshCameras()
    {
        int selected = monitor ? monitor.MapCameraIndex : -1;
        bool changed = false;
        for (int i = 0; i < 4; i++)
        {
            Camera cam = i < cameras.Length ? cameras[i] : null;
            if (!cam || !(monitor ? monitor.CanMonitor(i) : cam.isActiveAndEnabled))
            {
                changed |= origins[i].w != 0;
                origins[i] = Vector4.zero;
                continue;
            }
            var pose = cam.transform;
            var eye = pose.position;
            var origin = new Vector4(eye.x, eye.y, eye.z, rangeMeters * rangeMeters);
            var projection = cam.projectionMatrix;
            var vp = projection * cam.worldToCameraMatrix;
            Vector4 visible = GetCameraColor(i);
            Vector4 hidden = i < cameraNoShowColors.Length ? cameraNoShowColors[i] : Color.clear;
            if (selected >= 0)
            {
                float opacity = selected == i ? activeCameraOpacityMultiplier : otherCameraOpacityMultiplier;
                visible.w = Mathf.Clamp01(visible.w * opacity);
                hidden.w = Mathf.Clamp01(hidden.w * opacity);
            }
            if (origins[i].Equals(origin) && projections[i].Equals(vp) &&
                show[i].Equals(visible) && noShow[i].Equals(hidden)) continue;

            changed = true;
            origins[i] = origin;
            projections[i] = vp;
            show[i] = visible;
            noShow[i] = hidden;
            var forward = pose.forward;
            Vector2 heading = new Vector2(forward.x, forward.z).normalized;
            // Compare squared dot products in the shader. m00 = cot(horizontal FOV / 2).
            float k = projection.m00 * projection.m00;
            directions[i] = new Vector4(heading.x, heading.y, k / (1f + k), 0);
        }
        if (changed) revision++;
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
        if (views == null || views.Length != mapViews.Length) views = new ViewState[mapViews.Length];
        bool refreshed = false;
        for (int j = 0; j < mapViews.Length; j++)
        {
            var map = mapViews[j];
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
                if (views[j].material) material.SetFloat(EnabledId, 0);
                views[j] = default;
                WarnBake();
                continue;
            }

            if (!refreshed)
            {
                RefreshCameras();
                refreshed = true;
            }

            int mask = 0;
            for (int i = 0; i < 4; i++)
            {
                var eye = origins[i];
                if (eye.w <= 0) continue;
                if (i >= info.visibilityOrigins.Length ||
                    ((Vector3)eye - info.visibilityOrigins[i]).sqrMagnitude > .0001f)
                {
                    WarnBake();
                    continue;
                }
                mask |= 1 << i;
            }

            ref var state = ref views[j];
            if (state.material == material && state.revision == revision && state.mask == mask &&
                state.visibility == info.visibilityMap && state.bounds.Equals(bounds) &&
                state.origin.Equals(info.originXZ) && state.alpha == unseenAlpha) continue;

            state = new ViewState { material = material, revision = revision, mask = mask,
                visibility = info.visibilityMap, bounds = bounds, origin = info.originXZ, alpha = unseenAlpha };
            for (int i = 0; i < 4; i++)
                validEyes[i] = (mask & (1 << i)) != 0 ? origins[i] : Vector4.zero;

            material.SetTexture(VisibilityId, info.visibilityMap);
            material.SetVector(BoundsId, bounds);
            material.SetVector(OriginId, new Vector4(info.originXZ.x, info.originXZ.y, 0, 0));
            material.SetMatrixArray(VPId, projections);
            material.SetVectorArray(EyesId, validEyes);
            material.SetVectorArray(DirectionId, directions);
            material.SetVectorArray(ShowId, show);
            material.SetVectorArray(NoShowId, noShow);
            material.SetFloat(AlphaId, unseenAlpha);
            material.SetFloat(EnabledId, 1);
        }
    }

    private void WarnBake()
    {
        if (warned) return;
        warned = true;
        Debug.LogWarning("[CCTV] 가시성 데이터가 없거나 카메라 설치 위치가 달라졌습니다. Bake Map을 다시 실행하세요.", this);
    }
}
