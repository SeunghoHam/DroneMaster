using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DroneMaster.Station
{
    internal sealed class DroneTabletView : IDisposable
    {
        private static readonly Color32 Navy = new(6, 18, 30, 255);
        private static readonly Color32 Mint = new(75, 255, 181, 255);
        private readonly TMP_FontAsset font;
        private readonly RectTransform prompt;
        private readonly TMP_Text promptLabel;

        internal TMP_FontAsset Font => font;
        internal Canvas Tablet { get; }

        internal DroneTabletView(Canvas canvas, Transform table)
        {
            // The station's static atlas doesn't contain all Korean inventory labels.
            font = TMP_FontAsset.CreateFontAsset(Resources.Load<Font>("Font/Paperlogy-7Bold"));
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvas.gameObject.AddComponent<GraphicRaycaster>();

            var root = canvas.transform;
            var content = Stretch(Node(root, "Personal Tablet"));
            Tablet = content.gameObject.AddComponent<Canvas>();
            Tablet.gameObject.SetActive(false);
            prompt = Box(root, "Fabrication prompt", 0, 0, 336, 74, Navy);
            Anchor(prompt, .5f, .19f);
            var key = Box(prompt, "Key", -122, 0, 48, 44, Mint);
            Text(key, "E", 0, 0, 48, 44, 26, Navy);
            promptLabel = Text(prompt, "드론 제작대 사용", 29, 0, 234, 54, 26, Color.white);
            prompt.gameObject.SetActive(false);
            if (table) AddTerminal(table);
        }

        private void AddTerminal(Transform table)
        {
            var plate = Box(table, "Fabrication tablet", 0, 0, 440, 232, Navy);
            plate.localPosition = new Vector3(.765f, .95f, -.31f);
            plate.localRotation = Quaternion.Euler(90, 0, 0);
            plate.localScale = Vector3.one * .001f;
            var canvas = plate.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            Box(plate, "Edge", 0, 105, 424, 6, Mint);
            Text(plate, "DRONE   /   HQ", 0, 53, 420, 62, 34, Color.white);
            var button = Box(plate, "Fabrication", 0, -41, 384, 94, Mint);
            Text(button, "드론 제작", 0, 0, 356, 88, 48, Navy);
        }

        internal void SetPrompt(bool visible, bool research = false)
        {
            if (visible) promptLabel.text = research ? "드론 연구대 사용" : "드론 제작대 사용";
            if (prompt.gameObject.activeSelf != visible) prompt.gameObject.SetActive(visible);
        }

        private static RectTransform Node(Transform parent, string name)
        {
            var obj = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Anchor(RectTransform rect, float x, float y) =>
            rect.anchorMin = rect.anchorMax = new Vector2(x, y);

        private static RectTransform Stretch(RectTransform rect, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(l, b);
            rect.offsetMax = new Vector2(-r, -t);
            return rect;
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var rect = Node(parent, name);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private TMP_Text Text(Transform parent, string value, float x, float y, float w, float h,
            float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var rect = Node(parent, "Label");
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.raycastTarget = false;
            text.font = font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color;
            text.text = value;
            return text;
        }

        public void Dispose()
        {
            if (!font) return;
            foreach (var atlas in font.atlasTextures)
                if (atlas) Object.Destroy(atlas);
            Object.Destroy(font.material);
            Object.Destroy(font);
        }
    }
}
