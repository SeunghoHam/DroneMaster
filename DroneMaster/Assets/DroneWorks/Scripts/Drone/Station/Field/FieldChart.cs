using System;
using System.Collections.Generic;
using DroneMaster.Flight;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Entry = DroneMaster.Station.DroneStationFeeds.Entry;
using Object = UnityEngine.Object;
using static DroneMaster.Station.StationSkin;

namespace DroneMaster.Station
{
    // The tablet uses the same north-up MapInfo projection as the command wall. Its pan,
    // zoom, labels and material belong to the tablet alone. UI coordinates increase downwards.
    internal sealed class FieldChart : IDisposable
    {
        private readonly StationSkin skin;
        private readonly Transform hq;
        private readonly Action<int> select, request;
        private readonly Func<bool> enabled;
        private readonly MapInfo info;
        private readonly RectTransform root, leaders, badges, baseIcon, scaleBar;
        private readonly TMP_Text scaleText;
        private readonly RawImage terrain;
        private readonly Material material;
        private readonly Dictionary<int, Pin> pins = new();
        private readonly List<Pin> ordered = new();
        private readonly List<Rect> occupied = new();
        private Vector2 center;
        private Vector3? pendingFocus;
        private float zoom;
        private Rect area;

        internal FieldChart(StationSkin skin, RectTransform parent, Transform origin,
            Action<int> select, Action<int> request, Func<bool> enabled)
        {
            this.skin = skin;
            this.hq = origin;
            this.select = select;
            this.request = request;
            this.enabled = enabled;
            var map = skin.Image(parent, "Map", 0, 0, 0, 0, Hex("101713"));
            root = Stretch(map.rectTransform);
            map.raycastTarget = true;
            var events = map.gameObject.AddComponent<EventTrigger>();
            Listen(events, EventTriggerType.PointerClick, e =>
            {
                if (e.button == PointerEventData.InputButton.Left && !e.dragging) select(0);
            });
            Listen(events, EventTriggerType.Drag, Drag);
            Listen(events, EventTriggerType.Scroll, Scroll);

            info = FindMap();
            if (!info || !info.colorMap || !info.heightMap || info.mapSize <= 0f)
            {
                var missing = skin.Text(root, "지도 미연결", 0, 0, 0, 0, 22,
                    Hex("A1B0A4"), TextAlignmentOptions.Center);
                Stretch(missing.rectTransform);
                return;
            }
            terrain = Stretch(skin.Rect(root, "Baked terrain", 0, 0, 0, 0)).gameObject.AddComponent<RawImage>();
            terrain.raycastTarget = false;
            terrain.texture = info.colorMap;
            var shader = Resources.Load<Shader>("FieldChart");
            if (shader && shader.isSupported)
            {
                material = new Material(shader) { name = "Tablet terrain" };
                material.SetTexture("_HeightTex", info.heightMap);
                material.SetVector("_Bounds", new Vector4(info.originXZ.x, info.originXZ.y, info.mapSize,
                    Mathf.Max(.001f, info.maxHeight - info.minHeight)));
                material.SetFloat("_Minimum", info.minHeight);
                terrain.material = material;
            }
            else terrain.color = Hex("5D80657F");

            leaders = Stretch(skin.Rect(root, "Leaders", 0, 0, 0, 0));
            badges = Stretch(skin.Rect(root, "Aircraft", 0, 0, 0, 0));
            baseIcon = skin.Rect(root, "HQ", 0, 0, 68, 68);
            skin.Image(baseIcon, "Perimeter", 0, 0, 68, 68, Hex("A9BE9D6C"), "ring");
            skin.Image(baseIcon, "Hub", 8, 8, 52, 52, Hex("151E18D9"), "dot");
            skin.Text(baseIcon, "HQ", 0, 0, 68, 68, 18, Hex("ACC69F"), TextAlignmentOptions.Center);
            BuildLegend();

            scaleBar = skin.Image(root, "Scale", 0, 0, 100, 2, Hex("899F89")).rectTransform;
            scaleText = skin.Text(scaleBar, "", 0, -26, 144, 24, 15, Hex("ACC69F"));
            Reset();
        }

