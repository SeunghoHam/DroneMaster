using System.Collections.Generic;
using DroneMaster.Station;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace DroneMaster.Flight
{
    // Resolve the flight view before the station assigns its preview slots in LateUpdate.
    [DefaultExecutionOrder(-30)]
    public sealed partial class DronePilot : MonoBehaviour
    {
        private UIManager ui;
        private DroneStationScreen station;
        private DroneAirframe airframe;
        private DroneFlightView view;
        private DroneQuickSwitch picker;
        private DroneStationSource current, previous;
        private bool chase;
        private readonly List<DroneStationSource> fleet = new();
        private static readonly Quaternion FlightPitch = Quaternion.Euler(10f, 0f, 0f);
        private Transform aligningLens;

        private InputActionAsset actions;
        private InputActionMap flight;
        private InputActionMap favoriteMap;
        private readonly InputAction[] favoriteKeys = new InputAction[9];
        private InputAction move, vertical, look, brake, changeView, reset, returnToStation;
        private InputAction quickSwitch, previousDrone, fire;
        private bool reopenStation;
        private int transitionFrame = -1;
        private bool skipMouseDelta;
        private CursorLockMode savedLock;
        private bool savedCursor;

        public DroneMotor ActiveDrone { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path != "Assets/Scenes/DroneWorks.unity") return;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.TryGetComponent(out UIManager manager)) continue;
                Attach(manager);
                return;
            }
        }

        internal static DronePilot Attach(UIManager ui)
        {
            var host = new GameObject("DroneFlight");
            SceneManager.MoveGameObjectToScene(host, ui.gameObject.scene);
            var pilot = host.AddComponent<DronePilot>();
            pilot.ui = ui;
            if (ui.IsFieldTablet) pilot.CreateLocalSession();
            return pilot;
        }

        private void Start()
        {
            // The station also instantiates itself from sceneLoaded, so wait for both callbacks.
            station = ui.GetComponentInChildren<DroneStationScreen>(true);
            var template = Resources.Load<InputActionAsset>("DroneActions");
            if (!station || !template)
            {
                Debug.LogError("Drone flight requires the station and DroneActions.", this);
                enabled = false;
                return;
            }

            actions = Instantiate(template);
            flight = actions.FindActionMap("Drone", true);
            favoriteMap = actions.FindActionMap("DroneFavorites", true);
            for (int i = 0; i < favoriteKeys.Length; i++)
                favoriteKeys[i] = favoriteMap[$"Favorite{i + 1}"];
            if (ui.IsDroneActive) favoriteMap.Enable();
            move = flight["Move"];
            vertical = flight["Vertical"];
            look = flight["Look"];
            brake = flight["Brake"];
            changeView = flight["ChangeView"];
            reset = flight["Reset"];
            returnToStation = flight["ReturnToStation"];
            quickSwitch = flight["QuickSwitch"];
            previousDrone = flight["PreviousDrone"];
            fire = flight["Fire"];

            view = new DroneFlightView(transform, ui.IsFieldTablet, TabletFont);
            picker = DroneQuickSwitch.Create(transform, ui, Transfer);
            if (ui.IsFieldTablet)
            {
                view.BindFieldActions(RequestVacantDrone, ConfirmWatch, CancelWatch);
                UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += PublishCamera;
                InputSystem.onDeviceChange += OnDeviceChange;
            }
            else
            {
                CreateDemoFleet();
                station.DroneSelected += OnSelected;
            }
            ui.DroneModeChanged += OnModeChanged;
        }

        private void CreateDemoFleet()
        {
            // Snapshot the existing demo poses before registering the first real source.
            using var seeds = new DroneStationFeeds(transform);
            seeds.Refresh();
            if (!seeds.IsDemo) return;

            foreach (var seed in seeds.Entries)
            {
                seed.Aim(view.Camera);
                var heading = Quaternion.Euler(0f, view.Camera.transform.eulerAngles.y, 0f);
                // Preserve the overview of each sector until its first flight.
                CreateDrone(seed.Number, new Pose(seed.Position, heading), view.Camera.transform.rotation);
            }
        }

        private DroneStationSource CreateDrone(int number, Pose pose, Quaternion lensRotation)
        {
            airframe ??= new DroneAirframe();
            var go = new GameObject($"Drone {number:00}");
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(pose.position, pose.rotation);
            if (ui.IsFieldTablet) go.tag = "Drone";
            go.AddComponent<BoxCollider>().size = new Vector3(1.14f, .38f, 1.6f);
            go.AddComponent<DroneMotor>();
            airframe.Attach(go.transform);

            var lens = new GameObject("Viewpoint").transform;
            lens.SetParent(go.transform, false);
            lens.localPosition = new Vector3(0f, .02f, .77f);
            lens.rotation = lensRotation;
            var source = go.AddComponent<DroneStationSource>();
            source.Number = number;
            source.Viewpoint = lens;
            fleet.Add(source);
            go.SetActive(true);
            return source;
        }

        internal bool TryDeploy(int number, Pose pose)
        {
            if (number < 1 || !isActiveAndEnabled || !ui || !ui.IsFieldTablet || !ui.IsDroneActive ||
                !station || flight == null || InFlight || Session.PendingId != 0 || !Session.Connected ||
                Authority.IsRegistered(number) || transitionFrame == Time.frameCount) return false;
            foreach (var entry in DroneStationSource.Active)
                if (entry && entry.Number == number && entry.gameObject.scene == gameObject.scene) return false;

            // The storage button is not a station card. Hand off directly after registration.
            var source = CreateDrone(number, pose, pose.rotation * FlightPitch);
            if (Available(source) && Session.RegisterAndAcquireNew(number))
            {
                TrackSource(source);
                Activate(source);
                return true;
            }

            fleet.Remove(source);
            source.gameObject.SetActive(false);
            Destroy(source.gameObject);
            return false;
        }

        private void OnSelected(int number, DroneStationSource source)
        {
            if (!isActiveAndEnabled || ActiveDrone || !ui.IsDroneActive || ui.TabletModalOpen) return;
            // Browsing with the station arrows raises DroneSelected too. Only the card
            // or video button under the pointer transfers control.
            var events = EventSystem.current;
            if (!events || events.currentInputModule is not InputSystemUIInputModule input || Pointer.current == null)
                return;
            var hit = input.GetLastRaycastResult(Pointer.current.deviceId).gameObject;
            var button = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
            if (!button || !button.TryGetComponent<DroneStationItem>(out _)) return;
            Transfer(source);
        }

        internal static bool Available(DroneStationSource source)
        {
            return source && source.isActiveAndEnabled &&
                source.TryGetComponent(out DroneMotor motor) && motor.isActiveAndEnabled;
        }

        private void Transfer(DroneStationSource source)
        {
            if (!Available(source) || !ui.IsDroneActive) return;
            if (Session != null)
            {
                RequestFlight(source.Number);
                return;
            }
            if (ActiveDrone && current == source)
            {
                RestoreFlightCursor();
                return;
            }

            Activate(source);
        }

        private void SaveCursor()
        {
            savedLock = Cursor.lockState;
            savedCursor = Cursor.visible;
        }

        private void Activate(DroneStationSource source)
        {
            bool enteringFlight = !flight.enabled;
            if (!InFlight) SaveCursor();
            if (enteringFlight)
            {
                chase = false;
                flight.Enable();
            }
            else if (Session == null && ActiveDrone) ActiveDrone.ReleaseForSwitch();

            CurrentId = source.Number;
            IsSpectating = false;
            lease = Session?.Lease ?? 0;
            confirmTarget = 0;
            confirmOwner = null;
            // Keep the last two distinct aircraft even when switching via the station.
            if (current != source)
            {
                previous = Available(current) ? current : null;
                current = source;
            }
            ActiveDrone = source.GetComponent<DroneMotor>();
            aligningLens = fleet.Contains(source) ? source.Viewpoint : null;
            ActiveDrone.BeginControl();
            // A card click or favorite key can switch aircraft after this frame's Update.
            if (!enteringFlight || Session == null) ApplyFlightInput(0f);
            RestoreFlightCursor();
            view.Open(source);
            if (chase) view.TogglePerspective();
            if (Session != null)
            {
                NotifyFlightChange();
                return;
            }
            if (station.SelectedNumber != source.Number) station.SelectDrone(source.Number);
            // The hidden station reuses one texture instead of rendering its entire grid.
            foreach (var drone in fleet)
                if (drone) drone.FeedTexture = view.Camera.targetTexture;
        }

        private void RestoreFlightCursor()
        {
            picker.ShowHint(current, previous);
            skipMouseDelta = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            fire.Enable();
        }

        private void Update()
        {
            if (Session != null)
            {
                CheckSources();
                SyncSession();
                if (confirmTarget != 0 || transitionFrame == Time.frameCount ||
                    Keyboard.current?.tabKey.wasPressedThisFrame == true) return;
            }
            if (flight == null || !flight.enabled) return;
            if (!ActiveDrone || !ActiveDrone.isActiveAndEnabled || !view.HasSource)
            {
                StopFlying();
                return;
            }
            if (returnToStation.WasPressedThisFrame()) return;
            if (previousDrone.WasPressedThisFrame() && Available(previous))
            {
                Transfer(previous);
                return;
            }
            if (quickSwitch.WasPressedThisFrame() && !picker.IsOpen)
            {
                fire.Disable();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                picker.Open();
            }
            if (changeView.WasPressedThisFrame())
            {
                chase = !chase;
                view.TogglePerspective();
            }
            if (reset.WasPressedThisFrame() && (Session == null || hostsRoom && Authority.PlayerCount == 1))
            {
                ActiveDrone.ResetToSpawn();
                skipMouseDelta = true;
                return;
            }

            // Only the pointer belongs to the picker. Keyboard flight commands stay live.
            float dx = picker.IsOpen || skipMouseDelta ? 0f : look.ReadValue<Vector2>().x;
            skipMouseDelta = false;
            ApplyFlightInput(dx);
        }

        private void ApplyFlightInput(float dx)
        {
            if (Session != null && !Session.CanControl(CurrentId, lease)) return;
            ActiveDrone.SetInput(move.ReadValue<Vector2>(), vertical.ReadValue<float>(), dx, brake.IsPressed());
        }

        private void OnModeChanged(bool stationVisible)
        {
            if (stationVisible)
            {
                if (isActiveAndEnabled) favoriteMap.Enable();
                return;
            }
            favoriteMap.Disable();
            if (Session == null && !flight.enabled) return;
            // TestPlayer closes the station on both Tab and Esc. For Esc only, restore it
            // after that transition has completed, before either canvas renders.
            reopenStation = !ui.IsFieldTablet && returnToStation.WasPressedThisFrame();
            StopFlying();
        }

        private bool CheckFavoriteKeys()
        {
            for (int i = 0; i < favoriteKeys.Length; i++)
            {
                if (!favoriteKeys[i].WasPressedThisFrame()) continue;
                var source = Session == null ? station.FavoriteAt(i + 1) : FavoriteSource?.Invoke(i + 1);
                if (source && (!ActiveDrone || source != current || picker.IsOpen))
                    Transfer(source);
                return true;
            }
            return false;
        }

        private void LateUpdate()
        {
            if (reopenStation)
            {
                reopenStation = false;
                if (ui && !ui.IsDroneActive) ui.ToggleCanvas();
                return;
            }
            // Run after TestPlayer has resolved Tab/Esc and the station has processed star clicks.
            if (Session != null)
            {
                SyncSession();
                if (!InFlight) return;
                if (IsSpectating)
                {
                    view.FollowSpectator(Session, Authority.Owner(CurrentId));
                    return;
                }
            }
            if (favoriteMap.enabled && !ui.TabletModalOpen && transitionFrame != Time.frameCount &&
                confirmTarget == 0 &&
                !returnToStation.WasPressedThisFrame() &&
                !previousDrone.WasPressedThisFrame()) CheckFavoriteKeys();
            if (!ActiveDrone) return;
            if (Session == null && returnToStation.WasPressedThisFrame())
            {
                StopFlying();
                return;
            }
            // Let the UI process a click released on the same frame as Alt before cancelling.
            if (picker.IsOpen && !quickSwitch.IsPressed()) RestoreFlightCursor();
            // Some station views look almost straight down. Level the gimbal, not the airframe.
            if (aligningLens)
            {
                aligningLens.localRotation = Quaternion.RotateTowards(
                    aligningLens.localRotation, FlightPitch, 140f * Time.deltaTime);
                if (aligningLens.localRotation == FlightPitch) aligningLens = null;
            }
            view.Follow(ActiveDrone);
        }

        private void StopFlying()
        {
            Session?.Release();
            if (!InFlight) return;
            confirmTarget = 0;
            confirmOwner = null;
            flight.Disable();
            if (picker) picker.Hide();
            if (Session == null && ActiveDrone) ActiveDrone.EndControl();
            ActiveDrone = null;
            aligningLens = null;
            CurrentId = 0;
            IsSpectating = false;
            if (Session == null)
                foreach (var drone in fleet)
                    if (drone) drone.FeedTexture = null;
            view.Close();
            Cursor.lockState = savedLock;
            Cursor.visible = savedCursor;
            if (Session != null) NotifyFlightChange();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) StopFlying();
        }

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!isActiveAndEnabled || Session == null) return;
            if (change is not (InputDeviceChange.Removed or InputDeviceChange.Disconnected or InputDeviceChange.Disabled))
                return;
            if ((device is Keyboard && (device == Keyboard.current || Keyboard.current == null)) ||
                (device is Mouse && (device == Mouse.current || Mouse.current == null))) StopFlying();
        }

        private void OnEnable()
        {
            if (favoriteMap != null && ui.IsDroneActive) favoriteMap.Enable();
        }

        private void OnDisable()
        {
            favoriteMap?.Disable();
            reopenStation = false;
            StopFlying();
        }

        private void OnDestroy()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= PublishCamera;
            InputSystem.onDeviceChange -= OnDeviceChange;
            DetachSession();
            if (station) station.DroneSelected -= OnSelected;
            if (ui) ui.DroneModeChanged -= OnModeChanged;
            if (actions) Destroy(actions);
            view?.Dispose();
            airframe?.Dispose();
        }
    }
}
