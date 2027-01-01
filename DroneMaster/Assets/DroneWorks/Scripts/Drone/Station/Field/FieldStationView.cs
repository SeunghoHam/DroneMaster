using System;
using System.Collections.Generic;
using DroneMaster.Flight;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static DroneMaster.Station.StationSkin;
using Entry = DroneMaster.Station.DroneStationFeeds.Entry;

namespace DroneMaster.Station
{
    internal sealed partial class FieldStation
    {
        private static readonly Color Ink = Hex("DCE4D9"), Muted = Hex("A1B0A4"), Accent = Hex("ACC69F"),
            Gold = Hex("CEB67D"), Crew = Hex("A4C7D4"), Line = Hex("334036"), Panel = Hex("151C17"),
            Dim = Hex("111813"), Elevated = Hex("26352B"), Active = Hex("354B38"), Blue = Hex("223941");

        private RectTransform left, right, quick, slots, enlarged, popup, content;
        private TMP_Text activeCount, clock, coordinates, fleetLabel, hangarLabel, hint, logText,
            callsign, state, occupant, actionText, hoverTitle, zoomTitle, altitude, speed, distance, position, battery;
        private Image fleetTab, hangarTab, two, three, operatorBar, actionIcon, person, flightButton;
        private ScrollRect scroll;
        private RawImage live, hoverFeed, zoomFeed;
        private float leftX, rightX;
        private readonly List<Card> cards = new();

        private static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static void Dock(RectTransform rt, float x, float y = 1)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(x, y);
        }

        private Image Frame(Transform root, string name, float x, float y, float w, float h, out Image border,
            Color fill, string sprite = "cut6")
        {
            var image = skin.Image(root, name, x, y, w, h, fill, sprite);
            border = skin.Image(image.transform, "Edge", 0, 0, w, h, Line, sprite + "_line");
            Stretch(border.rectTransform);
            return image;
        }

        private Image Control(Transform parent, string id, string icon, float x, float y, Action onClick)
        {
            var btn = skin.Button(parent, id, x, y, 32, 32, onClick, Color.clear);
            return skin.Image(btn.transform, "Icon", 8, 8, 16, 16, Muted, icon);
        }

        private void BuildView()
        {
            var bar = skin.Image(surface, "TopBar", 0, 0, 0, 52, Hex("131A16"));
            bar.raycastTarget = true;
            bar.rectTransform.anchorMax = Vector2.one;
            skin.Image(bar.transform, "Rule", 0, 51, 0, 1, Line).rectTransform.anchorMax = Vector2.one;
            skin.Text(bar.transform, "DroneStation", 16, 0, 175, 52, 21, Ink).fontStyle = FontStyles.Bold;
            skin.Text(bar.transform, "RIFT OUTPOST", 199, 0, 118, 52, 13, Muted);
            activeCount = skin.Text(bar.transform, "", 329, 0, 160, 52, 14, Accent);
            coordinates = skin.Text(bar.transform, "", -236, 0, 292, 52, 15, Ink, TextAlignmentOptions.Right);
            Dock(coordinates.rectTransform, .5f);
            Dock(skin.Image(bar.transform, "Rule", 76, 17, 1, 18, Line).rectTransform, .5f);
            Dock(skin.Text(bar.transform, "LOCAL", 96, 0, 55, 52, 13, Muted).rectTransform, .5f);
            clock = skin.Text(bar.transform, "", 155, 0, 100, 52, 15, Gold);
            Dock(clock.rectTransform, .5f);
            var fold = skin.Button(bar.transform, "ToggleFleet", -300, 9, 144, 33, TogglePanel, Elevated, "cut6");
            Dock((RectTransform)fold.transform, 1);
            skin.Image(fold.transform, "List", 10, 9, 15, 15, Accent, "list");
            skin.Text(fold.transform, "드론 목록", 33, 0, 70, 33, 15, Ink);
            skin.Text(fold.transform, "Tab", 107, 0, 37, 33, 14, Accent);
            var exit = skin.Button(bar.transform, "CloseStation", -147, 9, 131, 33,
                () => { if (!Busy && !zoom) close(); }, Panel, "cut6");
            Dock((RectTransform)exit.transform, 1);
            skin.Image(exit.transform, "Edge", 0, 0, 131, 33, Line, "cut6_line");
            skin.Text(exit.transform, "태블릿 닫기", 11, 0, 85, 33, 15, Ink);
            skin.Text(exit.transform, "Esc", 98, 0, 33, 33, 14, Muted);
            left = PanelRoot("LeftPanel", 313);
            right = PanelRoot("RightPanel", 400);
            BuildList();
            BuildDetails();
            BuildPreviews();
        }

