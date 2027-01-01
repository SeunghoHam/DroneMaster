using System.Collections.Generic;
using DroneMaster.Flight;
using DroneMaster.HQWalkthrough;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace DroneMaster.Station
{
    // One inventory for this visit to the test map. Stored units have no GameObject or feed.
    internal sealed class DroneFieldTablet : MonoBehaviour
    {
        private readonly List<StoredDrone> stored = new();
        private int nextStockKey;
        private int deployedFrame = -1;
        private FieldStation station;
        private int nextNumber = 1;
        private FirstPersonWalk player;
        private Transform workbench;
        private UIManager ui;
        private DronePilot pilot;
        private HQLaunchSite launchSite;
        private DroneTabletView view;
        private bool fabricating;

        internal static bool IsTestMap(Scene scene) => scene.path == "Assets/Scenes/RiftOutpost_Test.unity";

        internal static DroneFieldTablet Create(FirstPersonWalk walker)
        {
            var hq = walker.transform.parent;
            var root = new GameObject("Drone operations", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(root, walker.gameObject.scene);
            var session = root.AddComponent<DroneFieldTablet>();
            session.Initialize(walker, hq);
            return session;
        }

        private void Initialize(FirstPersonWalk walker, Transform hq)
        {
            player = walker;
            workbench = hq.Find("04   |   Workshop/Fabrication/FabricationTable/Table_Touch");
            launchSite = new HQLaunchSite(hq);
            ui = gameObject.AddComponent<UIManager>();
            view = new DroneTabletView(GetComponent<Canvas>(), workbench, Fabricate, Close);
            ui.ConfigureTablet(view.Tablet, hq);
            var screen = DroneStationScreen.Attach(ui, view);
            pilot = DronePilot.Attach(ui);
            pilot.TabletFont = view.Font;
            station = new FieldStation(ui, screen, pilot, view.Font, stored, Deploy, Close);
            screen.Field = station;
            pilot.FavoriteSource = station.Favorite;
        }

        // TestPlayer remains the sole dispatcher for Tab, Esc and world interactions.
        internal bool HandleInput(bool tab, bool cancel, bool interact, bool consoleOpen)
        {
            if (ui.IsDroneActive)
            {
                station.Input(tab, cancel);
                return true;
            }
            if (fabricating && cancel) { Close(); return true; }
            if (tab)
            {
                view.SetPrompt(false);
                player.enabled = false;
                HideDialog();
                ui.SetTabletOpen(true);
                return true;
            }
            if (fabricating) return true;

            bool near = !consoleOpen && player.isActiveAndEnabled && FacingTable();
            view.SetPrompt(near);
            if (!near || !interact) return false;

            player.enabled = false;
            view.SetPrompt(false);
            fabricating = true;
            view.ShowProduction(stored.Count);
            return true;
        }

        private bool FacingTable()
        {
            if (!workbench || !workbench.gameObject.activeInHierarchy || !player.eyes) return false;
            Vector3 local = workbench.InverseTransformPoint(player.eyes.position);
            if (Mathf.Abs(local.x) > 1.65f || local.z < -2.2f || local.z > -.45f) return false;
            Vector3 surface = workbench.TransformPoint(Mathf.Clamp(local.x, -.85f, .85f), .945f, 0f);
            return Vector3.Dot(player.eyes.forward, (surface - player.eyes.position).normalized) > .65f;
        }

        private void Fabricate()
        {
            if (!fabricating) return;
            stored.Add(new StoredDrone(++nextStockKey, "Standard Drone"));
            view.ShowCompletion(stored.Count);
        }

        private string Deploy(StoredDrone unit)
        {
            if (deployedFrame == Time.frameCount || !ui.IsDroneActive || pilot.InFlight ||
                !station.InStorage || !stored.Contains(unit)) return null;
            deployedFrame = Time.frameCount;
            if (!launchSite.TryGetPose(out var pose))
                return "본부 상공에 빈자리가 없습니다.";

            int candidate = nextNumber;
            foreach (var live in DroneStationSource.Active)
                if (live && live.gameObject.scene == gameObject.scene)
                    candidate = Mathf.Max(candidate, live.Number + 1);
            if (!pilot.TryDeploy(candidate, pose)) return "배치 실패 · 재고가 유지됩니다.";

            stored.Remove(unit);
            nextNumber = candidate + 1;
            station.Deployed(candidate);
            return null;
        }

        private void HideDialog()
        {
            fabricating = false;
            view.HideDialog();
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        }

        private void Close()
        {
            HideDialog();
            ui.SetTabletOpen(false);
            player.enabled = true;
        }

        private void OnDestroy()
        {
            station?.Dispose();
            view?.Dispose();
        }
    }
}
