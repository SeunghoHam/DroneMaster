using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class MapPalette : MaskableGraphic, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [SerializeField] MapInk ink;
    const float Strip = 22, Gap = 12;
    float hue, saturation, brightness;
    bool hueDrag;
    int? pointer;

    protected override void OnEnable()
    {
        base.OnEnable();
        pointer = null;
        if (ink) Color.RGBToHSV(ink.BrushColor, out hue, out saturation, out brightness);
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (pointer.HasValue || e.button != PointerEventData.InputButton.Left ||
            !Local(e, out var p)) return;
        hueDrag = p.y <= Strip;
        if (!hueDrag && p.y < Strip + Gap) return;
        pointer = e.pointerId;
        OnDrag(e);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (pointer == e.pointerId) pointer = null;
    }

    bool Local(PointerEventData e, out Vector2 p)
    {
        bool hit = RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rectTransform, e.position, e.pressEventCamera, out p);
        p -= rectTransform.rect.min;
        return hit;
    }

    public void OnDrag(PointerEventData e)
    {
        if (pointer != e.pointerId || !Local(e, out var p)) return;
        Rect rect = rectTransform.rect;
        float x = Mathf.Clamp01(p.x / rect.width);
        if (hueDrag) hue = x;
        else
        {
            saturation = x;
            brightness = Mathf.InverseLerp(Strip + Gap, rect.height, p.y);
        }
        ink.PickColor(Color.HSVToRGB(hue, saturation, brightness));
        SetVerticesDirty();
    }

    static void Quad(VertexHelper mesh, Rect rect, Color left, Color right)
    {
        int n = mesh.currentVertCount;
        mesh.AddVert(rect.min, left, Vector2.zero);
        mesh.AddVert(new Vector2(rect.xMin, rect.yMax), left, Vector2.zero);
        mesh.AddVert(rect.max, right, Vector2.zero);
        mesh.AddVert(new Vector2(rect.xMax, rect.yMin), right, Vector2.zero);
        mesh.AddTriangle(n, n + 1, n + 2);
        mesh.AddTriangle(n, n + 2, n + 3);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        for (int i = 0; i < 6; i++)
            Quad(mesh, new Rect(r.x + i * r.width / 6, r.y, r.width / 6, Strip),
                Color.HSVToRGB(i / 6f, 1, 1), Color.HSVToRGB((i + 1) / 6f, 1, 1));

        float x = r.x + hue * r.width;
        Quad(mesh, new Rect(x - 2, r.y, 4, Strip), Color.black, Color.black);
        Quad(mesh, new Rect(x - 1, r.y, 2, Strip), Color.white, Color.white);
        r.yMin += Strip + Gap;
        Quad(mesh, r, Color.white, Color.HSVToRGB(hue, 1, 1));
        // Fade the saturation gradient to black at the bottom.
        int n = mesh.currentVertCount;
        mesh.AddVert(r.min, Color.black, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMin, r.yMax), Color.clear, Vector2.zero);
        mesh.AddVert(r.max, Color.clear, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMax, r.yMin), Color.black, Vector2.zero);
        mesh.AddTriangle(n, n + 1, n + 2);
        mesh.AddTriangle(n, n + 2, n + 3);

        Vector2 p = Rect.NormalizedToPoint(r, new Vector2(saturation, brightness));
        Quad(mesh, new Rect(p.x - 6, p.y - 6, 12, 12), Color.black, Color.black);
        Quad(mesh, new Rect(p.x - 5, p.y - 5, 10, 10), Color.white, Color.white);
        Color c = Color.HSVToRGB(hue, saturation, brightness);
        Quad(mesh, new Rect(p.x - 4, p.y - 4, 8, 8), c, c);
    }
}
