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
    public sealed class DronePilot : MonoBehaviour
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
        private int deploymentFrame = -1;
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

            view = new DroneFlightView(transform, ui.IsFieldTablet);
            picker = DroneQuickSwitch.Create(transform, ui, Transfer);
            if (!ui.IsFieldTablet) CreateDemoFleet();
            station.DroneSelected += OnSelected;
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
                !station || flight == null || flight.enabled || ActiveDrone) return false;
            foreach (var entry in DroneStationSource.Active)
                if (entry && entry.Number == number) return false;

            // The storage button is not a station card. Hand off directly after registration.
            var source = CreateDrone(number, pose, pose.rotation * FlightPitch);
            deploymentFrame = Time.frameCount;
            station.RegisterDeployment(number);
            Transfer(source);
            if (ActiveDrone && current == source) return true;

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
            if (ActiveDrone && current == source)
            {
                RestoreFlightCursor();
                return;
            }

            bool enteringFlight = !flight.enabled;
            if (enteringFlight)
            {
                savedLock = Cursor.lockState;
                savedCursor = Cursor.visible;
                chase = false;
                flight.Enable();
            }
            else if (ActiveDrone) ActiveDrone.ReleaseForSwitch();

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
            ApplyFlightInput(0f);
            RestoreFlightCursor();
            view.Open(source);
            if (chase) view.TogglePerspective();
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
            if (reset.WasPressedThisFrame())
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
            if (!flight.enabled) return;
            // TestPlayer closes the station on both Tab and Esc. For Esc only, restore it
            // after that transition has completed, before either canvas renders.
            reopenStation = !ui.IsFieldTablet && returnToStation.WasPressedThisFrame();
            StopFlying();
        }

        private void CheckFavoriteKeys()
        {
            for (int i = 0; i < favoriteKeys.Length; i++)
            {
                if (!favoriteKeys[i].WasPressedThisFrame()) continue;
                var source = station.FavoriteAt(i + 1);
                if (source && (!ActiveDrone || source != current || picker.IsOpen))
                    Transfer(source);
                break;
            }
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
            if (favoriteMap.enabled && !ui.TabletModalOpen && deploymentFrame != Time.frameCount &&
                !returnToStation.WasPressedThisFrame() &&
                !previousDrone.WasPressedThisFrame()) CheckFavoriteKeys();
            if (!ActiveDrone) return;
            if (returnToStation.WasPressedThisFrame())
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
            if (flight == null || !flight.enabled) return;
            flight.Disable();
            if (picker) picker.Hide();
            if (ActiveDrone) ActiveDrone.EndControl();
            ActiveDrone = null;
            aligningLens = null;
            foreach (var drone in fleet)
                if (drone) drone.FeedTexture = null;
            view.Close();
            Cursor.lockState = savedLock;
            Cursor.visible = savedCursor;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) StopFlying();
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
            if (station) station.DroneSelected -= OnSelected;
            if (ui) ui.DroneModeChanged -= OnModeChanged;
            if (actions) Destroy(actions);
            view?.Dispose();
            airframe?.Dispose();
        }
    }
}
