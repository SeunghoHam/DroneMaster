using System;
using System.Collections.Generic;
using DroneMaster.Flight;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Entry = DroneMaster.Station.DroneStationFeeds.Entry;

namespace DroneMaster.Station
{
    internal sealed class StoredDrone
    {
        public readonly int Key;
        public readonly string Model;
        public readonly string[] Parts;

        public StoredDrone(int key, string model, params string[] parts)
        {
            Key = key;
            Model = model;
            Parts = Array.FindAll(parts, x => !string.IsNullOrWhiteSpace(x));
        }
    }

    // Optional game telemetry. A missing provider does not imply a battery reading or mission.
    public enum DroneActivity { Normal, Searching, Engaged }
    public interface IDroneTelemetry
    {
        DroneActivity Activity { get; }
        float? BatteryPercent { get; }
    }

    internal sealed partial class FieldStation : IDisposable
    {
        private sealed class Preferences
        {
            internal readonly List<int> Stars = new();
            internal int Side = 2;
        }

        private readonly UIManager manager;
        private readonly DroneStationScreen screen;
        private readonly DronePilot pilot;
        private readonly IReadOnlyList<StoredDrone> stock;
        private readonly Func<StoredDrone, string> deploy;
        private readonly Action close;
        private readonly DroneStationFeeds feeds;
        private readonly StationOpening opening;
        private readonly StationSkin skin;
        private readonly RectTransform surface;
        private readonly FieldChart chart;
        private readonly Dictionary<DroneSession, Preferences> personal = new();
        private readonly List<Entry> roster = new();
        private readonly Dictionary<int, Queue<string>> log = new();
        private Preferences prefs = new();
        private DroneSession identity;
        private int selected, preview, blocked = -1, lastRequest = -1;
        private bool leftOpen, zoom;
        private float opened, nextRead;
        private int unavailable;
        private float checkAvailability;
        internal bool InStorage { get; private set; }
        internal bool Busy => opening.Active || blocked == Time.frameCount || !manager.IsDroneActive || pilot.InFlight;
        internal int Selection => selected;
        internal bool IsExpanded => zoom;

        internal FieldStation(UIManager ui, DroneStationScreen station, DronePilot pilot, TMP_FontAsset font,
            IReadOnlyList<StoredDrone> stock, Func<StoredDrone, string> deploy, Action close)
        {
            this.manager = ui;
            this.pilot = pilot;
            this.screen = station;
            this.stock = stock;
            this.deploy = deploy;
            this.close = close;
            skin = new StationSkin(font);
            feeds = new DroneStationFeeds(station.transform);
            surface = Stretch(skin.Rect(station.transform, "Field selection", 0, 0, 0, 0));
            chart = new FieldChart(skin, surface, ui.RadarOrigin, Select, Request, () => !Busy && !zoom && !InStorage);
            BuildView();
            opening = new StationOpening(station.transform);
            ui.DroneModeChanged += OnOpen;
            pilot.FlightChanged += OnFlight;
        }

        private void Guard()
        {
            blocked = Time.frameCount;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        }

        private void OnOpen(bool open)
        {
            Guard();
            opening.Cancel();
            preview = 0;
            SetZoom(false);
            HideFeeds();
            leftOpen = true;
            InStorage = false;
            Select(0);
            screen.transform.localScale = Vector3.one;
            ((RectTransform)screen.transform).anchoredPosition = Vector2.zero;
            if (!open) return;
            surface.gameObject.SetActive(true);
            Refresh(true);
            chart.Reset();
            scroll.verticalNormalizedPosition = 1f;
            Layout(true);
            opened = Time.unscaledTime;
            opening.Play();
            Lift();
        }

