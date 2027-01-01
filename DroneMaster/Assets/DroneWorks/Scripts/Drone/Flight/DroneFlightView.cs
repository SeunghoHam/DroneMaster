using System;
using DroneMaster.Station;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DroneMaster.Flight
{
    /// <summary>One full-size feed and overlay shared by every flight.</summary>
    internal sealed class DroneFlightView : IDisposable
    {
        private const float ChaseDistance = 4.6f;
        private readonly RaycastHit[] obstacles = new RaycastHit[12];
        private readonly GameObject overlay;
        private readonly RenderTexture feed;
        private readonly TMP_FontAsset font;
        private readonly TMP_Text callsign, telemetry, controls;
        private TMP_Text watching, question;
        private GameObject prompt, takeControl;
        private DroneSession displayedOwner;
        private DroneMotor watchedMotor;
        private readonly RectTransform horizon;
        private readonly Color32 panel = new(5, 20, 33, 222);
        private readonly Color32 mint = new(75, 255, 181, 255);
        private DroneStationSource source;
        private bool chase;
        private float distance;
        private float nextReading;

        public Camera Camera { get; }
        public bool HasSource => source && source.isActiveAndEnabled;

        public DroneFlightView(Transform parent, bool fieldTablet, TMP_FontAsset tabletFont)
        {
            var mount = new GameObject("FlightCamera");
            mount.transform.SetParent(parent, false);
            Camera = mount.AddComponent<Camera>();
            Camera.enabled = false;
            Camera.nearClipPlane = .045f;
            Camera.cullingMask &= ~(1 << 5);
            Camera.allowHDR = false;
            Camera.allowMSAA = false;
            var format = DroneStationFeeds.FeedFormat(parent);
            feed = new RenderTexture(1, 1, 24, format) { name = "Drone flight" };

            overlay = new GameObject("FlightOverlay", typeof(RectTransform));
            overlay.SetActive(false);
            overlay.transform.SetParent(parent, false);
            var canvas = overlay.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = overlay.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1680f, 945f);
            scaler.matchWidthOrHeight = .5f;
            overlay.AddComponent<GraphicRaycaster>();

            if (fieldTablet && format == RenderTextureFormat.ARGB32)
                Bar("Backdrop", Vector2.zero, Vector2.zero, Vector2.zero, Color.black).anchorMax = Vector2.one;
            // Block clicks from reaching the station beneath the flight surface.
            var video = Rect("FlightFeed", Vector2.zero, Vector2.zero, Vector2.zero);
            video.anchorMax = Vector2.one;
            video.gameObject.AddComponent<RawImage>().texture = feed;
            font = fieldTablet && tabletFont ? tabletFont : Resources.Load<TMP_FontAsset>("Font/Paperlogy-7Bold SDF");

            Vector2 topLeft = new(0, 1), topRight = Vector2.one, bottomRight = new(1, 0);
            callsign = Label("Callsign", topLeft, new(24, -24), 270, "");
            Bar("Signal", topLeft, new(24, -24), new(5, 50), mint);
            Label("Exit", topRight, new(-24, -24), 370,
                fieldTablet ? "ESC   LIST      /      TAB   CLOSE" : "ESC   STATION      /      TAB   CCTV");
            telemetry = Label("Telemetry", Vector2.zero, new(24, 24), 334, "");
            controls = Label("Controls", bottomRight, new(-24, 24), 610,
                "WASD   MOVE      Q / E   ALT      SPACE   BRAKE      Y   VIEW");
            Bar("AimShadow", Vector2.one * .5f, Vector2.zero, new(26, 5), panel);
            Bar("AimShadow", Vector2.one * .5f, Vector2.zero, new(5, 26), panel);
            Bar("Aim", Vector2.one * .5f, Vector2.zero, new(24, 2), Color.white);
            Bar("Aim", Vector2.one * .5f, Vector2.zero, new(2, 24), Color.white);
            horizon = Rect("Horizon", Vector2.one * .5f, Vector2.zero, Vector2.zero);
            foreach (int sign in new[] { -1, 1 })
            {
                var offset = new Vector2(sign * 104, 0);
                Bar("LevelShadow", Vector2.one * .5f, offset, new(62, 5), panel).SetParent(horizon, false);
                Bar("Level", Vector2.one * .5f, offset, new(60, 2), mint).SetParent(horizon, false);
            }
        }

        private RectTransform Rect(string name, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(overlay.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
            return rect;
        }

        private RectTransform Bar(string name, Vector2 anchor, Vector2 offset, Vector2 size, Color color)
        {
            var rect = Rect(name, anchor, offset, size);
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private TMP_Text Label(string name, Vector2 anchor, Vector2 offset, float width, string value)
        {
            var box = Bar(name, anchor, offset, new Vector2(width, 50), panel);
            var text = Rect(name + "Text", Vector2.one * .5f, Vector2.zero, box.sizeDelta);
            text.SetParent(box, false);
            var label = text.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = 19f;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = value;
            return label;
        }

        public void Open(DroneStationSource drone)
        {
            source = drone;
            watchedMotor = null;
            displayedOwner = null;
            controls.transform.parent.gameObject.SetActive(true);
            if (watching) watching.transform.parent.gameObject.SetActive(false);
            if (takeControl) takeControl.SetActive(false);
            DismissConfirmation();
            chase = false;
            nextReading = 0f;
            UpdateLabel();
            ResizeFeed();
            Camera.enabled = true;
            overlay.SetActive(true);
        }

        public void TogglePerspective()
        {
            chase = !chase;
            distance = ChaseDistance;
            UpdateLabel();
        }

        private void UpdateLabel()
        {
            callsign.text = $"DRONE {source.Number:00}    <color=#4BFFB5>{(chase ? "CHASE" : "FPV")}</color>";
            horizon.gameObject.SetActive(!chase);
        }

        private void ResizeFeed()
        {
            int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            if (feed.IsCreated() && feed.width == w && feed.height == h) return;
            Camera.targetTexture = null;
            feed.Release();
            feed.width = w;
            feed.height = h;
            feed.Create();
            Camera.targetTexture = feed;
            Camera.aspect = (float)w / h;
        }

        public void Follow(DroneMotor motor)
        {
            ResizeFeed();
            var body = motor.transform;
            if (chase)
            {
                var orbit = Quaternion.Euler(17f, body.eulerAngles.y, 0f);
                Vector3 back = orbit * Vector3.back;
                float limit = ChaseDistance;
                int hits = Physics.SphereCastNonAlloc(body.position, .14f, back, obstacles,
                    ChaseDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits; i++)
                    if (!obstacles[i].transform.IsChildOf(body))
                        limit = Mathf.Min(limit, obstacles[i].distance);
                distance = Mathf.Min(limit, distance + 8f * Time.deltaTime);
                Camera.transform.SetPositionAndRotation(body.position + back * distance,
                    orbit * Quaternion.Euler(-4f, 0f, 0f));
                Camera.fieldOfView = 54f;
            }
            else
            {
                var lens = source.View;
                Camera.transform.SetPositionAndRotation(lens.position, lens.rotation);
                Camera.fieldOfView = 60f + Mathf.SmoothStep(0f, 9f, motor.Speed / 20f);
                horizon.localRotation = Quaternion.Euler(0, 0, -body.eulerAngles.z);
            }
            UpdateTelemetry(motor);
        }

        private void UpdateTelemetry(DroneMotor motor)
        {
            if (Time.time >= nextReading)
            {
                nextReading = Time.time + .05f;
                telemetry.SetText("<color=#4BFFB5>SPD</color>  {0:1} m/s     <color=#4BFFB5>ALT</color>  {1:1} m",
                    motor.Speed, motor.transform.position.y);
            }
        }

        // Reuse the flight surface, scaler and camera when spectating. No second overlay or feed.
        public void BindFieldActions(Action acquire, Action confirm, Action cancel)
        {
            var bottom = new Vector2(1, 0);
            watching = Label("Watching", bottom, new(-24, 24), 470, "");
            watching.color = new Color32(158, 202, 238, 255);
            watching.richText = false;
            watching.textWrappingMode = TextWrappingModes.NoWrap;
            watching.overflowMode = TextOverflowModes.Ellipsis;
            watching.transform.parent.gameObject.SetActive(false);
            takeControl = ActionButton("Take control", bottom, new(-24, 90), "조종 시작", acquire);
            takeControl.SetActive(false);

            var center = Vector2.one * .5f;
            var card = Bar("Confirm watch", center, Vector2.zero, new Vector2(600, 188), panel);
            prompt = card.gameObject;
            question = Label("Confirm message", center, new(0, 38), 566, "");
            question.transform.parent.SetParent(card, false);
            ActionButton("Cancel watch", center, new(-120, -40), "취소", cancel).transform.SetParent(card, false);
            ActionButton("Confirm spectator", center, new(120, -40), "관전", confirm).transform.SetParent(card, false);
            prompt.SetActive(false);
        }

        private GameObject ActionButton(string name, Vector2 anchor, Vector2 offset, string caption, Action action)
        {
            var text = Label(name, anchor, offset, 212, caption);
            text.color = panel;
            var rect = text.transform.parent;
            var surface = rect.GetComponent<Image>();
            surface.raycastTarget = true;
            surface.color = mint;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = surface;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => action());
            return rect.gameObject;
        }

        public void ConfirmWatch(int from, int to)
        {
            question.text = $"{from:00}호 조종을 끝내고 {to:00}호를 관전할까요?";
            prompt.SetActive(true);
        }

        public void DismissConfirmation()
        {
            if (prompt) prompt.SetActive(false);
        }

        public void Watch(DroneStationSource drone)
        {
            Open(drone);
            controls.transform.parent.gameObject.SetActive(false);
            watching.transform.parent.gameObject.SetActive(true);
            watchedMotor = source.GetComponent<DroneMotor>();
            watching.text = "조종 가능";
            ShowSpectatorLens(false);
        }

        private void ShowSpectatorLens(bool thirdPerson)
        {
            chase = thirdPerson;
            horizon.gameObject.SetActive(!chase);
            callsign.text = $"DRONE {source.Number:00}   <color=#9ECAEE>관전   {(chase ? "CHASE" : "FPV")}</color>";
        }

        public void FollowSpectator(DroneSession session, DroneSession owner)
        {
            ResizeFeed();
            bool received = session.TryGetView(out var pose);
            if (chase != (received && pose.Chase)) ShowSpectatorLens(received && pose.Chase);
            if (received)
            {
                Camera.transform.SetPositionAndRotation(new Vector3(pose.X, pose.Y, pose.Z),
                    new Quaternion(pose.Qx, pose.Qy, pose.Qz, pose.Qw));
                Camera.fieldOfView = pose.Fov;
            }
            else
            {
                // A real onboard view remains available until the pilot sends their first sample.
                var lens = source.View;
                Camera.transform.SetPositionAndRotation(lens.position, lens.rotation);
                Camera.fieldOfView = source.FeedCamera ? source.FeedCamera.fieldOfView : 60f;
            }
            if (!chase) horizon.localRotation = Quaternion.Euler(0, 0, -watchedMotor.transform.eulerAngles.z);
            if (displayedOwner != owner)
            {
                displayedOwner = owner;
                watching.text = owner == null ? "조종 가능" : "조종 중   /   " + owner.Nickname;
            }
            takeControl.SetActive(owner == null && session.PendingId == 0);
            UpdateTelemetry(watchedMotor);
        }

        public void Close()
        {
            source = null;
            watchedMotor = null;
            displayedOwner = null;
            DismissConfirmation();
            if (overlay) overlay.SetActive(false);
            if (Camera)
            {
                Camera.enabled = false;
                Camera.targetTexture = null;
            }
            if (feed) feed.Release();
        }

        public void Dispose()
        {
            Close();
            Object.Destroy(feed);
        }
    }
}
