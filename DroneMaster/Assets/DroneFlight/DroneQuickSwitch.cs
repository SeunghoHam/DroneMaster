using System;
using System.Collections.Generic;
using DroneMaster.Station;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Entry = DroneMaster.Station.DroneStationFeeds.Entry;

namespace DroneMaster.Flight
{
    // Keep this canvas above the full-screen flight feed, independent of the station roster.
    internal sealed class DroneQuickSwitch : MonoBehaviour, IScrollHandler
    {
        private const int PageSize = 8;
        private const float Step = 142f;
        private static readonly Color32 Navy = new(5, 20, 33, 244);
        private static readonly Color32 Slate = new(15, 37, 54, 255);
        private static readonly Color32 Rim = new(95, 139, 170, 255);
        private static readonly Color32 Blue = new(170, 215, 246, 255);
        private static readonly Color32 Mint = new(75, 255, 181, 255);
        private static readonly Color32 Amber = new(255, 201, 89, 255);

        private sealed class Card
        {
            public Entry Entry;
            public Button Button;
            public Image Face;
            public TMP_Text Number, Distance, Marker;
            public int Meters;
        }

        private readonly Card[] cards = new Card[PageSize];
        private readonly List<Entry> roster = new();
        private DroneStationFeeds feeds;
        private UIManager ui;
        private Action<DroneStationSource> choose;
        private DroneStationSource current, previous;
        private TMP_FontAsset font;
        private RectTransform menu, rail, hint, preview;
        private TMP_Text shortcut, pages, status, previewName;
        private RawImage video;
        private Button back, next;
        private Card hovered;
        private int page;
        private bool holding, canReturn;
        private float nextRosterCheck;
        private DroneMotor motor;

        public bool IsOpen => menu.gameObject.activeSelf;

        public static DroneQuickSwitch Create(Transform parent, UIManager manager, Action<DroneStationSource> select)
        {
            var root = new GameObject("DroneQuickSwitch", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var picker = root.AddComponent<DroneQuickSwitch>();
            picker.ui = manager;
            picker.choose = select;
            picker.feeds = new DroneStationFeeds(parent);
            picker.Build();
            picker.Hide();
            return picker;
        }

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1680, 945);
            scaler.matchWidthOrHeight = .5f;
            gameObject.AddComponent<GraphicRaycaster>();
            font = Resources.Load<TMP_FontAsset>("Font/Paperlogy-7Bold SDF");

            hint = Box(transform, "SwitchHint", 0, 0, 324, 50, Navy).rectTransform;
            AnchorBottom(hint, -138, 24);
            shortcut = Label(hint, "Shortcut", 0, 0, 324, 50, 19);
            var shade = Box(transform, "SwitchMenu", 0, 0, 0, 0, new Color32(1, 8, 17, 55));
            shade.raycastTarget = true;
            menu = shade.rectTransform;
            menu.anchorMax = Vector2.one;

            rail = Box(menu, "DroneStrip", 0, 0, 1296, 195, Navy).rectTransform;
            AnchorBottom(rail, 0, 94);
            Box(rail, "TopEdge", 0, 192, 1296, 3, Rim);
            Box(rail, "Accent", 0, 192, 278, 3, Mint);
            Box(rail, "AltKey", 26, 145, 58, 30, Mint);
            Label(rail, "Key", 26, 145, 58, 30, 17, "ALT").color = Navy;
            Label(rail, "Title", 96, 139, 192, 42, 22, "QUICK SWITCH");
            status = Label(rail, "Status", 440, 138, 416, 44, 19);
            pages = Label(rail, "Pages", 903, 138, 362, 44, 18);
            pages.alignment = TextAlignmentOptions.Right;
            Box(rail, "Divider", 26, 128, 1244, 1, Rim);

