using System.Collections.Generic;
using DroneMaster.Flight;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RiftReachRecast
{
    // Scene-local overrides. Slot 0 and all quality settings remain as authored.
    [DefaultExecutionOrder(540)]
    public sealed class RecastCameras : MonoBehaviour
    {
        public int flightRenderer = -1;
        public int monitorRenderer = -1;
        public Volume exterior;
        public bool ambientOcclusion = true;
        public bool motionBlur;
        private readonly HashSet<Camera> configured = new();
        private Camera[] cameras = new Camera[32];
        private Camera flight, room, chart, scope;
        private bool resumeChart, resumeScope;
        private DronePilot pilot;
        private UIManager tablet;
        private RecastAtmosphere atmosphere;
        private MotionBlur blur;
        private Quaternion last;
        private bool covered;
        private int roomMask;
        private CameraClearFlags clear;
        private bool roomPost;
        private UniversalAdditionalCameraData roomData, mainData;
        private bool usePC;

        void Start()
        {
            pilot = FindAnyObjectByType<DronePilot>();
            tablet = FindAnyObjectByType<UIManager>();
            atmosphere = FindAnyObjectByType<RecastAtmosphere>();
            var walk = FindAnyObjectByType<DroneMaster.HQWalkthrough.FirstPersonWalk>();
            if (walk && walk.eyes && walk.eyes.TryGetComponent(out room))
            {
                roomData = room.GetUniversalAdditionalCameraData();
                // Only the wall's auxiliary outputs. Map and radar logic continue to tick.
                var hq = walk.transform.parent;
                var mapMount = hq.Find("HQ Map/Map Camera");
                var radarMount = hq.Find("HQ Radar/Radar Camera");
                if (mapMount) chart = mapMount.GetComponent<Camera>();
                if (radarMount) scope = radarMount.GetComponent<Camera>();
            }
            usePC = GraphicsSettings.currentRenderPipeline &&
                GraphicsSettings.currentRenderPipeline.name == "PC_RPAsset";
            if (exterior && exterior.sharedProfile) exterior.profile.TryGet(out blur);
        }

        void CoverRoom(bool hide)
        {
            if (!room || hide == covered) return;
            if (hide)
            {
                roomMask = room.cullingMask;
                clear = room.clearFlags;
                roomPost = roomData.renderPostProcessing;
                resumeChart = chart && chart.enabled;
                resumeScope = scope && scope.enabled;
            }
            // Preserve an output camera for uGUI, but avoid the room's draw and shadow passes.
            covered = hide;
            if (chart && resumeChart) chart.enabled = !hide;
            if (scope && resumeScope) scope.enabled = !hide;
            room.cullingMask = hide ? 0 : roomMask;
            room.clearFlags = hide ? CameraClearFlags.SolidColor : clear;
            roomData.renderPostProcessing = !hide && roomPost;
            if (usePC) roomData.SetRenderer(hide ? monitorRenderer : -1);
        }

        void OnDisable()
        {
            CoverRoom(false);
            configured.Clear();
        }

        void Configure(Camera cam)
        {
            if (!cam || cam.gameObject.scene != gameObject.scene || cam.cameraType != CameraType.Game) return;
            if (cam.name == "FlightCamera")
            {
                flight = cam;
                if (atmosphere) atmosphere.primaryOverride = cam;
                mainData = cam.GetUniversalAdditionalCameraData();
                mainData.requiresColorOption = CameraOverrideOption.Off;
                mainData.requiresDepthOption = CameraOverrideOption.On;
                mainData.renderPostProcessing = true;
                mainData.volumeLayerMask = 1 << exterior.gameObject.layer;
                if (usePC) mainData.SetRenderer(ambientOcclusion ? flightRenderer : monitorRenderer);
                last = cam.transform.rotation;
            }
            else if (cam == chart || cam == scope || cam.name.StartsWith("Station preview ",System.StringComparison.Ordinal) ||
                     cam.GetComponentInParent<CCTVMonitor>())
            {
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = false;
                data.requiresColorOption = data.requiresDepthOption = CameraOverrideOption.Off;
                data.renderShadows = false;
                if (usePC) data.SetRenderer(monitorRenderer);
            }
        }

        void LateUpdate()
        {
            CoverRoom(tablet && tablet.IsDroneActive);
            if (Camera.allCamerasCount > cameras.Length)
                cameras = new Camera[Camera.allCamerasCount + 8];
            int count = Camera.GetAllCameras(cameras);
            for (int i=0; i<count; i++)
                if (configured.Add(cameras[i])) Configure(cameras[i]);

            if (!blur || (!motionBlur && !blur.active)) return;
            float amount = 0f;
            if (motionBlur && flight && flight.isActiveAndEnabled && pilot && pilot.ActiveDrone &&
                (Keyboard.current == null || !Keyboard.current.leftAltKey.isPressed))
            {
                var tr = flight.transform;
                var m = Mouse.current;
                bool aiming = m != null && (m.leftButton.isPressed || m.rightButton.isPressed);
                var velocity = pilot.ActiveDrone.GetComponent<Rigidbody>().linearVelocity;
                float forward = Vector3.Dot(velocity, tr.forward);
                float turn = Quaternion.Angle(last, tr.rotation) / Mathf.Max(.001f, Time.deltaTime);
                if (!aiming && forward > 16f && Mathf.Abs(velocity.y) < 2f &&
                    forward > velocity.magnitude * .94f && turn < 22f &&
                    !Physics.Raycast(tr.position, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
                    amount = .085f * Mathf.InverseLerp(16f, 29f, forward) * (1f - turn / 22f);
                last = tr.rotation;
            }
            blur.intensity.value = Mathf.MoveTowards(blur.intensity.value,amount,Time.deltaTime*(amount > 0f ? .26f : 2.7f));
            blur.active = blur.intensity.value > .001f;
        }
    }
}