        private void Lift()
        {
            var tr = (RectTransform)screen.transform;
            float t = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - opened) / .70f);
            tr.anchoredPosition = Vector2.down * (1f - t) * tr.rect.height;
            tr.localScale = Vector3.one * Mathf.Lerp(.88f, 1f, t);
        }

        internal void Input(bool tab, bool cancel)
        {
            if (blocked == Time.frameCount) return;
            if (opening.Active)
            {
                if (cancel) close();
                return;
            }
            if (pilot.InFlight)
            {
                if (cancel) pilot.LeaveFlight();
                else if (tab) close();
                return;
            }
            if (zoom)
            {
                if (cancel) SetZoom(false);
                return;
            }
            if (cancel) { close(); return; }
            if (tab) { TogglePanel(); return; }
            if (InStorage) return;
            Refresh();
            if (pilot.HandleFieldShortcuts()) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            bool up = kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame;
            bool down = kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame;
            if ((up || down) && roster.Count > 0)
            {
                int i = roster.IndexOf(feeds.Find(selected));
                int next = i < 0 ? (up ? roster.Count - 1 : 0) : (i + (up ? -1 : 1) + roster.Count) % roster.Count;
                leftOpen = true;
                Select(roster[next].Number);
                Guard();
            }
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                Request(selected);
        }

        private void OnFlight()
        {
            Guard();
            preview = 0;
            HideFeeds();
            SetZoom(false);
            if (pilot.InFlight)
            {
                InStorage = false;
                Refresh();
                Select(pilot.CurrentId);
                Record(pilot.CurrentId, pilot.IsSpectating ? "관전 시작" : "조종 시작");
            }
            else if (manager.IsDroneActive)
            {
                Record(selected, "목록 복귀");
                Refresh();
                nextRead = 0;
                Layout(true);
            }
            surface.gameObject.SetActive(!pilot.InFlight);
        }

        private void Record(int id, string action)
        {
            if (id <= 0) return;
            if (!log.TryGetValue(id, out var lines)) log.Add(id, lines = new Queue<string>());
            if (lines.Count >= 9) lines.Dequeue();
            lines.Enqueue($"{DateTime.Now:HH:mm:ss}    DRONE-{id:00}    {action}");
            if (selected == id) logText.text = string.Join("\n", lines);
        }

        private bool Valid(Entry e) => e != null && e.Source && e.Source.gameObject.scene == screen.gameObject.scene &&
            DronePilot.Available(e.Source);

        private void Refresh(bool force = false)
        {
            bool changed = feeds.Refresh();
            if (identity != pilot.Session && pilot.Session != null)
            {
                identity = pilot.Session;
                if (!personal.TryGetValue(identity, out prefs)) personal.Add(identity, prefs = new Preferences());
                Select(0);
                log.Clear();
                force = true;
            }
            // Disabling a motor without disabling its source does not bump the registry revision.
            if (!changed && !force && Time.unscaledTime >= checkAvailability)
            {
                checkAvailability = Time.unscaledTime + .2f;
                int count = 0;
                foreach (var e in feeds.Entries) if (!Valid(e)) ++count;
                changed = count != unavailable;
                if (!changed)
                    foreach (var e in roster)
                        if (!Valid(e)) { changed = true; break; }
            }
            if (!changed && !force) return;
            roster.Clear();
            prefs.Stars.RemoveAll(id => !Valid(feeds.Find(id)));
            foreach (var id in prefs.Stars) roster.Add(feeds.Find(id));
            foreach (var e in feeds.Entries)
                if (Valid(e) && !prefs.Stars.Contains(e.Number)) roster.Add(e);
            unavailable = feeds.Entries.Count - roster.Count;
            if (!Valid(feeds.Find(selected))) Select(0);
            preview = 0;
            RebuildRows();
            UpdateTabs();
            nextRead = 0;
        }

        internal void Select(int id)
        {
            var e = feeds.Find(id);
            if (id != 0 && (!Valid(e) || InStorage)) return;
            if (selected != id)
            {
                selected = id;
                screen.PublishFieldSelection(e?.Source);
                logText.text = log.TryGetValue(id, out var lines) ? string.Join("\n", lines) : "";
                nextRead = 0;
                HideFeeds();
                if (id == 0) { preview = 0; SetZoom(false); }
                else if (!pilot.InFlight) Record(id, "기체 선택");
            }
            if (id == 0) return;
            int i = roster.IndexOf(e);
            if (i >= 0) ScrollTo(i);
            chart.Focus(e.Position);
        }

        private void Request(int id)
        {
            if (Busy || zoom || InStorage || pilot.Session?.PendingId > 0 || id <= 0 || lastRequest == Time.frameCount || !Valid(feeds.Find(id))) return;
            lastRequest = Time.frameCount;
            Select(id);
            preview = 0;
            Guard();
            if (!pilot.RequestFlight(id)) Record(id, "연결 불가");
        }

        internal DroneStationSource Favorite(int slot)
        {
            if (slot <= 0 || slot > prefs.Stars.Count) return null;
            var e = feeds.Find(prefs.Stars[slot - 1]);
            return Valid(e) ? e.Source : null;
        }

        internal void Star(int id)
        {
            if (Busy || zoom || InStorage || !Valid(feeds.Find(id))) return;
            if (!prefs.Stars.Remove(id)) prefs.Stars.Add(id);
            Record(id, prefs.Stars.Contains(id) ? "즐겨찾기 추가" : "즐겨찾기 해제");
            Refresh(true);
        }

        private void TogglePanel()
        {
            if (Busy || zoom) return;
            leftOpen = !leftOpen;
            nextRead = 0;
            preview = 0;
            Guard();
        }

        private void Storage(bool enabled)
        {
            if (Busy || zoom || !leftOpen || enabled == InStorage) return;
            Guard();
            if (pilot.Session?.PendingId > 0) pilot.LeaveFlight();
            InStorage = enabled;
            preview = 0;
            Select(0);
            HideFeeds();
            Refresh(true);
            scroll.StopMovement();
            content.anchoredPosition = Vector2.zero;
        }

        private void Place(StoredDrone unit)
        {
            if (Busy || !leftOpen || !InStorage) return;
            Guard();
            string error = deploy(unit);
            if (!string.IsNullOrEmpty(error)) hint.text = error;
        }

        internal void Deployed(int id)
        {
            // Activate has already published the new ID through FlightChanged. At this point
            // the stored unit has been consumed so only the storage counter changes.
            UpdateTabs();
            Record(id, "본부 상공 배치");
            Guard();
        }

        private void SetZoom(bool value)
        {
            if (zoom == value || (value && (Busy || InStorage || selected == 0))) return;
            zoom = value;
            preview = 0;
            enlarged.gameObject.SetActive(zoom);
            HideFeeds();
            Guard();
        }

        internal void Draw()
        {
            if (!manager.IsDroneActive || pilot.InFlight) return;
            if (opening.Active)
            {
                Lift();
                opening.Tick();
                if (!opening.Active) Guard();
            }
            Refresh();
            if (Time.unscaledTime >= nextRead)
            {
                nextRead = Time.unscaledTime + .2f;
                UpdateReadings();
            }
            Layout(false);
            UpdateFeeds();
        }

        public void Dispose()
        {
            if (manager) manager.DroneModeChanged -= OnOpen;
            if (pilot) pilot.FlightChanged -= OnFlight;
            feeds.Dispose();
            chart.Dispose();
        }
    }
}
