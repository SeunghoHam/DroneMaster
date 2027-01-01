using UnityEngine;
using UnityEngine.UI;

namespace DroneMaster.Station
{
    /// <summary>Driven by the tablet state machine, on the existing canvas and unscaled clock.</summary>
    internal sealed class StationOpening
    {
        private const float GlowStart = .70f, SplitStart = .80f, Duration = 1.20f;
        private readonly RectTransform cover;
        private readonly Panel upper, lower;
        private double started;

        // ds_opening_motion.json, normalized coordinates measured from the top left.
        private readonly Vector2[] seam =
        {
            new(0.000000000f, 0.987035069f),
            new(0.056818182f, 0.926036132f),
            new(0.114832536f, 0.866312434f),
            new(0.133971292f, 0.846439957f),
            new(0.191387560f, 0.785547290f),
            new(0.229665072f, 0.745802338f),
            new(0.267942584f, 0.706695005f),
            new(0.306220096f, 0.667587673f),
            new(0.344497608f, 0.628161530f),
            new(0.382775120f, 0.589691817f),
            new(0.403110048f, 0.569075452f),
            new(0.418660287f, 0.553560043f),
            new(0.478468900f, 0.498618491f),
            new(0.526315789f, 0.462167906f),
            new(0.574760766f, 0.420935175f),
            new(0.612440191f, 0.385122210f),
            new(0.650717703f, 0.348777896f),
            new(0.688995215f, 0.310308183f),
            new(0.727272727f, 0.272263549f),
            new(0.765550239f, 0.233900106f),
            new(0.803827751f, 0.195536663f),
            new(0.880382775f, 0.119234857f),
            new(0.937799043f, 0.062380446f),
            new(1.000000000f, -0.000637620f)
        };

        internal bool Active => cover.gameObject.activeSelf;

        internal StationOpening(Transform parent)
        {
            cover = Stretch(parent, "Station opening");
            cover.gameObject.SetActive(false);
            // Block pointer events on the selector that is already live underneath.
            var blocker = cover.gameObject.AddComponent<Image>();
            blocker.color = Color.clear;
            blocker.raycastTarget = true;

            // The title and the mark are part of this single source image. Its two halves
            // share the same UVs along the entire seam, including the bend through the logo.
            var source = Resources.Load<Texture2D>("FieldStation/ds_opening_original");
            if (!source) Debug.LogError("Missing DroneStation opening image");
            upper = CreatePanel("Upper left", source, 1f);
            lower = CreatePanel("Lower right", source, -1f);
        }

        private static RectTransform Stretch(Transform parent, string name)
        {
            var obj = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)obj.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private Panel CreatePanel(string name, Texture2D source, float side)
        {
            var rt = Stretch(cover, name);
            var panel = rt.gameObject.AddComponent<Panel>();
            panel.texture = source;
            panel.raycastTarget = false;
            panel.points = seam;
            panel.side = side;
            panel.edge = Stretch(rt, "Seam light").gameObject.AddComponent<Edge>();
            panel.edge.raycastTarget = false;
            panel.edge.points = seam;
            panel.edge.side = side;
            return panel;
        }

        internal void Play()
        {
            started = Time.unscaledTimeAsDouble;
            cover.SetAsLastSibling();
            SetPose(0f);
            cover.gameObject.SetActive(true);
        }

        internal void Cancel()
        {
            cover.gameObject.SetActive(false);
            SetPose(0f);
            started = 0;
        }

        internal void Tick()
        {
            if (!Active) return;
            float elapsed = (float)(Time.unscaledTimeAsDouble - started);
            if (elapsed >= Duration) Cancel();
            else if (elapsed > GlowStart) SetPose(elapsed);
        }

        private void SetPose(float elapsed)
        {
            float p = Mathf.InverseLerp(SplitStart, Duration, elapsed);
            float eased = p * p * (3f - 2f * p);
            float glow = Mathf.InverseLerp(GlowStart, SplitStart, elapsed) * (1f - p * p);
            var size = cover.rect.size;
            var delta = new Vector2(.252392344f * size.x, -.798087141f * size.y) * eased;
            upper.rectTransform.anchoredPosition = -delta;
            lower.rectTransform.anchoredPosition = delta;
            upper.edge.color = lower.edge.color = new Color(.56f, 1f, .86f, glow);
        }

        // Keep the logo at its intended aspect ratio. On wider/taller canvases only the
        // margins sample the texture's clamped outermost pixels.
        private static Rect Art(Rect canvas)
        {
            float width = Mathf.Min(canvas.width, canvas.height * (1920f / 1080f));
            var size = new Vector2(width, width * (1080f / 1920f));
            return new Rect(canvas.center - size * .5f, size);
        }

        private static Vector2 Boundary(Vector2[] points, int i, Rect art, Rect bounds)
        {
            var uv = points[Mathf.Clamp(i, 0, points.Length - 1)];
            float x = i < 0 ? bounds.xMin : i >= points.Length ? bounds.xMax : art.xMin + art.width * uv.x;
            return new Vector2(x, art.yMax - art.height * Mathf.Clamp01(uv.y));
        }

        private static void Strip(VertexHelper mesh)
        {
            int v = mesh.currentVertCount - 4;
            mesh.AddTriangle(v, v + 1, v + 2);
            mesh.AddTriangle(v + 2, v + 1, v + 3);
        }

        private sealed class Panel : RawImage
        {
            internal Vector2[] points;
            internal float side;
            internal Edge edge;

            protected override void OnPopulateMesh(VertexHelper mesh)
            {
                mesh.Clear();
                Rect bounds = rectTransform.rect;
                Rect art = Art(bounds);
                if (art.width <= 0 || points == null) return;
                float outer = side > 0f ? bounds.yMax : bounds.yMin;
                for (int i = -1; i <= points.Length; i++)
                {
                    Vector2 line = Boundary(points, i, art, bounds);
                    float u = (line.x - art.xMin) / art.width;
                    mesh.AddVert(line, color, new Vector2(u, (line.y - art.yMin) / art.height));
                    mesh.AddVert(new Vector2(line.x, outer), color, new Vector2(u, (outer - art.yMin) / art.height));
                    if (i >= 0) Strip(mesh);
                }
            }
        }

        private sealed class Edge : MaskableGraphic
        {
            internal Vector2[] points;
            internal float side;

            protected override void OnPopulateMesh(VertexHelper mesh)
            {
                mesh.Clear();
                Rect bounds = rectTransform.rect;
                Rect art = Art(bounds);
                if (art.width <= 0 || color.a <= 0 || points == null) return;
                Band(mesh, art, bounds, 0f, 1f, 1f, .96f);
                Band(mesh, art, bounds, 1f, 4f, .96f, .36f);
                Band(mesh, art, bounds, 4f, 16f, .36f, 0f);
            }

            private void Band(VertexHelper mesh, Rect art, Rect bounds, float from, float to, float start, float end)
            {
                Color a = color, b = color;
                a.a *= start;
                b.a *= end;
                for (int i = -1; i <= points.Length; i++)
                {
                    Vector2 line = Boundary(points, i, art, bounds);
                    mesh.AddVert(new Vector2(line.x, line.y + side * from), a, Vector2.zero);
                    mesh.AddVert(new Vector2(line.x, line.y + side * to), b, Vector2.zero);
                    if (i >= 0) Strip(mesh);
                }
            }
        }
    }
}
