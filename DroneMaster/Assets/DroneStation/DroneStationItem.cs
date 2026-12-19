using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DroneMaster.Station
{
    /// <summary>Shared interactions for a video tile and a roster card. The star owns its own click.</summary>
    public sealed class DroneStationItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Image frame;
        [SerializeField] private Image backing;
        [SerializeField] private TMP_Text number;
        [SerializeField] private Button favorite;
        [SerializeField] private Sprite filledStar;
        [SerializeField] private Sprite outlineStar;
        [SerializeField] private TMP_Text distance;
        [SerializeField] private RawImage video;
        [SerializeField] private GameObject overlay;
        [SerializeField] private GameObject idle;
        [SerializeField] private RectTransform callsign;

        private static readonly Color Mint = new Color32(64, 255, 170, 255);
        private static readonly Color Gold = new Color32(255, 205, 64, 255);
        private static readonly Color White = new Color32(245, 249, 255, 255);
        private static readonly Color PaleBlue = new Color32(167, 215, 249, 255);
        private static readonly Color Navy = new Color32(10, 24, 37, 255);
        private static readonly Color Green = new Color32(0, 42, 33, 255);
        private static readonly Color Rim = new Color32(120, 164, 199, 255);
        private static readonly Color Idle = new Color32(34, 61, 81, 255);

        private DroneStationScreen station;
        private int id = -1;
        private int lastMeters = int.MinValue;
        private bool starred;
        private bool focused;

        public void Bind(DroneStationScreen owner)
        {
            station = owner;
            GetComponent<Button>().onClick.AddListener(() => station.SelectDrone(id));
            favorite.onClick.AddListener(() => station.ToggleFavorite(id));
        }

        public void OnPointerEnter(PointerEventData data)
        {
            if (id > 0 && !data.dragging) station.Preview(this, id);
        }

        public void OnPointerExit(PointerEventData data) => station.EndPreview(this);

        internal void SetTileLayout(int side, bool demo)
        {
            callsign.localScale = Vector3.one * (side == 2 ? 1f : side == 3 ? .86f : .74f);
            // The unpainted test terrain is bright white in the player. Actual feeds keep their own colors.
            video.color = demo ? new Color32(198, 220, 240, 255) : Color.white;
        }

        internal void SetState(int drone, bool isStarred, bool isFocused)
        {
            if (id == drone && starred == isStarred && focused == isFocused) return;
            if (id != drone)
            {
                id = drone;
                if (video)
                {
                    idle.SetActive(drone <= 0);
                    overlay.SetActive(drone > 0);
                    video.enabled = drone > 0;
                    if (drone <= 0) video.texture = null;
                }
                if (drone > 0)
                    number.text = video ? $"DRONE {drone:00}" : drone.ToString("00");
            }
            starred = isStarred;
            focused = isFocused;
            favorite.image.sprite = starred ? filledStar : outlineStar;
            favorite.image.color = starred ? Gold : White;
            frame.color = drone <= 0 ? Idle : focused ? Mint : Rim;
            backing.color = focused ? Green : Navy;
            if (video)
            {
                int inset = focused ? 6 : 2;
                video.rectTransform.offsetMin = Vector2.one * inset;
                video.rectTransform.offsetMax = -Vector2.one * inset;
            }
            else
            {
                number.color = focused ? Mint : White;
                distance.color = focused ? Mint : PaleBlue;
            }
        }

        internal void SetDistance(int meters)
        {
            if (lastMeters == meters) return;
            lastMeters = meters;
            distance.text = meters >= 0 ? $"{meters} m" : "–";
        }

        internal void Display(Texture texture, float aspect)
        {
            if (video.texture != texture) video.texture = texture;
            // Center crop feeds supplied at a different aspect, without stretching the camera image.
            float ratio = aspect * texture.height / texture.width;
            float w = Mathf.Min(1f, ratio);
            float h = Mathf.Min(1f, 1f / ratio);
            var crop = new Rect((1 - w) * .5f, (1 - h) * .5f, w, h);
            if (video.uvRect != crop) video.uvRect = crop;
        }
    }
}
