using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public sealed class MapInk : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IInitializePotentialDragHandler, IDragHandler, IPointerClickHandler
{
    enum Tool { Brush, Eraser }
    const int Resolution = 1024;

    [SerializeField] RectTransform viewport;
    [SerializeField] Button brush, eraser, clearAll;
    [SerializeField] RectTransform cursor;
    MapView map;
    [SerializeField] Color penColor = new Color(1f, .2f, .12f);
    const int MaxRadius = 64;
    [SerializeField, Range(1, MaxRadius)] int brushRadius = 3;
    [SerializeField, Range(1, MaxRadius)] int eraserRadius = 14;
    int Radius => tool == Tool.Brush ? brushRadius : eraserRadius;
    public Color BrushColor => penColor;

    public void PickColor(Color value)
    {
        penColor = value;
        Select(Tool.Brush);
    }

    RawImage layer;
    Texture2D texture;
    Tool tool;
    int? pointer;
    Vector2Int? last;
    bool dirty;
    public bool Drawing => pointer.HasValue;

    void Awake()
    {
        layer = GetComponent<RawImage>();
        map = viewport.GetComponent<MapView>();
        layer.raycastTarget = true;
        brush.onClick.AddListener(() => Select(Tool.Brush));
        eraser.onClick.AddListener(() => Select(Tool.Eraser));
        clearAll.onClick.AddListener(ClearAll);
        layer.color = Color.clear;
    }

    void OnEnable() => Select(Tool.Brush);
    void OnDisable()
    {
        pointer = null;
        if (cursor) cursor.gameObject.SetActive(false);
    }

    void Update()
    {
        var keys = Keyboard.current;
        if (keys == null) return;
        if (keys.bKey.wasPressedThisFrame) Select(Tool.Brush);
        if (keys.eKey.wasPressedThisFrame) Select(Tool.Eraser);
        if (keys.cKey.wasPressedThisFrame) ClearAll();
        int change = (keys.rightBracketKey.wasPressedThisFrame ? 1 : 0)
                   - (keys.leftBracketKey.wasPressedThisFrame ? 1 : 0);
        if (change == 0) return;
        int size = Mathf.Clamp(Radius + change, 1, MaxRadius);
        if (tool == Tool.Brush) brushRadius = size;
        else eraserRadius = size;
    }

    void ClearAll()
    {
        pointer = null;
        last = null;
        if (!texture) return;
        ClearPixels();
        layer.color = Color.clear;
    }

    void ClearPixels()
    {
        var pixels = texture.GetPixelData<Color32>(0);
        for (int i = 0; i < pixels.Length; i++) pixels[i] = default;
        dirty = true;
    }

    void Select(Tool selected)
    {
        pointer = null;
        tool = selected;
        brush.targetGraphic.color = Tint(Tool.Brush);
        eraser.targetGraphic.color = Tint(Tool.Eraser);
    }

    Color Tint(Tool t) => tool == t ? new Color(.2f, .95f, .83f) : Color.white;

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

    // Consume taps here so a pair of pen dots cannot close the fullscreen panel.
    public void OnPointerClick(PointerEventData e) { }

    public void OnPointerDown(PointerEventData e)
    {
        if (Drawing || e.button != PointerEventData.InputButton.Left ||
            Mouse.current?.rightButton.isPressed == true) return;
        pointer = e.pointerId;
        last = null;
        OnDrag(e);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (pointer != e.pointerId || e.button != PointerEventData.InputButton.Left) return;
        OnDrag(e);
        pointer = null;
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Right)
        {
            if (!Drawing) map.OnDrag(e);
            return;
        }
        if (pointer != e.pointerId || e.button != PointerEventData.InputButton.Left) return;
        if (!RectTransformUtility.RectangleContainsScreenPoint(viewport, e.position, e.pressEventCamera) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(layer.rectTransform,
                e.position, e.pressEventCamera, out var local))
        {
            last = null;
            return;
        }

        Vector2 uv = Rect.PointToNormalized(layer.rectTransform.rect, local);
        Vector2Int end = Vector2Int.RoundToInt(uv * (Resolution - 1));
        if (last == end || (!texture && tool == Tool.Eraser)) return;
        if (!texture)
        {
            texture = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp };
            ClearPixels();
        }

        Vector2Int start = last ?? end;
        int radius = Radius;
        Color32 color = tool == Tool.Brush ? penColor : Color.clear;
        var pixels = texture.GetPixelData<Color32>(0);
        // Overlapping circular stamps keep fast strokes continuous.
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2Int.Distance(start, end) / radius));
        for (int i = 1; i <= steps; i++)
        {
            Vector2Int center = Vector2Int.RoundToInt(Vector2.Lerp(start, end, (float)i / steps));
            for (int y = -radius; y <= radius; y++)
            {
                int row = center.y + y;
                if ((uint)row >= Resolution) continue;
                int span = (int)Mathf.Sqrt(radius * radius - y * y);
                int right = Mathf.Min(Resolution - 1, center.x + span);
                for (int x = Mathf.Max(0, center.x - span); x <= right; x++)
                    pixels[row * Resolution + x] = color;
            }
        }
        last = end;
        dirty = true;
    }

    void UpdateCursor()
    {
        var mouse = Mouse.current;
        var canvas = layer.canvas.rootCanvas;
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (mouse == null || mouse.rightButton.isPressed ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport,
                mouse.position.ReadValue(), camera, out var point) || !viewport.rect.Contains(point))
        {
            cursor.gameObject.SetActive(false);
            return;
        }

        // The cursor is a sibling of the zoomed map. One stamp covers 2r + 1 texels.
        float diameter = (2 * Radius + 1) * layer.rectTransform.rect.width *
                         transform.parent.localScale.x / Resolution;
        cursor.sizeDelta = Vector2.one * diameter;
        cursor.anchoredPosition = point - viewport.rect.min;
        cursor.gameObject.SetActive(true);
    }

    void LateUpdate()
    {
        UpdateCursor();
        if (!dirty) return;
        texture.Apply(false, false);
        layer.texture = texture;
        layer.color = Color.white;
        dirty = false;
    }

    void OnDestroy()
    {
        if (texture) Destroy(texture);
    }
}