        private MapInfo FindMap()
        {
            MapView view = null;
            foreach (var sceneRoot in root.gameObject.scene.GetRootGameObjects())
            {
                var baker = sceneRoot.GetComponentInChildren<MapBaker>(true);
                if (baker) return baker.SceneMap;
                if (!view) view = sceneRoot.GetComponentInChildren<MapView>(true);
            }
            return view ? view.Info : null;
        }

        private static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private void BuildLegend()
        {
            var bar = skin.Image(root, "Legend", 0, 0, 592, 40, Hex("121A15F0"), "cut6").rectTransform;
            bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(.5f, 0);
            bar.anchoredPosition = new Vector2(0, 16);
            skin.Image(bar, "Border", 0, 0, 592, 40, Hex("334036"), "cut6_line");
            void Key(float x, string text, string icon, string color, float size)
            {
                skin.Image(bar, text, x, 20 - size / 2, size, size, Hex(color), icon);
                skin.Text(bar, text, x + size + 7, 0, 84, 40, 15,
                    icon == "person" ? Hex(color) : Hex("C1CCBF"));
            }
            Key(18, "정상", "dot", "95B388", 9);
            Key(77, "탐색", "dot", "C8A86C", 9);
            Key(136, "교전", "dot", "CE8273", 9);
            Key(197, "팀원 조종", "person", "A4C7D4", 17);
            Key(300, "본부", "ring", "ACC69F", 18);
            skin.Image(bar, "Divider", 369, 10, 1, 20, Hex("415247"));
            skin.Text(bar, "드래그 이동    휠 확대·축소", 388, 0, 192, 40, 15, Hex("A1B0A4"));
        }

        private void Listen(EventTrigger target, EventTriggerType id, Action<PointerEventData> action)
        {
            var entry = new EventTrigger.Entry { eventID = id };
            entry.callback.AddListener(data =>
            {
                if (enabled() && data is PointerEventData pointer) action(pointer);
            });
            target.triggers.Add(entry);
        }

        // The projected square always has the same width and height, even on ultrawide displays.
        private float Side => Mathf.Max(root.rect.height, root.rect.width * .84f) * zoom;
        private Vector2 Project(Vector3 world)
        {
            var uv = info.WorldToUV(world);
            return root.rect.size * .5f + new Vector2(uv.x - center.x, center.y - uv.y) * Side;
        }

        internal void Reset()
        {
            pendingFocus = null;
            zoom = 1f;
            center = new Vector2(.5f, .5f);
            Draw();
        }

        internal void Focus(Vector3 world)
        {
            // The detail panel can change the safe area on the same click.
            pendingFocus = world;
        }

