using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DroneMaster.Station
{
    [RequireComponent(typeof(Button))]
    public sealed class DroneHomeCard : MonoBehaviour, IPointerMoveHandler
    {
        [SerializeField] private Image panel, topEdge, dots, keycap;
        [SerializeField] private RawImage illustration;
        [SerializeField] private Texture2D idleIcon, activeIcon;
        [SerializeField] private Sprite outlineKey, filledKey;
        [SerializeField] private TMP_Text shortcut, title;
        [SerializeField] private GameObject arrow;

        private static readonly Color32 Mint = new(119, 241, 210, 255);
        private static readonly Color32 White = new(242, 245, 247, 255);
        private DroneStationHome home;
        private int index;
        private bool highlighted;

        internal void Bind(DroneStationHome owner, int slot)
        {
            home = owner;
            index = slot;
            GetComponent<Button>().onClick.AddListener(() => home.Choose(index));
        }

        // Only actual pointer motion can take focus away from keyboard navigation.
        public void OnPointerMove(PointerEventData data)
        {
            if (home && !highlighted && !data.dragging) home.Focus(index);
        }

        internal void Highlight(bool active)
        {
            highlighted = active;
            panel.color = active ? new Color32(18, 32, 31, 255) : new Color32(22, 27, 32, 255);
            topEdge.color = active ? Mint : new Color32(58, 68, 77, 255);
            topEdge.rectTransform.sizeDelta = new Vector2(0, active ? 4 : 2);
            dots.color = active ? new Color32(38, 62, 57, 255) : new Color32(49, 57, 63, 255);
            illustration.texture = active ? activeIcon : idleIcon;
            keycap.sprite = active ? filledKey : outlineKey;
            keycap.color = active ? Mint : new Color32(104, 115, 123, 255);
            shortcut.color = active ? new Color32(16, 20, 24, 255) : White;
            title.color = active ? Mint : White;
            arrow.SetActive(active);
        }
    }
}
