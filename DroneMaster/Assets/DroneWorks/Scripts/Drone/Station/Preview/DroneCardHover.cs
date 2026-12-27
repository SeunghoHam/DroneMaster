using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DroneMaster.Station
{
    // Resolve pointer events after the pilot (-30) and before the station assigns tiles (-20).
    [DefaultExecutionOrder(-25)]
    internal sealed class DroneCardHover : MonoBehaviour
    {
        private UIManager manager;
        private DroneStationScreen station;
        private ScrollRect roster;
        private DronePreviewPopup popup;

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
                if (!root.TryGetComponent(out UIManager ui)) continue;
                Attach(ui);
                break;
            }
        }

        internal static void Attach(UIManager ui)
        {
            var host = new GameObject("DroneCardHover");
            SceneManager.MoveGameObjectToScene(host, ui.gameObject.scene);
            host.AddComponent<DroneCardHover>().manager = ui;
        }

        private void Start()
        {
            station = manager.GetComponentInChildren<DroneStationScreen>(true);
            if (station) roster = station.GetComponentInChildren<ScrollRect>(true);
            if (!roster) enabled = false;
        }

        private void LateUpdate()
        {
            var mouse = Mouse.current;
            var card = HoveredCard(mouse);
            if (!card)
            {
                Hide();
                return;
            }

            if (!popup)
            {
                var go = new GameObject("DronePreviewPopup", typeof(RectTransform));
                go.transform.SetParent(transform, false);
                popup = go.AddComponent<DronePreviewPopup>();
                popup.Initialize(manager, roster.content);
            }
            popup.Show(card, mouse.position.ReadValue());
        }

        private DroneStationItem HoveredCard(Mouse mouse)
        {
            if (!station || !station.isActiveAndEnabled || manager.TabletModalOpen || mouse == null || !EventSystem.current ||
                EventSystem.current.currentInputModule is not InputSystemUIInputModule input) return null;

            var hit = input.GetLastRaycastResult(mouse.deviceId).gameObject;
            if (!hit) return null;
            var card = hit.GetComponentInParent<DroneStationItem>();
            if (!card || card.transform.parent != roster.content) return null;

            // Cancel only the card's original tile preview. Tile hover, selection and stars
            // still belong to the station; the popup never receives pointer events.
            station.EndPreview(card);
            // A click may have handed control to the pilot while the last raycast still hits this card.
            if (mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame ||
                Cursor.lockState == CursorLockMode.Locked) return null;
            return ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) == card.gameObject ? card : null;
        }

        private void Hide()
        {
            if (popup && popup.gameObject.activeSelf) popup.gameObject.SetActive(false);
        }

        private void OnDisable() => Hide();
    }
}