        private void Drag(PointerEventData e)
        {
            if (!terrain || e.button != PointerEventData.InputButton.Left || Side <= 0) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, e.position, e.pressEventCamera, out var here) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(root, e.position - e.delta, e.pressEventCamera, out var last)) return;
            center -= (here - last) / Side;
            Draw(true);
        }

        private void Scroll(PointerEventData e)
        {
            if (!terrain || e.scrollDelta.y == 0 || Side <= 0 ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(root, e.position, e.enterEventCamera, out var here)) return;
            float before = Side;
            zoom = Mathf.Clamp(zoom * (e.scrollDelta.y > 0 ? 1.22f : 1f / 1.22f), .55f, 8f);
            // Leave the world point under the pointer stationary.
            center += (here - root.rect.center) * (1f / before - 1f / Side);
            Draw(true);
        }

        internal void Sync(IReadOnlyList<Entry> roster, int selection, DronePilot pilot, float leftInset, float rightInset)
        {
            if (!terrain) return;
            var size = root.rect.size;
            area = Rect.MinMaxRect(leftInset + 16, 80, size.x - rightInset - 16, size.y - 76);
            if (selection != 0 && pendingFocus.HasValue && !area.Contains(Project(pendingFocus.Value)))
                center = info.WorldToUV(pendingFocus.Value);
            pendingFocus = null;
            foreach (var pin in ordered) pin.present = false;
            foreach (var e in roster)
            {
                if (!e.Source) continue;
                if (!pins.TryGetValue(e.Number, out var pin))
                {
                    pin = new Pin(this, e.Number);
                    pins.Add(e.Number, pin);
                    int place = ordered.Count;
                    while (place > 0 && ordered[place - 1].id > e.Number) place--;
                    ordered.Insert(place, pin);
                }
                var owner = pilot.Authority?.Owner(e.Number);
                pin.Update(e, selection == e.Number, owner == pilot.Session ? null : owner);
            }
            for (int i = ordered.Count - 1; i >= 0; --i)
            {
                var pin = ordered[i];
                if (pin.present) continue;
                ordered.RemoveAt(i);
                pins.Remove(pin.id);
                pin.Remove();
            }
            Draw();
        }

        private void Draw(bool clamp = false)
        {
            if (!terrain || Side <= 0) return;
            if (clamp) center = Vector2.Min(Vector2.one, Vector2.Max(Vector2.zero, center));
            var span = root.rect.size / Side;
            terrain.uvRect = new Rect(center - span * .5f, span);
            if (area.width <= 0 || area.height <= 0) return;
            float meters = zoom > 4f ? 10f : zoom > 2f ? 25f : zoom > 1.1f ? 50f : 100f;
            float length = Side * meters / info.mapSize;
            scaleBar.anchoredPosition = new Vector2(area.xMin + 8, -area.yMin - 24);
            scaleBar.sizeDelta = new Vector2(length, 2);
            scaleText.SetText("N    /    {0} m", meters);
            occupied.Clear();
            occupied.Add(new Rect(area.xMin, area.yMin, Mathf.Max(144, length) + 14, 34));
            Vector2 hub = hq ? Project(hq.position) : default;
            bool visible = hq && area.Contains(hub);
            baseIcon.gameObject.SetActive(visible);
            if (visible)
            {
                baseIcon.anchoredPosition = new Vector2(hub.x - 34, 34 - hub.y);
                occupied.Add(new Rect(hub.x - 40, hub.y - 40, 80, 80));
            }
            // Keep layout in ID order, independent of favorites, selection and list sorting.
            foreach (var pin in ordered) pin.Place(this);
        }

        // Try the nearest lane on either side of a crowded launch point, then expand
        // vertically. The dot at the true world position is preserved by a leader.
        private Vector2 Reserve(Vector2 origin, float width)
        {
            float maxX = area.xMax - width;
            var start = new Vector2(Mathf.Clamp(origin.x - 24, area.xMin, maxX),
                Mathf.Clamp(origin.y - 24, area.yMin, area.yMax - 48));
            bool Fits(float x, float y)
            {
                if (x < area.xMin || x > maxX || y < area.yMin || y + 48 > area.yMax) return false;
                var box = new Rect(x, y, width, 48);
                foreach (var existing in occupied) if (existing.Overlaps(box)) return false;
                occupied.Add(box);
                return true;
            }
            if (Fits(start.x, start.y)) return start;
            for (int i = 0; i * 52f < area.height * 2; i++)
            {
                float y = start.y + (i % 2 == 0 ? i / 2 : -(i + 1) / 2) * 52;
                float right = origin.x + 50;
                float left = origin.x - 50 - width;
                if (Fits(right, y)) return new Vector2(right, y);
                if (Fits(left, y)) return new Vector2(left, y);
            }
            for (float y = area.yMin; y + 48 <= area.yMax; y += 48)
                for (float x = area.xMin; x <= maxX; x += width)
                    if (Fits(x, y)) return new Vector2(x, y);
            return start;
        }

        public void Dispose()
        {
            if (material) Object.Destroy(material);
            if (root) Object.Destroy(root.gameObject);
        }

        private sealed class Pin
        {
            internal readonly int id;
            internal bool present;
            private readonly RectTransform hit;
            private readonly Image line, dot, reticle, signal, crew, label;
            private readonly TMP_Text name;
            private Vector3 world;
            private float width;
            private readonly float nameOffset;
            private bool chosen, hovered;

            internal Pin(FieldChart chart, int id)
            {
                this.id = id;
                var skin = chart.skin;
                line = skin.Image(chart.leaders, "Leader", 0, 0, 0, 1.5f, Color.white);
                line.rectTransform.pivot = new Vector2(0, .5f);
                dot = skin.Image(chart.leaders, "Position", 0, 0, 7, 7, Color.white, "dot");
                var target = skin.Image(chart.badges, "Pin" + id, 0, 0, 0, 48, Color.clear);
                hit = target.rectTransform;
                reticle = skin.Image(hit, "Selection", -4, -4, 56, 56, Color.white, "target");
                crew = skin.Image(hit, "Pilot", 10, 10, 28, 28, Hex("1E3036"), "dot");
                skin.Image(crew.transform, "Ring", 0, 0, 28, 28, Hex("A4C7D4"), "ring");
                skin.Image(crew.transform, "Person", 5, 5, 18, 18, Hex("C2DBE3"), "person");
                signal = skin.Image(hit, "Activity", 19, 19, 10, 10, Color.white, "dot");
                label = skin.Image(hit, "Callsign", 53, 10, 0, 28, Color.white, "cut6");
                var title = skin.Text(label.transform, $"DRONE-{id:00}", 8, 0, 100, 28, 16, Hex("C1CCBF"));
                float textWidth = Mathf.Ceil(title.preferredWidth) + 3;
                title.rectTransform.sizeDelta = new Vector2(textWidth, 28);
                nameOffset = 15 + textWidth;
                name = skin.Text(label.transform, "", nameOffset, 0, 0, 28, 16, Hex("C2DBE3"));
                FieldGesture.Bind(target,
                    () => { if (chart.enabled()) chart.select(id); },
                    () => { if (chart.enabled()) chart.request(id); },
                    over => { hovered = over; reticle.enabled = chosen || hovered; });
            }

            internal void Update(Entry entry, bool selected, DroneSession owner)
            {
                present = true;
                world = entry.Position;
                chosen = selected;
                var color = entry.Source.GetComponent<IDroneTelemetry>()?.Activity switch
                {
                    DroneActivity.Normal => Hex("95B388"),
                    DroneActivity.Searching => Hex("C8A86C"),
                    DroneActivity.Engaged => Hex("CE8273"),
                    _ => Hex("A1B0A4")
                };
                bool other = owner != null;
                crew.gameObject.SetActive(other);
                var nickname = owner?.Nickname ?? "";
                if (name.text != nickname || width == 0)
                {
                    name.text = nickname;
                    float room = nickname.Length == 0 ? 0 : Mathf.Clamp(name.preferredWidth + 4, 44, 152);
                    name.rectTransform.sizeDelta = new Vector2(room, 28);
                    label.rectTransform.sizeDelta = new Vector2(nameOffset + 6 + room, 28);
                    width = nameOffset + 66 + room;
                    hit.sizeDelta = new Vector2(width, 48);
                }
                signal.rectTransform.anchoredPosition = other ? new Vector2(29, -29) : new Vector2(19, -19);
                signal.color = color;
                var tint = other ? Hex("A4C7D4") : color;
                reticle.color = tint;
                reticle.enabled = chosen || hovered;
                label.color = other ? Hex("0B171DF0") : chosen ? Hex("273A2BF0") : Hex("0D1812CC");
                dot.color = tint;
                tint.a = .59f;
                line.color = tint;
            }

            internal void Place(FieldChart chart)
            {
                var anchor = chart.Project(world);
                bool visible = chart.area.Contains(anchor);
                hit.gameObject.SetActive(visible);
                if (!visible)
                {
                    hovered = false;
                    line.enabled = dot.enabled = false;
                    return;
                }
                var top = chart.Reserve(anchor, width);
                hit.anchoredPosition = new Vector2(top.x, -top.y);
                var delta = top + new Vector2(24, 24) - anchor;
                float distance = delta.magnitude;
                line.enabled = dot.enabled = distance > 20;
                if (!line.enabled) return;
                dot.rectTransform.anchoredPosition = new Vector2(anchor.x - 3.5f, 3.5f - anchor.y);
                line.rectTransform.anchoredPosition = new Vector2(anchor.x, -anchor.y);
                line.rectTransform.sizeDelta = new Vector2(distance - 14, 1.5f);
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-delta.y, delta.x) * Mathf.Rad2Deg);
            }

            internal void Remove()
            {
                Object.Destroy(hit.gameObject);
                Object.Destroy(line.gameObject);
                Object.Destroy(dot.gameObject);
            }
        }
    }
}