            back = Arrow("PreviousPage", 18, -1);
            next = Arrow("NextPage", 1218, 1);
            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i] = new Card();
                var edge = Box(rail, $"SwitchCard{i + 1:00}", 85 + i * Step, 18, 132, 96, Rim);
                card.Button = MakeButton(edge, () => choose(card.Entry.Source));
                card.Face = Box(edge.transform, "Face", 2, 2, 128, 92, Slate);
                card.Number = Label(edge.transform, "Number", 0, 35, 132, 55, 38);
                card.Distance = Label(edge.transform, "Distance", 0, 7, 132, 28, 18);
                card.Marker = Label(edge.transform, "Marker", 102, 63, 26, 30, 16);
            }

            preview = Box(rail, "SwitchPreview", 0, 211, 374, 213, Mint).rectTransform;
            Box(preview, "Inner", 2, 2, 370, 209, Navy);
            video = Element<RawImage>(preview, "SwitchVideo", 3, 3, 368, 207);
            Box(preview, "Badge", 13, 164, 152, 36, Navy);
            previewName = Label(preview, "ViewNumber", 13, 164, 152, 36, 19);
            preview.gameObject.SetActive(false);
        }

        public void ShowHint(DroneStationSource selected, DroneStationSource last)
        {
            CloseMenu();
            current = selected;
            previous = last;
            UpdateHint();
            gameObject.SetActive(true);
            hint.gameObject.SetActive(true);
        }

        private void UpdateHint()
        {
            canReturn = DronePilot.Available(previous);
            shortcut.text = canReturn
                ? $"<color=#4BFFB5>ALT</color>  SWITCH      <color=#4BFFB5>F</color>  DRONE {previous.Number:00}"
                : "<color=#4BFFB5>ALT</color>   QUICK SWITCH";
        }

        public void Open()
        {
            hint.gameObject.SetActive(false);
            menu.gameObject.SetActive(true);
            motor = current.GetComponent<DroneMotor>();
            holding = !motor.IsHoldingPosition;
            feeds.Refresh();
            Rebuild(true);
        }

        private void Rebuild(bool focusCurrent)
        {
            roster.Clear();
            foreach (var entry in feeds.Entries)
            {
                if (!DronePilot.Available(entry.Source)) continue;
                if (focusCurrent && entry.Source == current) page = roster.Count / PageSize;
                roster.Add(entry);
            }
            ChangePage(0);
        }

        private void ChangePage(int delta)
        {
            ClearHover();
            int count = Mathf.Max(1, (roster.Count + PageSize - 1) / PageSize);
            page = Mathf.Clamp(page + delta, 0, count - 1);
            back.interactable = page > 0;
            next.interactable = page + 1 < count;
            back.targetGraphic.color = back.interactable ? Blue : Rim;
            next.targetGraphic.color = next.interactable ? Blue : Rim;
            var last = DronePilot.Available(previous) ? $"<color=#FFCA59>F</color>   DRONE {previous.Number:00}        " : "";
            pages.text = $"{last}<color=#AAD7F6>PAGE</color>   {page + 1} / {count}";
            for (int i = 0; i < cards.Length; i++)
            {
                int index = i + page * PageSize;
                var card = cards[i];
                card.Entry = index < roster.Count ? roster[index] : null;
                card.Button.gameObject.SetActive(card.Entry != null);
                if (card.Entry == null) continue;
                card.Number.text = card.Entry.Number.ToString("00");
                card.Meters = int.MinValue;
                card.Marker.text = card.Entry.Source == previous ? "F" : "";
                card.Marker.color = Amber;
                Paint(card, false);
            }
        }

        public void OnScroll(PointerEventData data)
        {
            if (IsOpen && data.scrollDelta.y != 0) ChangePage(data.scrollDelta.y > 0 ? -1 : 1);
        }

        private void Paint(Card card, bool focused)
        {
            bool active = card.Entry.Source == current;
            card.Button.targetGraphic.color = focused || active ? Mint : Rim;
            card.Face.color = active ? new Color32(5, 59, 49, 255) : focused ? new Color32(16, 56, 69, 255) : Slate;
            card.Number.color = active || focused ? Mint : Color.white;
            card.Distance.color = active ? Mint : Blue;
        }

        private void LateUpdate()
        {
            // A motor can go offline independently of the station source registry.
            bool refresh = IsOpen && feeds.Refresh();
            if (refresh || Time.unscaledTime >= nextRosterCheck)
            {
                nextRosterCheck = Time.unscaledTime + .2f;
                if (canReturn != DronePilot.Available(previous)) UpdateHint();
                if (IsOpen && (refresh || AvailabilityChanged())) Rebuild(false);
            }
            if (!IsOpen || !motor) return;
            float scale = Mathf.Min((menu.rect.width - 32) / rail.rect.width, (menu.rect.height - 118) / 440f);
            rail.localScale = Vector3.one * Mathf.Clamp01(scale);
            if (holding != motor.IsHoldingPosition)
            {
                holding = motor.IsHoldingPosition;
                status.color = holding ? Mint : Amber;
                status.text = $"DRONE {current.Number:00}    /    {(holding ? "POSITION HOLD" : "BRAKING")}";
            }

            var events = EventSystem.current;
            GameObject hit = null;
            if (events && events.currentInputModule is InputSystemUIInputModule input && Pointer.current != null)
                hit = input.GetLastRaycastResult(Pointer.current.deviceId).gameObject;
            Card target = null;
            var origin = ui.RadarOrigin;
            foreach (var card in cards)
            {
                if (card.Entry == null || !card.Entry.Source) continue;
                if (hit == card.Button.gameObject) target = card;
                int meters = origin ? Mathf.RoundToInt(Vector3.Distance(origin.position, card.Entry.Position)) : -1;
                if (meters == card.Meters) continue;
                card.Meters = meters;
                card.Distance.text = meters < 0 ? "--" : $"{meters} m";
            }
            if (target != hovered)
            {
                if (target == null) ClearHover();
                if (target != null)
                {
                    if (hovered != null) Paint(hovered, false);
                    hovered = target;
                    Paint(hovered, true);
                    float x = hovered.Button.GetComponent<RectTransform>().anchoredPosition.x + 66 - 187;
                    preview.anchoredPosition = new Vector2(Mathf.Clamp(x, 0, rail.rect.width - 374), 211);
                    previewName.text = $"DRONE {hovered.Entry.Number:00}";
                    preview.gameObject.SetActive(true);
                }
            }
            if (hovered == null) return;

            // While flying every station slot shares the pilot's texture. Aim a single
            // separate preview at the hovered lens so it really shows that aircraft.
            feeds.BeginFrame();
            video.texture = feeds.ShowPreview(hovered.Entry, 16f / 9f, 416, true);
            feeds.EndFrame();
        }

        private bool AvailabilityChanged()
        {
            int index = 0;
            foreach (var entry in feeds.Entries)
            {
                if (!DronePilot.Available(entry.Source)) continue;
                if (index == roster.Count || roster[index++] != entry) return true;
            }
            return index != roster.Count;
        }

        private void ClearHover()
        {
            if (hovered == null) return;
            Paint(hovered, false);
            hovered = null;
            preview.gameObject.SetActive(false);
            video.texture = null;
            feeds.Hide();
        }

        private void CloseMenu()
        {
            ClearHover();
            menu.gameObject.SetActive(false);
        }

        public void Hide()
        {
            CloseMenu();
            gameObject.SetActive(false);
        }

        private void OnDestroy() => feeds?.Dispose();

        private Button Arrow(string name, float x, int direction)
        {
            var button = Box(rail, name, x, 18, 60, 96, Color.clear);
            var arrow = Label(button.transform, "Arrow", 0, 0, 60, 96, 38, direction < 0 ? "<" : ">");
            var control = MakeButton(button, () => ChangePage(direction));
            control.targetGraphic = arrow;
            return control;
        }

        private static Button MakeButton(Image surface, UnityEngine.Events.UnityAction clicked)
        {
            surface.raycastTarget = true;
            var button = surface.gameObject.AddComponent<Button>();
            button.targetGraphic = surface;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(clicked);
            return button;
        }

        private static void AnchorBottom(RectTransform rect, float x, float y)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0f);
            rect.anchoredPosition = new Vector2(x, y);
        }

        private static T Element<T>(Transform parent, string name, float x, float y, float w, float h) where T : Graphic
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            var element = rect.gameObject.AddComponent<T>();
            element.raycastTarget = false;
            return element;
        }

        private static Image Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var image = Element<Image>(parent, name, x, y, w, h);
            image.color = color;
            return image;
        }

        private TMP_Text Label(Transform parent, string name, float x, float y, float w, float h, float size, string text = "")
        {
            var label = Element<TextMeshProUGUI>(parent, name, x, y, w, h);
            label.font = font;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.text = text;
            return label;
        }
    }
}