        private RectTransform PanelRoot(string id, float width)
        {
            var bg = Frame(surface, id, 12, 64, width, -76, out _, Panel, "cut10");
            bg.raycastTarget = true;
            bg.rectTransform.anchorMin = Vector2.zero;
            return bg.rectTransform;
        }

        private void BuildList()
        {
            skin.Text(left, "드론 목록", 14, 0, 90, 44, 17, Ink).fontStyle = FontStyles.Bold;
            skin.Text(left, "/  FLEET", 96, 0, 90, 44, 13, Muted);
            Control(left, "LeftClose", "close", 274, 6, TogglePanel);
            skin.Image(left, "Rule", 0, 44, 313, 1, Line);
            fleetTab = skin.Button(left, "FleetTab", 1, 45, 168, 39, () => Storage(false), Elevated).image;
            hangarTab = skin.Button(left, "HangarTab", 169, 45, 143, 39, () => Storage(true), Dim).image;
            fleetLabel = skin.Text(fleetTab.transform, "", 0, 0, 168, 39, 16, Ink, TextAlignmentOptions.Center);
            hangarLabel = skin.Text(hangarTab.transform, "", 0, 0, 143, 39, 16, Muted, TextAlignmentOptions.Center);
            skin.Image(left, "Rule", 1, 84, 311, 1, Line);
            hint = skin.Text(left, "", 12, 85, 290, 38, 14, Muted);
            var mask = skin.Image(left, "FleetList", 1, 123, 311, -298, Color.clear);
            mask.raycastTarget = true;
            mask.rectTransform.anchorMin = Vector2.zero;
            mask.gameObject.AddComponent<RectMask2D>();
            scroll = mask.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = mask.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 60;
            content = scroll.content = skin.Rect(mask.transform, "Rows", 0, 0, 311, 0);

            quick = skin.Rect(left, "Favorites", 1, -169, 311, 169);
            Dock(quick, 0, 0);
            skin.Image(quick, "Rule", 0, 0, 311, 1, Line);
            skin.Image(quick, "Star", 12, 14, 15, 15, Gold, "star");
            skin.Text(quick, "즐겨찾기  퀵 슬롯", 33, 0, 186, 42, 16, Ink);
            two = SizeButton(2, 228);
            three = SizeButton(3, 264);
            slots = skin.Rect(quick, "Slots", 11, 43, 290, 115);
        }

        private Image SizeButton(int side, int x)
        {
            var btn = skin.Button(quick, "Quick" + side, x, 9, 36, 25, () =>
            {
                if (Busy || InStorage || zoom || prefs.Side == side) return;
                prefs.Side = side;
                Refresh(true);
            }, Active);
            skin.Text(btn.transform, $"{side}×{side}", 0, 0, 36, 25, 13, Ink, TextAlignmentOptions.Center);
            return btn.image;
        }

        private void UpdateTabs()
        {
            activeCount.text = $"ACTIVE   {roster.Count:00}";
            fleetLabel.text = $"배치 드론  {roster.Count:00}";
            hangarLabel.text = $"저장고  {stock.Count:00}";
            fleetLabel.color = hangarLabel.color = Muted;
            (InStorage ? hangarLabel : fleetLabel).color = Ink;
            fleetTab.color = hangarTab.color = Dim;
            (InStorage ? hangarTab : fleetTab).color = Elevated;
            two.color = prefs.Side == 2 ? Active : Dim;
            three.color = prefs.Side == 3 ? Active : Dim;
            quick.gameObject.SetActive(!InStorage);
            scroll.viewport.sizeDelta = new Vector2(311, InStorage ? -135 : -298);
            hint.text = InStorage ? "배치 후 바로 조종합니다." : "W / S    ↑ / ↓   선택         Enter   조종·관전";
        }

        private static void Clear(Transform root)
        {
            foreach (Transform t in root)
            {
                t.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(t.gameObject);
            }
        }

        private void RebuildRows()
        {
            Clear(content);
            Clear(slots);
            cards.Clear();
            float y = 0;
            if (InStorage)
            {
                foreach (var unit in stock)
                {
                    int h = 62 + unit.Parts.Length * 21;
                    var row = Frame(content, $"Stock{unit.Key}", 10, y, 291, h, out _, Dim).transform;
                    skin.Text(row, unit.Model, 13, unit.Parts.Length > 0 ? 12 : 0, 191, unit.Parts.Length > 0 ? 26 : h, 17, Ink);
                    for (int i = 0; i < unit.Parts.Length; ++i)
                        skin.Text(row, unit.Parts[i], 13, 39 + 21 * i, 190, 21, 14, Muted);
                    var btn = skin.Button(row, "Deploy" + unit.Key, 206, h / 2f - 18, 73, 36, () => Place(unit), Active, "cut6");
                    skin.Text(btn.transform, "배치", 0, 0, 73, 36, 17, Ink, TextAlignmentOptions.Center);
                    y += h + 7;
                }
            }
            else
            {
                foreach (var entry in roster)
                {
                    BuildCard(entry, y);
                    y += 79;
                }
                for (int i = 0; i < prefs.Side * prefs.Side; ++i) BuildSlot(i);
            }
            if (y == 0)
            {
                skin.Text(content, InStorage ? "저장된 드론이 없습니다." : "배치된 드론이 없습니다.",
                    10, 80, 291, 38, 18, Ink, TextAlignmentOptions.Center);
                skin.Text(content, InStorage || stock.Count == 0 ? "후방 제작대에서 드론을 제작하세요." : "저장고에서 드론을 배치하세요.",
                    10, 117, 291, 30, 15, Muted, TextAlignmentOptions.Center);
            }
            content.sizeDelta = new Vector2(311, y);
        }

