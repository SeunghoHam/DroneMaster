using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DroneMaster.Station
{
    /// <summary>Kit coordinates are relative to the top left of the parent, with positive Y down.</summary>
    internal sealed class StationSkin
    {
        private readonly Dictionary<string, Sprite> sprites = new(StringComparer.Ordinal);
        internal TMP_FontAsset Font { get; }

        internal StationSkin(TMP_FontAsset font)
        {
            // Use the field tablet's runtime Paperlogy atlas. The shared project atlas is static
            // and lacks some Korean labels. Do not modify any font asset on disk.
            Font = font ? font : throw new ArgumentNullException(nameof(font));
            var fallback = TMP_Settings.defaultFontAsset;
            if (fallback && fallback != font && font.atlasPopulationMode != AtlasPopulationMode.Static)
            {
                font.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                if (!font.fallbackFontAssetTable.Contains(fallback))
                    font.fallbackFontAssetTable.Add(fallback);
            }
        }

        internal static Color Hex(string hex)
        {
            if (!string.IsNullOrEmpty(hex) &&
                ColorUtility.TryParseHtmlString(hex[0] == '#' ? hex : "#" + hex, out Color c)) return c;
            throw new ArgumentException("Invalid DroneStation color", nameof(hex));
        }

        internal Sprite Sprite(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (sprites.TryGetValue(key, out var sprite)) return sprite;
            string id = key.StartsWith("ds_", StringComparison.Ordinal) ? key : "ds_" + key;
            sprite = Resources.Load<Sprite>("FieldStation/" + id);
            if (!sprite) Debug.LogError("Missing DroneStation sprite " + id);
            sprites.Add(key, sprite);
            return sprite;
        }

        internal RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.up;
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        internal Image Image(Transform parent, string name, float x, float y, float w, float h,
            Color color, string sprite = null)
        {
            var image = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = Sprite(sprite);
            if (image.sprite && image.sprite.border != Vector4.zero)
                image.type = UnityEngine.UI.Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal TextMeshProUGUI Text(Transform parent, string text, float x, float y, float w, float h,
            float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var label = Rect(parent, "Label", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            label.font = Font;
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = false;
            label.text = text ?? string.Empty;
            return label;
        }

        // Submit belongs exclusively to the tablet input dispatcher. A focused inventory
        // button must never translate an Enter into an implicit deployment.
        private sealed class PointerButton : Button
        {
            public override void OnSubmit(BaseEventData eventData) { }
        }

        internal Button Button(Transform parent, string name, float x, float y, float w, float h,
            Action action, Color color, string sprite = null)
        {
            var image = Image(parent, name, x, y, w, h, color, sprite);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<PointerButton>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.18f, 1.24f, 1.18f);
            colors.pressedColor = new Color(.75f, .82f, .76f);
            colors.fadeDuration = .065f;
            button.colors = colors;
            if (action != null) button.onClick.AddListener(action.Invoke);
            return button;
        }
    }
}
