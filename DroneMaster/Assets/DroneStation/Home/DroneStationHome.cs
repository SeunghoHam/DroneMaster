using DroneMaster.Flight;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DroneMaster.Station
{
    // A sibling of the selector. DroneContent owns visibility and reserves the existing header.
    public sealed class DroneStationHome : MonoBehaviour
    {
        [SerializeField] private GameObject menu;
        [SerializeField] private RectTransform layout;
        [SerializeField] private DroneHomeCard[] cards;

        private const int Control = 2;
        private DroneStationScreen selector;
        private DronePilot pilot;
        private int selected;
        private int closedFrame = -1;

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
                var prefab = Resources.Load<DroneStationHome>("DroneStationHome");
                if (prefab) Instantiate(prefab, ui.DroneContent, false);
                return;
            }
        }

        private void Start()
        {
            // The selector and the pilot are spawned by independent sceneLoaded callbacks.
            selector = transform.parent.GetComponentInChildren<DroneStationScreen>(true);
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (root.TryGetComponent(out pilot)) break;
            if (!selector || !pilot)
            {
                gameObject.SetActive(false);
                return;
            }

            for (int i = 0; i < cards.Length; i++) cards[i].Bind(this, i);
            OpenHome();
        }

        private void OnEnable()
        {
            // Flight Esc closes and reopens DroneContent in a single frame. Keep the selector
            // in that case. A fresh Tab from the watch station always starts at the home menu.
            if (selector && closedFrame != Time.frameCount) OpenHome();
        }

        private void OnDisable() => closedFrame = Time.frameCount;

        private void OnRectTransformDimensionsChange()
        {
            if (!layout) return;
            var area = ((RectTransform)transform).rect;
            var design = layout.sizeDelta;
            layout.localScale = Vector3.one * Mathf.Min(area.width / design.x, area.height / design.y);
        }

        private void OpenHome()
        {
            // Pause favorite shortcuts without disabling the pilot's children (the actual fleet).
            pilot.enabled = false;
            selector.gameObject.SetActive(false);
            menu.SetActive(true);
            OnRectTransformDimensionsChange();
            Focus(Control);
        }

        internal void Focus(int index)
        {
            selected = index;
            for (int i = 0; i < cards.Length; i++) cards[i].Highlight(i == index);
        }

        internal void Choose(int index)
        {
            if (!menu.activeSelf) return;
            Focus(index);
            // Production and research are menu entries only until their screens are available.
            if (index != Control) return;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            menu.SetActive(false);
            selector.gameObject.SetActive(true);
            pilot.enabled = true;
        }

        private void Update()
        {
            if (!menu.activeSelf) return;
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.f1Key.wasPressedThisFrame) Choose(0);
            else if (keys.f2Key.wasPressedThisFrame) Choose(1);
            else if (keys.f3Key.wasPressedThisFrame) Choose(Control);
            else if (keys.leftArrowKey.wasPressedThisFrame) Focus((selected + cards.Length - 1) % cards.Length);
            else if (keys.rightArrowKey.wasPressedThisFrame) Focus((selected + 1) % cards.Length);
            else if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) Choose(selected);
        }
    }
}