        private void ScrollTo(int index)
        {
            scroll.StopMovement();
            float height = scroll.viewport.rect.height;
            float offset = Mathf.Clamp(content.anchoredPosition.y, index * 79 + 72 - height, index * 79);
            content.anchoredPosition = Vector2.up * Mathf.Clamp(offset, 0, Mathf.Max(0, content.rect.height - height));
        }

        private sealed class Card
        {
            internal Entry Entry;
            internal Image Background, Outline, Person, Dot, Track, Level;
            internal TMP_Text Name, State, Percent;
        }

        private void BindTarget(Image image, int id, bool canPreview)
        {
            bool Enabled() => !Busy && !zoom && !InStorage && leftOpen;
            FieldGesture.Bind(image, () => { if (Enabled()) Select(id); }, () => { if (Enabled()) Request(id); },
                over =>
                {
                    if (!canPreview) return;
                    if (over && Enabled()) preview = id;
                    else if (preview == id) preview = 0;
                });
        }

        private void BuildCard(Entry e, float y)
        {
            int id = e.Number;
            int index = prefs.Stars.IndexOf(id);
            var bg = Frame(content, "Card" + id, 10, y, 291, 72, out var edge, Dim);
            var r = bg.transform;
            BindTarget(bg, id, true);
            var star = skin.Button(r, "Star" + id, 0, 0, 37, 38, () => { if (leftOpen) Star(id); }, Color.clear);
            skin.Image(star.transform, "Star", 10, 11, 17, 17, index < 0 ? Hex("536259") : Gold, "star");
            skin.Text(r, $"DRONE-{id:00}", 37, 6, 114, 26, 16, Ink).fontStyle = FontStyles.Bold;
            if (index >= 0 && index < 9) skin.Text(r, $"[{index + 1}]", 154, 6, 33, 26, 14, Gold);
            cards.Add(new Card
            {
                Entry = e, Background = bg, Outline = edge,
                State = skin.Text(r, "", 187, 6, 90, 26, 14, Accent, TextAlignmentOptions.Right),
                Person = skin.Image(r, "Person", 13, 38, 15, 15, Crew, "person"),
                Name = skin.Text(r, "", 35, 32, 194, 26, 15, Muted),
                Percent = skin.Text(r, "", 230, 32, 47, 26, 14, Ink, TextAlignmentOptions.Right),
                Track = skin.Image(r, "Track", 13, 61, 264, 2, Line),
                Level = skin.Image(r, "Charge", 13, 61, 264, 2, Accent)
            });
        }

        private void BuildSlot(int i)
        {
            int side = prefs.Side;
            float w = (290 - (side - 1) * 6f) / side, h = (115 - (side - 1) * 5f) / side;
            var slot = Frame(slots, "Slot" + (i + 1), (i % side) * (w + 6), (i / side) * (h + 5), w, h, out var edge, Dim);
            bool small = side == 3;
            var r = slot.transform;
            skin.Text(r, (i + 1).ToString(), 8, small ? 0 : 4, 16, small ? h : 22, 14, i < prefs.Stars.Count ? Gold : Muted);
            if (i >= prefs.Stars.Count) return;
            int id = prefs.Stars[i];
            BindTarget(slot, id, false);
            skin.Text(r, small ? id.ToString("00") : $"DRONE-{id:00}", small ? 28 : 8, small ? 0 : 24,
                small ? 36 : w - 12, small ? h : 24, 15, Ink);
            cards.Add(new Card
            {
                Entry = feeds.Find(id), Background = slot, Outline = edge,
                Dot = skin.Image(r, "Status", w - 12, small ? 6 : 11, 6, 6, Muted, "dot"),
                Person = skin.Image(r, "Person", w - (small ? 27 : 36), small ? 12 : 7, 14, 14, Crew, "person")
            });
        }

