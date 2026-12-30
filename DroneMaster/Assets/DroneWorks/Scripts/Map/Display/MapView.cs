using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// 지도 패널에 붙이는 스크립트.
///
/// 하이어라키:
///   Canvas
///   └ MapPanel   (투명 Image(Raycast Target 켬) + RectMask2D + MapView)
///      └ Content (RawImage + MapDisplay 머티리얼, 앵커/피벗 모두 중앙, 크기 예: 1024x1024)
///         └ (마커 UI는 실행 시 자동 생성)
///
/// 필요: 씬에 EventSystem 1개.
/// </summary>
public class MapView : MonoBehaviour, IDragHandler
{
    const float MapContentDimension = 1080f;

    [SerializeField] MapInfo mapInfo; // Fallback for standalone views in scenes without a MapBaker.
    [SerializeField] UnityEngine.UI.RawImage mapImage;   // Content 오브젝트의 RawImage
    [SerializeField] RectTransform viewport;             // 비워 두면 이 오브젝트 자신
    [SerializeField] bool fitBelowHeader;
    [SerializeField, Range(0f, 0.45f), Tooltip("원본 지도 한 변에서 각 끝의 빈 여백이 차지하는 비율")]
    float mapBorderFraction;
    [Header("Zoom Limits")]
    [SerializeField, Min(0.01f), Tooltip("최소 배율. 1은 지도 전체가 들어오는 기본 크기입니다.")]
    float minZoom = 1f;
    [SerializeField, Min(0.01f), Tooltip("최대 확대 배율")]
    float maxZoom = 4f;

    class Entry
    {
        public MapMarker marker;
        public RectTransform root;
        public RectTransform[] parts; // 겹침 판정에 쓸 사각형들(아이콘, 라벨)
    }

    readonly List<Entry> entries = new List<Entry>();
    readonly List<Rect> occupied = new List<Rect>();
    static readonly Vector3[] corners = new Vector3[4];

    RectTransform content;
    Canvas rootCanvas;
    Material mapMaterial;
    float zoom = 1f;
    bool markersBuilt;
    bool interactionEnabled;
    bool lockedPan;
    Transform zoomCenter;
    bool started;

    public RectTransform ContentRect => content;
    public MapInfo Info => mapInfo;
    public Material DisplayMaterial => mapMaterial;

    void OnValidate()
    {
        minZoom = Mathf.Max(.01f, minZoom);
        maxZoom = Mathf.Max(minZoom, maxZoom);
    }

    // A fixed-center map accepts wheel input without enabling fullscreen markers or panning.
    public void SetZoomCenter(Transform center)
    {
        zoomCenter = center;
        if (content) ApplyZoom();
    }

    public void SetViewport(RectTransform newViewport)
    {
        if (newViewport == null) return;
        viewport = newViewport;
        if (content == null) return;
        ConfigureViewport();
        RefreshViewportSize();
    }

    public Vector2 WorldToContentPosition(Vector3 worldPosition)
    {
        if (content == null || mapInfo == null) return Vector2.zero;
        Vector2 uv = mapInfo.WorldToUV(worldPosition);
        return (uv - new Vector2(0.5f, 0.5f)) * content.rect.size;
    }

    public void SetInteractionEnabled(bool enabled)
    {
        if (interactionEnabled == enabled) return;
        interactionEnabled = enabled;
        if (content != null) RefreshMarkers();
    }

    public void BeginInteraction(bool lockPointer = false)
    {
        // On the first opening, Start will size the map once its content is ready.
        lockedPan = lockPointer;
        interactionEnabled = true;
        RefreshViewportSize();
    }

    void Awake()
    {
        if (viewport == null) viewport = (RectTransform)transform;
    }

