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
        private void Layout(bool immediate)
        {
            float dx = immediate ? float.PositiveInfinity : 3100 * Time.unscaledDeltaTime;
            leftX = Mathf.MoveTowards(leftX, leftOpen ? 12 : -320, dx);
            rightX = Mathf.MoveTowards(rightX, selected != 0 ? 412 : -6, dx);
            left.gameObject.SetActive(leftX > -320);
            right.gameObject.SetActive(rightX > -6);
            left.anchoredPosition = new Vector2(leftX, -64);
            right.anchoredPosition = new Vector2(surface.rect.width - rightX, -64);
            if (zoom)
            {
                var size = surface.rect.size;
                float scale = Mathf.Min(size.x / 16, size.y / 9);
                var frame = zoomFeed.rectTransform;
                frame.sizeDelta = new Vector2(16, 9) * scale;
                frame.anchoredPosition = Vector2.Scale(size - frame.sizeDelta, new Vector2(.5f, -.5f));
            }
        }

        private DroneSession OtherPilot(int id)
        {
            var owner = pilot.Authority?.Owner(id);
            return owner != pilot.Session ? owner : null;
        }

        private static Color ReadState(Entry e, out string label, out float? charge)
        {
            var info = e.Source.GetComponent<IDroneTelemetry>();
            charge = info?.BatteryPercent;
            switch (info?.Activity)
            {
                case DroneActivity.Engaged: label = "교전"; return Hex("CE8273");
                case DroneActivity.Searching: label = "탐색"; return Hex("C8A86C");
                case DroneActivity.Normal: label = "정상"; return Hex("95B388");
                default:
                    var motor = e.Source.GetComponentInParent<DroneMotor>();
                    label = motor && motor.IsHoldingPosition ? "위치 유지" :
                        motor && (motor.IsControlled || motor.Speed > .1f) ? "비행" : "대기";
                    return Muted;
            }
        }

        private void UpdateReadings()
        {
            clock.text = DateTime.Now.ToString("HH:mm:ss");
            var hq = manager.RadarOrigin;
            if (hq) coordinates.text = $"HQ     X   {hq.position.x:F1}     Z   {hq.position.z:F1}";
            chart.Sync(roster, selected, pilot, leftOpen ? 325 : 12, selected != 0 ? 412 : 12);
            foreach (var card in cards)
            {
                var entry = card.Entry;
                if (!Valid(entry)) continue;
                var owner = OtherPilot(entry.Number);
                bool chosen = selected == entry.Number;
                var tint = ReadState(entry, out string activity, out var charge);
                card.Background.color = owner != null ? (chosen ? Hex("263A40") : Hex("162125")) : chosen ? Elevated : Dim;
                card.Outline.color = owner != null ? (chosen ? Crew : Hex("506971")) : chosen ? Accent : Line;
                card.Person.enabled = owner != null;
                if (card.Dot)
                {
                    card.Dot.color = tint;
                    continue;
                }
                card.State.text = activity;
                card.State.color = tint;
                card.Name.color = owner != null ? Crew : Muted;
                card.Name.text = owner?.Nickname ?? "Standard Drone";
                card.Name.rectTransform.anchoredPosition = new Vector2(owner != null ? 35 : 13, -32);
                card.Percent.text = charge.HasValue ? $"{charge:F0}%" : "";
                card.Track.enabled = card.Level.enabled = charge.HasValue;
                card.Level.rectTransform.sizeDelta = new Vector2(264 * Mathf.Clamp01((charge ?? 0) / 100), 2);
            }
            var e = feeds.Find(selected);
            if (!Valid(e)) return;
            var peer = OtherPilot(selected);
            bool occupied = peer != null;
            var motor = e.Source.GetComponentInParent<DroneMotor>();
            callsign.text = $"DRONE-{selected:00}";
            zoomTitle.text = callsign.text + "      //      Esc   축소";
            state.color = ReadState(e, out string label, out var power);
            state.text = label;
            person.sprite = skin.Sprite(occupied ? "person" : "pilot");
            occupant.color = person.color = occupied ? Crew : Accent;
            operatorBar.color = occupied ? Hex("1A2A2F") : Elevated;
            occupant.text = occupied ? "관전 가능   /   " + peer.Nickname : "조종 가능";
            flightButton.color = occupied ? Blue : Active;
            actionText.text = occupied ? "관전" : "직접 조종";
            actionIcon.sprite = skin.Sprite(occupied ? "watch" : "pilot");
            var p = e.Position;
            distance.text = hq ? $"{Vector3.Distance(p, hq.position):F1} m" : "미연결";
            altitude.text = $"{p.y:F1} m";
            speed.text = motor ? $"{motor.Speed:F1} m/s" : "미연결";
            position.text = $"{p.x:F1} m     /     {p.z:F1} m";
            battery.text = power.HasValue ? $"{power:F0}%" : "미연결";
        }

        private void HideFeeds()
        {
            popup.gameObject.SetActive(false);
            live.texture = hoverFeed.texture = zoomFeed.texture = Texture2D.blackTexture;
            feeds.Hide();
            manager.BeginDroneFrame();
        }

        private Texture Render(Entry entry, RawImage view)
        {
            if (entry.Source.Texture)
            {
                manager.UseDroneFeed(entry.Source.Texture);
                return entry.Source.Texture;
            }
            int width = Mathf.CeilToInt(view.rectTransform.rect.width * view.rectTransform.lossyScale.x);
            return feeds.ShowPreview(entry, 16f / 9f, width, true);
        }

        private void UpdateFeeds()
        {
            manager.BeginDroneFrame();
            feeds.BeginFrame();
            var main = zoom ? zoomFeed : live;
            var e = feeds.Find(selected);
            if (Valid(e)) main.texture = Render(e, main);

            var over = feeds.Find(preview);
            var mouse = Mouse.current;
            bool show = mouse != null && !Busy && !zoom && !InStorage && leftOpen && Valid(over);
            popup.gameObject.SetActive(show);
            if (show)
            {
                var pt = mouse.position.ReadValue();
                RectTransformUtility.ScreenPointToLocalPointInRectangle(surface, pt, null, out var cursor);
                popup.anchoredPosition = new Vector2(
                    Mathf.Clamp(cursor.x, 0, surface.rect.width - popup.rect.width),
                    Mathf.Clamp(cursor.y + popup.rect.height, popup.rect.height - surface.rect.height, 0));
                hoverTitle.text = $"DRONE-{preview:00}      //      LIVE";
                hoverFeed.texture = over == e ? main.texture : Render(over, hoverFeed);
            }
            else hoverFeed.texture = Texture2D.blackTexture;
            feeds.EndFrame();
        }
    }
}
