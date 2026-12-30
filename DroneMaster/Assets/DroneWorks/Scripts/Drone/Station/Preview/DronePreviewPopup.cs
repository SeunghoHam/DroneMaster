using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DroneMaster.Station
{
    // The station starts its feed list at -20, and CCTV checks it at -10.
    [DefaultExecutionOrder(-15)]
    internal sealed class DronePreviewPopup : MonoBehaviour
    {
        private const float Aspect = 16f / 9f;
        private const float Width = 432f;
        private const float Height = Width / Aspect;
        private const float Gap = 68f;
        private const float Margin = 12f;
        private static readonly Color32 Mint = new(64, 255, 170, 255);
        private static readonly Color32 Navy = new(5, 20, 34, 235);

        private readonly List<DroneStationItem> cards = new();
        private DroneStationFeeds feeds;
        private UIManager manager;
        private RectTransform content, root, panel, tip;
        private Canvas canvas;
        private RawImage video;
        private TMP_Text label;
        private DroneStationItem current;
        private DroneStationFeeds.Entry entry;
        private RenderTexture shared;

        internal void Initialize(UIManager ui, RectTransform rosterContent)
        {
            manager = ui;
            content = rosterContent;
            feeds = new DroneStationFeeds(transform.parent);
            root = (RectTransform)transform;
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;

            // The popup lives outside the scroll mask, on its own canvas without a raycaster.
            tip = Box("Pointer", root, Vector2.zero, new(16, 16), Mint);
            tip.pivot = Vector2.one * .5f;
            tip.localRotation = Quaternion.Euler(0, 0, 45);
            panel = Box("PreviewFrame", root, Vector2.zero, new(Width + 8, Height + 8), Navy);
            Box("Outline", panel, new(2, 2), new(Width + 4, Height + 4), Mint);
            video = Element<RawImage>("PreviewVideo", panel, new(4, 4), new(Width, Height));
            var badge = Box("Callsign", panel, new(15, Height - 42), new(164, 36), Navy);
            Box("Signal", badge, new(12, 13), new(10, 10), Mint);
            label = Element<TextMeshProUGUI>("DroneNumber", badge, new(32, 0), new(128, 36));
            label.font = Resources.Load<TMP_FontAsset>("Font/Paperlogy-7Bold SDF");
            label.fontSize = 21;
            label.alignment = TextAlignmentOptions.MidlineLeft;
        }

        private static T Element<T>(string name, Transform parent, Vector2 offset, Vector2 size) where T : Graphic
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
            var graphic = rect.gameObject.AddComponent<T>();
            graphic.raycastTarget = false;
            return graphic;
        }

        private static RectTransform Box(string name, Transform parent, Vector2 offset, Vector2 size, Color color)
        {
            var image = Element<UnityEngine.UI.Image>(name, parent, offset, size);
            image.color = color;
            return image.rectTransform;
        }

        internal void Show(DroneStationItem card, Vector2 pointer)
        {
            if (feeds.Refresh() || current != card)
            {
                // Match the station's sorted roster, skipping its inactive template and spare cards.
                content.GetComponentsInChildren(false, cards);
                int index = cards.IndexOf(card);
                if (index < 0 || index >= feeds.Entries.Count)
                {
                    gameObject.SetActive(false);
                    return;
                }
                current = card;
                entry = feeds.Entries[index];
                label.text = $"DRONE {entry.Number:00}";
            }

            if (!gameObject.activeSelf) gameObject.SetActive(true);
            Position(pointer);
            shared = entry.Source ? entry.Source.Texture : null;
            feeds.BeginFrame();
            int pixels = Mathf.Clamp(Mathf.CeilToInt(Width * panel.localScale.x * canvas.scaleFactor),
                manager.IsFieldTablet ? 32 : 352, 864);
            var texture = shared ? shared : feeds.ShowPreview(entry, Aspect, pixels, true);
            feeds.EndFrame();

            video.texture = texture;
            float ratio = Aspect * texture.height / texture.width;
            float w = Mathf.Min(1, ratio), h = Mathf.Min(1, 1 / ratio);
            video.uvRect = new Rect((1 - w) * .5f, (1 - h) * .5f, w, h);
        }

        private void Position(Vector2 pointer)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, pointer, null, out var local);
            var screen = root.rect;
            var cursor = local - screen.min;
            Vector2 size = panel.sizeDelta;
            float scale = Mathf.Clamp01(Mathf.Min((screen.width - 2 * Margin) / size.x,
                (screen.height - 2 * Margin) / size.y));
            panel.localScale = Vector3.one * scale;
            size *= scale;
            float x = Mathf.Clamp(cursor.x - size.x * .5f, Margin, screen.width - size.x - Margin);
            // Keep the preview clear of the number and star even at the bottom of the card.
            var card = (RectTransform)current.transform;
            float cardTop = RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(card.rect.max)).y;
            float y = Mathf.Max(cursor.y + Gap, cardTop / canvas.scaleFactor + Margin);
            bool below = y + size.y > screen.height - Margin;
            if (below) y = Mathf.Max(Margin, cursor.y - Gap - size.y);
            panel.anchoredPosition = new Vector2(x, y);
            tip.anchoredPosition = new Vector2(Mathf.Clamp(cursor.x, x + Margin, x + size.x - Margin),
                below ? y + size.y : y);
        }

        private void LateUpdate()
        {
            if (shared) manager.UseDroneFeed(shared);
        }

        private void OnDisable()
        {
            current = null;
            entry = null;
            shared = null;
            if (video) video.texture = null;
            feeds?.Hide();
        }

        private void OnDestroy() => feeds?.Dispose();
    }
}
