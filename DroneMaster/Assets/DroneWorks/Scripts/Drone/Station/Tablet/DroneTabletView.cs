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
        private static readonly Color32 Panel = new(13, 34, 51, 255);
        private static readonly Color32 Line = new(55, 89, 116, 255);
        private static readonly Color32 Mint = new(75, 255, 181, 255);
        private static readonly Color32 Ice = new(180, 212, 233, 255);
        private readonly TMP_FontAsset font;
        private readonly RectTransform prompt, dialog, production;
        private readonly TMP_Text status, stock;
        private Sprite drone;

        internal TMP_FontAsset Font => font;
        internal Canvas Tablet { get; }

        internal DroneTabletView(Canvas canvas, Transform table, Action build, Action back)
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
            Text(prompt, "드론 제작대 사용", 29, 0, 234, 54, 26, Color.white);
            prompt.gameObject.SetActive(false);
            if (table) AddTerminal(table);

            dialog = Stretch(Box(root, "Dialog", 0, 0, 0, 0, new Color32(0, 7, 15, 194)));
            dialog.GetComponent<Image>().raycastTarget = true;
            var layer = dialog.gameObject.AddComponent<Canvas>();
            layer.overrideSorting = true;
            layer.sortingOrder = 40;
            dialog.gameObject.AddComponent<GraphicRaycaster>();
            var panel = Box(dialog, "Console", 0, 0, 912, 688, Navy);
            Box(panel, "Top", 0, 342, 912, 4, Mint);
            Text(panel, "드론 제작", -96, 281, 620, 64, 42, Color.white, TextAlignmentOptions.Left);
            ActionButton(panel, "Close", "ESC   닫기", 321, 281, 166, 56, Panel, Ice, back);
            Box(panel, "Divider", 0, 224, 812, 2, Line);
            stock = Text(panel, "", -210, 180, 388, 50, 25, Mint, TextAlignmentOptions.Left);

            production = Node(panel, "Production");
            Text(production, "FABRICATION", 267, 180, 272, 50, 22, Ice, TextAlignmentOptions.Right);
            var blueprint = Box(production, "Blueprint", 0, 28, 808, 206, Panel);
            Box(blueprint, "Edge", -402, 0, 4, 206, Mint);
            Box(blueprint, "Line", -110, 0, 2, 126, Line);
            Text(blueprint, "기본형 드론", 150, 36, 436, 62, 36, Color.white, TextAlignmentOptions.Left);
            Text(blueprint, "제작 즉시 저장고에 보관됩니다.", 150, -30, 436, 56, 24, Ice, TextAlignmentOptions.Left);
            status = Text(production, "", 0, -126, 808, 54, 26, Mint);
            ActionButton(production, "Build drone", "드론 1대 제작", 0, -205, 808, 78, Mint, Navy, build, 30);
            Text(production, "TAB    개인 태블릿 열기", 0, -290, 808, 48, 23, Ice);

            dialog.gameObject.SetActive(false);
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
            Text(plate, "DRONE   /   HQ", 0, 53, 420, 62, 34, Ice);
            var button = Box(plate, "Fabrication", 0, -41, 384, 94, Mint);
            Text(button, "드론 제작", 0, 0, 356, 88, 48, Navy);
        }

        internal void SetProductionIcon(Sprite icon)
        {
            drone = icon;
            Icon(production, -254, 28, 212);
        }

        internal void SetPrompt(bool visible)
        {
            if (prompt.gameObject.activeSelf != visible) prompt.gameObject.SetActive(visible);
        }

        internal void ShowProduction(int count)
        {
            status.text = "";
            UpdateStock(count);
            dialog.gameObject.SetActive(true);
        }

        private void UpdateStock(int count) => stock.text = $"저장고    {count:00} 대";

        internal void ShowCompletion(int count)
        {
            UpdateStock(count);
            status.text = "제작 완료   ·   저장고에 보관했습니다.";
        }

        internal void HideDialog() => dialog.gameObject.SetActive(false);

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

        private RectTransform Icon(Transform parent, float x, float y, float w)
        {
            var rect = Box(parent, "Quadcopter", x, y, w, w * .5625f, Mint);
            rect.GetComponent<Image>().sprite = drone;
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

        private Button ActionButton(Transform parent, string name, string caption, float x, float y,
            float w, float h, Color fill, Color ink, Action click, float size = 23)
        {
            var rect = Box(parent, name, x, y, w, h, fill);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.3f, 1.55f, 1.7f);
            colors.pressedColor = new Color(.65f, .82f, .88f);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => click());
            if (caption.Length > 0) Text(rect, caption, 0, 0, w - 8, h, size, ink);
            return button;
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