        private void BuildDetails()
        {
            skin.Text(right, "실시간 드론 피드", 14, 0, 143, 44, 17, Ink).fontStyle = FontStyles.Bold;
            skin.Text(right, "/  LIVE", 161, 0, 100, 44, 13, Accent);
            Control(right, "Expand", "expand", 324, 6, () => SetZoom(true));
            Control(right, "RightClose", "close", 359, 6, () => { if (!Busy && !zoom) Select(0); });
            skin.Image(right, "Rule", 1, 44, 398, 1, Line);
            live = Feed(right, "FeedArea", 1, 45, 398, 224);
            FieldGesture.Bind(live, null, () => SetZoom(true));
            callsign = skin.Text(right, "", 13, 277, 246, 29, 21, Ink);
            callsign.fontStyle = FontStyles.Bold;
            skin.Text(right, "Standard Drone", 13, 303, 340, 23, 15, Muted);
            state = skin.Text(right, "", 263, 278, 124, 27, 16, Ink, TextAlignmentOptions.Right);
            operatorBar = skin.Image(right, "PilotBar", 13, 333, 374, 36, Elevated);
            person = skin.Image(operatorBar.transform, "Person", 10, 9, 18, 18, Crew, "person");
            occupant = skin.Text(operatorBar.transform, "", 37, 0, 328, 36, 16, Crew);
            distance = Reading("본부 거리", 13, 378, 120);
            altitude = Reading("고도  /  Y", 140, 378, 120);
            speed = Reading("속도", 267, 378, 120);
            battery = Reading("배터리", 13, 437, 120);
            position = Reading("월드 좌표  /  X, Z", 140, 437, 247);
            flightButton = skin.Button(right, "FlightButton", 13, 501, 374, 38, () => Request(selected), Active, "cut6").image;
            actionIcon = skin.Image(flightButton.transform, "Action", 116, 9, 20, 20, Ink, "pilot");
            actionText = skin.Text(flightButton.transform, "", 149, 0, 155, 38, 18, Ink);
            skin.Text(flightButton.transform, "Enter", 315, 0, 58, 38, 14, Muted);
            skin.Image(right, "Rule", 1, 550, 398, 1, Line);
            skin.Text(right, "SYSTEM LOG   //   TERMINAL", 13, 550, 280, 31, 13, Muted);
            skin.Image(right, "Dot", 343, 563, 6, 6, Accent, "dot");
            skin.Text(right, "LIVE", 356, 550, 42, 31, 13, Accent);
            var terminal = skin.Image(right, "LogBody", 1, 582, 398, -592, Hex("0D120F"));
            terminal.rectTransform.anchorMin = Vector2.zero;
            logText = skin.Text(terminal.transform, "", 13, 14, 371, 394, 15, Accent, TextAlignmentOptions.TopLeft);
            logText.lineSpacing = 36;
            logText.overflowMode = TextOverflowModes.Truncate;
        }

        private TMP_Text Reading(string label, float x, float y, float width)
        {
            var cell = skin.Image(right, "Telemetry", x, y, width, 53, Dim);
            skin.Text(cell.transform, label, 10, 4, width - 14, 20, 13, Muted);
            return skin.Text(cell.transform, "", 10, 23, width - 14, 25, 17, Ink);
        }

        private void BuildPreviews()
        {
            popup = Frame(surface, "HoverPreview", 0, 0, 328, 218, out var edge, Panel).rectTransform;
            edge.color = Accent;
            hoverTitle = skin.Text(popup, "", 11, 0, 311, 31, 15, Ink);
            hoverFeed = Feed(popup, "Preview", 4, 31, 320, 180);
            popup.gameObject.SetActive(false);
            var curtain = skin.Image(surface, "Expanded", 0, 0, 0, 0, Hex("070C09FA"));
            curtain.raycastTarget = true;
            enlarged = Stretch(curtain.rectTransform);
            zoomFeed = Feed(enlarged, "ZoomFeed", 0, 0, 1920, 1080);
            FieldGesture.Bind(zoomFeed, null, () => SetZoom(false));
            skin.Image(enlarged, "Title", 24, 24, 344, 40, Hex("101914ED"), "cut6");
            zoomTitle = skin.Text(enlarged, "", 38, 24, 320, 40, 18, Ink);
            enlarged.gameObject.SetActive(false);
        }

        private RawImage Feed(RectTransform parent, string id, float x, float y, float w, float h)
        {
            var raw = skin.Rect(parent, id, x, y, w, h).gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.texture = Texture2D.blackTexture;
            var aim = skin.Image(raw.transform, "Reticle", -42, -10.5f, 84, 21, Hex("E4F3DDBF"), "reticle");
            Dock(aim.rectTransform, .5f, .5f);
            return raw;
        }
    }
}
