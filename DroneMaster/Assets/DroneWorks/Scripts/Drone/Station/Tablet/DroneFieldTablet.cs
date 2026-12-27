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
        private readonly List<int> stored = new();
        private int nextNumber = 1;
        private FirstPersonWalk player;
        private Transform workbench;
        private UIManager ui;
        private DronePilot pilot;
        private HQLaunchSite launchSite;
        private DroneTabletView view;
        private bool fabricating;
        private bool choosing;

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
            view = new DroneTabletView(GetComponent<Canvas>(), workbench, stored, Fabricate, OpenStorage, Deploy, Back);
            ui.ConfigureTablet(view.Tablet, hq);
            DroneStationScreen.Attach(ui, view);
            pilot = DronePilot.Attach(ui);
            DroneCardHover.Attach(ui);
        }

        // TestPlayer remains the sole dispatcher for Tab, Esc and world interactions.
        internal bool HandleInput(bool tab, bool cancel, bool interact, bool consoleOpen)
        {
            if (tab)
            {
                if (ui.IsDroneActive) Close();
                else
                {
                    view.SetPrompt(false);
                    player.enabled = false;
                    HideDialog();
                    ui.SetTabletOpen(true);
                }
                return true;
            }

            if (ui.IsDroneActive || fabricating)
            {
                // Pilot handles Esc in LateUpdate and leaves the selector open.
                if (cancel && !pilot.ActiveDrone) Back();
                return true;
            }

            bool near = !consoleOpen && player.isActiveAndEnabled && FacingTable();
            view.SetPrompt(near);
            if (!near || !interact) return false;

            player.enabled = false;
            view.SetPrompt(false);
            fabricating = true;
            view.ShowProduction();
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
            int number = nextNumber++;
            stored.Add(number);
            view.UpdateStock();
            view.ShowCompletion(number);
        }

        private void OpenStorage()
        {
            if (!ui.IsDroneActive || pilot.ActiveDrone || choosing) return;
            choosing = ui.TabletModalOpen = true;
            view.ShowStorage();
        }

        private void Deploy(int number)
        {
            if (!choosing || !stored.Contains(number) || pilot.ActiveDrone) return;
            if (!launchSite.TryGetPose(out var pose))
            {
                view.ShowError("본부 상공에 빈자리가 없습니다. 다른 드론을 이동한 후 다시 시도하세요.");
                return;
            }
            if (!pilot.TryDeploy(number, pose))
            {
                view.ShowError("배치할 수 없습니다. 드론은 저장소에 보관됩니다.");
                return;
            }

            // Commit only after the motor has been created and control has transferred.
            stored.Remove(number);
            view.UpdateStock();
            HideDialog();
        }

        private void Back()
        {
            if (choosing) HideDialog();
            else Close();
        }

        private void HideDialog()
        {
            fabricating = choosing = ui.TabletModalOpen = false;
            view.HideDialog();
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        }

        private void Close()
        {
            HideDialog();
            ui.SetTabletOpen(false);
            player.enabled = true;
        }

        private void OnDestroy() => view?.Dispose();
    }
}