    void Start()
    {
        started = true;
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            var baker = root.GetComponentInChildren<MapBaker>(true);
            if (!baker) continue;
            mapInfo = baker.SceneMap;
            if (!mapInfo)
            {
                Debug.LogWarning($"[MapView] {baker.OutputFolder}/MapInfo.asset 없음. Bake Map을 실행하세요.", this);
                if (mapImage) mapImage.enabled = false;
                return;
            }
            break;
        }
        ApplySceneMap(mapInfo);
    }

    public void ApplySceneMap(MapInfo info)
    {
        mapInfo = info;
        if (!started) return;
        if (mapInfo == null || mapImage == null)
        {
            Debug.LogError("[MapView] Map Info 에 MapInfo 에셋을, Map Image 에 Content의 RawImage를 연결하세요.", this);
            enabled = false;
            return;
        }
        if (mapInfo.heightMap == null || mapInfo.colorMap == null || mapInfo.mapSize <= 0f)
        {
            Debug.LogError("[MapView] MapInfo 에셋에 베이크된 색상/높이 텍스처와 올바른 지도 크기가 필요합니다.", this);
            enabled = false;
            return;
        }
        // RawImage falls back to UI/Default when its material slot is empty.
        var sourceMaterial = mapImage.material;
        if (sourceMaterial == null || !sourceMaterial.HasProperty("_HeightTex") ||
            !sourceMaterial.HasProperty("_MapSizeMeters"))
        {
            Debug.LogError("[MapView] RawImage에 Game/MapDisplay 쉐이더 머티리얼을 연결하세요.", mapImage);
            enabled = false;
            return;
        }
        content = mapImage.rectTransform;
        if (viewport == null) viewport = (RectTransform)transform;
        ConfigureViewport();

        // 머티리얼 인스턴스를 만들어 베이크 결과를 연결 (원본 머티리얼 보호)
        if (!mapMaterial) mapMaterial = new Material(sourceMaterial);
        mapMaterial.SetTexture("_HeightTex", mapInfo.heightMap);
        mapMaterial.SetFloat("_MapSizeMeters", mapInfo.mapSize);
        mapMaterial.SetFloat("_HeightMin", mapInfo.minHeight);
        mapMaterial.SetFloat("_HeightMax", mapInfo.maxHeight);
        mapImage.material = mapMaterial;
        mapImage.enabled = true;
        mapImage.texture = mapInfo.colorMap; // mapinfo의 colormap을 RawImage의 텍스쳐로 사용한다.
        
        foreach (var entry in entries)
            if (entry.root) Destroy(entry.root.gameObject);
        entries.Clear();
        markersBuilt = false;
        RefreshViewportSize();
    }

    void OnDestroy()
    {
        if (mapMaterial != null) Destroy(mapMaterial);
    }

    void Update()
    {
        if (content == null || viewport == null) return;
        if (fitBelowHeader && FitViewport()) ResizeContent();
        if (zoomCenter)
        {
            if (zoom < minZoom || zoom > maxZoom) ApplyZoom();
            else CenterOnTarget();
        }
        else if (!interactionEnabled) return;
        if (Mouse.current == null) return;
        if (interactionEnabled && lockedPan)
        {
            if (Mouse.current.leftButton.isPressed)
            {
                content.anchoredPosition += Mouse.current.delta.ReadValue() / (rootCanvas ? rootCanvas.scaleFactor : 1f);
                ClampPan();
            }
            float wheel = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) >= .01f)
            {
                zoom *= Mathf.Pow(1.15f, Mathf.Sign(wheel));
                ApplyZoom();
            }
            return;
        }
        float scroll = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) < 0.01f) return;

        Camera eventCamera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? rootCanvas.worldCamera
            : null;
        Vector2 pointer = Mouse.current.position.ReadValue();
        if (RectTransformUtility.RectangleContainsScreenPoint(viewport, pointer, eventCamera))
            ZoomAt(pointer, Mathf.Sign(scroll), eventCamera);
    }

    void ConfigureViewport()
    {
        // Keep the viewport at its dashboard cell size; only the map content is enlarged.
        rootCanvas = viewport.GetComponentInParent<Canvas>(true)?.rootCanvas;
        content.SetParent(viewport, false);
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
        content.pivot = new Vector2(0.5f, 0.5f);
        content.anchoredPosition = Vector2.zero;
    }

    public void RefreshViewportSize()
    {
        if (content == null || viewport == null) return;
        Canvas.ForceUpdateCanvases();
        if (fitBelowHeader) FitViewport();
        ResizeContent();
    }

    bool FitViewport()
    {
        Rect body = ((RectTransform)viewport.parent).rect;
        float side = Mathf.Clamp(Mathf.Min(body.height, body.width - viewport.anchoredPosition.x), 0f, 1044f);
        Vector2 size = Vector2.one * side;
        if (viewport.sizeDelta == size) return false;
        viewport.sizeDelta = size;
        return true;
    }

    void ResizeContent()
    {
        float mapDimension = Mathf.Min(viewport.rect.width, viewport.rect.height);
        // Keep full texture coordinates for markers, fitting only the terrain.
        float side = Mathf.Min(MapContentDimension, mapDimension);
        content.sizeDelta = Vector2.one * (side / (1f - 2f * mapBorderFraction));
        RefreshMarkerPositions();
        ApplyZoom();
    }

    public void ResetView()
    {
        zoom = 1f;
        if (content == null) return;
        content.anchoredPosition = Vector2.zero;
        ApplyZoom();
    }

    void RefreshMarkerPositions()
    {
        foreach (var entry in entries)
        {
            if (entry.marker == null || entry.root == null) continue;
            entry.root.anchoredPosition = WorldToContentPosition(entry.marker.transform.position);
        }
    }

    // ───────────────────── 마커 UI 생성 ─────────────────────
    void BuildMarkers()
    {
        // 순회하며 mapInfo.WorldTOUV(월드위치)로 지도 위 좌표를 계산하고 UI를 생성.
        foreach (var m in MapMarker.All)
        {
            if (m == null) continue;
            Vector2 uv = mapInfo.WorldToUV(m.transform.position);
            if (uv.x < 0f || uv.x > 1f || uv.y < 0f || uv.y > 1f) continue;
            // Content의 피벗이 중앙이므로 (uv - 0.5) * 크기 가 로컬 위치
            Vector2 pos = (uv - new Vector2(0.5f, 0.5f)) * content.rect.size;

            var root = new GameObject(m.displayName + "_Marker", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(content, false);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = pos;
            root.sizeDelta = m.iconSize;

            var parts = new List<RectTransform>();

            if (m.kind == MapMarker.Kind.Landmark && m.icon != null)
            {
                var iconImg = new GameObject("Icon", typeof(RectTransform), typeof(UnityEngine.UI.Image))
                    .GetComponent<UnityEngine.UI.Image>();
                iconImg.transform.SetParent(root, false);
                var ir = iconImg.rectTransform;
                ir.anchorMin = Vector2.zero; ir.anchorMax = Vector2.one;
                ir.offsetMin = ir.offsetMax = Vector2.zero;
                iconImg.sprite = m.icon;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;   // 지도 드래그/스크롤을 가로막지 않게
                parts.Add(ir);
            }

            parts.Add(CreateLabel(root, m, uv));

            entries.Add(new Entry { marker = m, root = root, parts = parts.ToArray() });
        }

        // 우선순위가 높은 마커부터 처리하도록 한 번만 정렬
        entries.Sort((a, b) => b.marker.priority.CompareTo(a.marker.priority));
        markersBuilt = true;
    }

    RectTransform CreateLabel(RectTransform parent, MapMarker m, Vector2 uv)
    {
        string text = m.displayName;
        if (m.kind == MapMarker.Kind.Landmark && m.showAltitude)
        {
            // 베이크된 높이 맵에서 그 지점의 실제 표고를 읽는다
            float alt = mapInfo.heightMap.GetPixelBilinear(uv.x, uv.y).r;
            text += "\n<size=70%>Height " + Mathf.RoundToInt(alt) + "m</size>";
        }

        var label = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.text = text;
        if (m.fontAsset != null) label.font = m.fontAsset;
        label.fontSize = m.fontSize;
        label.color = m.textColor;
        label.fontStyle = m.overrideDefaultFontStyle
            ? m.fontStyle
            : (m.kind == MapMarker.Kind.Region ? FontStyles.Bold : FontStyles.Normal);
        label.characterSpacing = m.characterSpacing;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        label.outlineWidth = m.outlineWidth;
        label.outlineColor = m.outlineColor;

        var rt = label.rectTransform;
        if (m.kind == MapMarker.Kind.Region)
        {
            label.fontSize = m.fontSize * 1.6f;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
        }
        else
        {
            // 아이콘 바로 아래에 붙인다
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -2f);
        }
        rt.sizeDelta = label.GetPreferredValues();
        return rt;
    }

    // ───────────────────── 확대 / 이동 ─────────────────────
    void ZoomAt(Vector2 screenPosition, float direction, Camera eventCamera)
    {
        if (direction == 0f) return;
        float newZoom = Mathf.Clamp(zoom * Mathf.Pow(1.15f, direction), minZoom, maxZoom);
        if (Mathf.Approximately(newZoom, zoom)) return;
        if (zoomCenter)
        {
            zoom = newZoom;
            ApplyZoom();
            return;
        }

        // Convert the pointer into viewport coordinates relative to the map's center.
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                viewport, screenPosition, eventCamera, out Vector2 pointerInViewport)) return;
        pointerInViewport -= viewport.rect.center;

        // Keep the same map coordinate under the pointer while only Content changes scale.
        Vector2 mapPointUnderPointer = (pointerInViewport - content.anchoredPosition) / zoom;
        zoom = newZoom;
        content.anchoredPosition = pointerInViewport - mapPointUnderPointer * zoom;

        ApplyZoom();
    }

    public void OnDrag(PointerEventData e)
    {
        if (lockedPan || zoomCenter || !interactionEnabled || !content || !viewport) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                viewport, e.position, e.pressEventCamera, out var current) ||
            !viewport.rect.Contains(current) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                viewport, e.position - e.delta, e.pressEventCamera, out var previous) ||
            !viewport.rect.Contains(previous)) return;

        content.anchoredPosition += current - previous;
        ClampPan();
    }

    void ApplyZoom()
    {
        zoom = Mathf.Clamp(zoom, minZoom, maxZoom);
        content.localScale = Vector3.one * zoom;
        if (zoomCenter) CenterOnTarget();
        else ClampPan();
        if (interactionEnabled) RefreshMarkers();
    }

    void CenterOnTarget()
    {
        // ClampPan would shift an off-center base away from the viewport center at low zoom.
        Vector2 offset = -WorldToContentPosition(zoomCenter.position) * zoom;
        if (content.anchoredPosition != offset) content.anchoredPosition = offset;
    }

    void RefreshMarkers()
    {
        if (!interactionEnabled)
        {
            foreach (var e in entries)
                if (e.root && e.root.gameObject.activeSelf) e.root.gameObject.SetActive(false);
            return;
        }

        // 미니맵에서는 마커를 만들지 않는다. 전체 지도에서 우선순위 순으로 겹침을 검사한다.
        if (!markersBuilt) BuildMarkers();
        occupied.Clear();
        foreach (var e in entries)
        {
            if (!e.root) continue;
            bool visible = e.marker && zoom >= e.marker.minZoom && zoom <= e.marker.maxZoom;
            if (visible)
            {
                e.root.localScale = Vector3.one / zoom;
                Rect bounds = UnionWorldRect(e.parts);
                foreach (var other in occupied)
                {
                    if (!other.Overlaps(bounds)) continue;
                    visible = false;
                    break;
                }
                if (visible) occupied.Add(bounds);
            }
            if (e.root.gameObject.activeSelf != visible) e.root.gameObject.SetActive(visible);
        }
    }

    void ClampPan()
    {
        Vector2 terrainSize = content.rect.size * (1f - 2f * mapBorderFraction);
        Vector2 maxOffset = Vector2.Max(
            (terrainSize * zoom - viewport.rect.size) * 0.5f, Vector2.zero);
        Vector2 p = content.anchoredPosition;
        content.anchoredPosition = new Vector2(
            Mathf.Clamp(p.x, -maxOffset.x, maxOffset.x),
            Mathf.Clamp(p.y, -maxOffset.y, maxOffset.y));
    }

    static Rect UnionWorldRect(RectTransform[] parts)
    {
        Rect result = default;
        for (int i = 0; i < parts.Length; i++)
        {
            parts[i].GetWorldCorners(corners);
            Rect r = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            result = i == 0 ? r : Rect.MinMaxRect(
                Mathf.Min(result.xMin, r.xMin), Mathf.Min(result.yMin, r.yMin),
                Mathf.Max(result.xMax, r.xMax), Mathf.Max(result.yMax, r.yMax));
        }
        return result;
    }
}
