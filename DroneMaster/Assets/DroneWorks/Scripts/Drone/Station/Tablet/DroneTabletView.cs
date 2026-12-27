using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DroneMaster.Station
{
    internal sealed class DroneTabletView : IDisposable
    {
        private const int PageSize = 4;
        private static readonly Color32 Navy = new(6, 18, 30, 255);
        private static readonly Color32 Panel = new(13, 34, 51, 255);
        private static readonly Color32 Line = new(55, 89, 116, 255);
        private static readonly Color32 Mint = new(75, 255, 181, 255);
        private static readonly Color32 Ice = new(180, 212, 233, 255);
        private readonly TMP_FontAsset font;
        private readonly IReadOnlyList<int> stored;
        private readonly Action onStore;
        private readonly Action<int> onDeploy;
        private readonly RectTransform prompt, dialog, production, inventory;
        private readonly TMP_Text status, title, stock, note, pageLabel;
        private readonly Button[] rows = new Button[PageSize];
        private readonly TMP_Text[] names = new TMP_Text[PageSize];
        private readonly Button previous, next;
        private Sprite drone;
        private RectTransform empty;
        private TMP_Text summary, addLabel, guidance;
        private int page;

        internal Canvas Tablet { get; }

        internal DroneTabletView(Canvas canvas, Transform table, IReadOnlyList<int> storage,
            Action build, Action openStorage, Action<int> deploy, Action back)
        {
            stored = storage;
            onStore = openStorage;
            onDeploy = deploy;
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
            var content = Stretch(Node(root, "Personal Tablet"), 0, 0, 0, 82);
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
            title = Text(panel, "", -96, 281, 620, 64, 42, Color.white, TextAlignmentOptions.Left);
            ActionButton(panel, "Close", "ESC   닫기", 321, 281, 166, 56, Panel, Ice, back);
            Box(panel, "Divider", 0, 224, 812, 2, Line);
            stock = Text(panel, "", -210, 180, 388, 50, 25, Mint, TextAlignmentOptions.Left);

            production = Node(panel, "Production");
            Text(production, "FABRICATION", 267, 180, 272, 50, 22, Ice, TextAlignmentOptions.Right);
            var blueprint = Box(production, "Blueprint", 0, 28, 808, 206, Panel);
            Box(blueprint, "Edge", -402, 0, 4, 206, Mint);
            Box(blueprint, "Line", -110, 0, 2, 126, Line);
            Text(blueprint, "기본형 드론", 150, 36, 436, 62, 36, Color.white, TextAlignmentOptions.Left);
            Text(blueprint, "제작 즉시 저장소에 보관됩니다.", 150, -30, 436, 56, 24, Ice, TextAlignmentOptions.Left);
            status = Text(production, "", 0, -126, 808, 54, 26, Mint);
            ActionButton(production, "Build drone", "드론 1대 제작", 0, -205, 808, 78, Mint, Navy, build, 30);
            Text(production, "TAB    개인 태블릿 열기", 0, -290, 808, 48, 23, Ice);

            inventory = Node(panel, "Storage");
            Text(inventory, "배치 위치    본부 상공", 224, 180, 360, 48, 24, Ice, TextAlignmentOptions.Right);
            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                var row = ActionButton(inventory, $"Unit {i + 1}", "", 0, 94 - 92 * i, 808, 80,
                    Panel, Ice, () => ChooseRow(index));
                rows[i] = row;
                names[i] = Text(row.transform, "", -70, 0, 458, 56, 27, Color.white, TextAlignmentOptions.Left);
                Text(row.transform, "배치 및 조종   ›", 271, 0, 217, 56, 24, Mint, TextAlignmentOptions.Right);
            }
            previous = ActionButton(inventory, "Previous", "이전", -128, -246, 109, 48, Panel, Ice, () => ShowPage(page - 1));
            next = ActionButton(inventory, "Next", "다음", 128, -246, 109, 48, Panel, Ice, () => ShowPage(page + 1));
            pageLabel = Text(inventory, "", 0, -246, 138, 50, 21, Ice);
            note = Text(inventory, "", 0, -300, 850, 50, 22, Ice);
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

        // Use the same icon, rail spacing and viewport as the existing station.
        internal RectTransform AddStorageCard(RectTransform content, RectTransform template, RectTransform grid)
        {
            var rail = content.GetComponentInParent<ScrollRect>(true).transform.parent;
            drone = rail.Find("Drone").GetComponent<Image>().sprite;
            Icon(production, -254, 28, 212);
            foreach (var row in rows) Icon(row.transform, -353, 0, 56);

            var bar = Box(Tablet.transform, "Tablet header", 0, 0, 0, 82, Navy);
            bar.anchorMin = new Vector2(0, 1);
            bar.anchorMax = Vector2.one;
            bar.pivot = new Vector2(.5f, 0);
            var line = Box(bar, "Rule", 0, 0, 0, 2, Line);
            line.anchorMin = Vector2.zero;
            line.anchorMax = Vector2.right;
            Anchor(Icon(bar, 78, 0, 66), 0, .5f);
            Anchor(Text(bar, "DRONE SELECT", 320, 0, 386, 60, 39, Color.white, TextAlignmentOptions.Left).rectTransform, 0, .5f);
            summary = Text(bar, "", 0, 0, 750, 60, 27, Ice);
            Anchor(Text(bar, "TAB    태블릿 수납", -228, 0, 328, 56, 26, Color.white, TextAlignmentOptions.Right).rectTransform, 1, .5f);

            empty = Stretch(Box(grid, "No deployed drones", 0, 0, 0, 0, Panel));
            Icon(empty, 0, 103, 154);
            Text(empty, "배치된 드론이 없습니다", 0, -8, 890, 84, 38, Color.white);
            guidance = Text(empty, "", 0, -83, 1260, 70, 27, Ice);

            var size = template.sizeDelta;
            var card = ActionButton(content, "Open storage", "", 0, 0, size.x, size.y, Mint, Navy, onStore);
            var frame = (RectTransform)card.transform;
            frame.anchorMin = template.anchorMin;
            frame.anchorMax = template.anchorMax;
            frame.pivot = template.pivot;
            var inner = Stretch(Box(frame, "Fill", 0, 0, 0, 0, new Color32(6, 47, 43, 236)), 3, 3, 3, 3);
            Box(inner, "Plus horizontal", 0, 18, 42, 6, Mint);
            Box(inner, "Plus vertical", 0, 18, 6, 42, Mint);
            addLabel = Text(inner, "", 0, -31, 183, 39, 22, Mint);
            UpdateStock();
            return frame;
        }

        internal void SetPrompt(bool visible)
        {
            if (prompt.gameObject.activeSelf != visible) prompt.gameObject.SetActive(visible);
        }

        internal void SetRoster(int count, int favorites, int side)
        {
            empty.gameObject.SetActive(count == 0);
            if (count == 0) empty.SetAsLastSibling();
            summary.text = $"운용  {count:00}       /       즐겨찾기  {favorites:00}       /       {side} × {side}";
        }

        internal void UpdateStock()
        {
            stock.text = $"저장소    {stored.Count:00} 대";
            addLabel.text = $"저장소  {stored.Count:00}";
            guidance.text = stored.Count == 0
                ? "본부 뒤쪽 제작대에서 E를 눌러 드론을 제작하세요."
                : "아래 + 버튼을 눌러 저장소에서 배치할 드론을 선택하세요.";
        }

        internal void ShowProduction()
        {
            title.text = "드론 제작";
            status.text = "";
            ShowDialog(true);
        }

        internal void ShowCompletion(int number) => status.text = $"DRONE {number:00}   ·   제작 완료";

        internal void ShowStorage()
        {
            title.text = "드론 저장소";
            ShowDialog(false);
            ShowPage(0);
        }

        private void ShowDialog(bool building)
        {
            production.gameObject.SetActive(building);
            inventory.gameObject.SetActive(!building);
            dialog.gameObject.SetActive(true);
        }

        private void ChooseRow(int row)
        {
            int index = page * PageSize + row;
            if (index < stored.Count) onDeploy(stored[index]);
        }

        private void ShowPage(int requested)
        {
            int pages = Mathf.Max(1, (stored.Count + PageSize - 1) / PageSize);
            page = Mathf.Clamp(requested, 0, pages - 1);
            previous.gameObject.SetActive(pages > 1);
            next.gameObject.SetActive(pages > 1);
            previous.interactable = page > 0;
            next.interactable = page + 1 < pages;
            pageLabel.text = pages > 1 ? $"{page + 1} / {pages}" : "";
            for (int i = 0; i < rows.Length; i++)
            {
                int index = page * PageSize + i;
                rows[i].gameObject.SetActive(index < stored.Count);
                if (index < stored.Count) names[i].text = $"DRONE {stored[index]:00}    /    기본형";
            }
            bool noStock = stored.Count == 0;
            note.rectTransform.anchoredPosition = new Vector2(0, noStock ? 0 : -300);
            note.text = noStock ? "저장된 드론이 없습니다. 본부 뒤쪽 제작대에서 드론을 제작하세요."
                                : "기체를 선택하면 본부 상공에 배치하고 바로 조종합니다.";
        }

        internal void ShowError(string message) => note.text = message;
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
