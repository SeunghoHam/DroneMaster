using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace DroneMaster.UI
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class StationTopBar : MonoBehaviour
    {
        [Tooltip("UIManager가 전환하는 드론 화면입니다. 현재 활성 상태를 따라갑니다.")]
        [SerializeField] private Canvas droneCanvas;

        [Header("Watch Station")]
        [SerializeField] private bool online = true;

        [Header("Drone Select")]
        [SerializeField, Min(0)] private int favoriteCount = 4;
        [SerializeField, Min(1)] private int columns = 2;
        [SerializeField, Min(1)] private int rows = 2;

        [Header("UI References")]
        [SerializeField] private GameObject watchStation;
        [SerializeField] private GameObject droneSelect;
        [SerializeField] private Image statusDot;
        [SerializeField] private Text statusLabel;
        [SerializeField] private Text clock;
        [SerializeField] private Text favorites;
        [SerializeField] private Text gridSize;

        private UIManager manager;
        private bool showingDrones;
        private bool dirty;
        private long lastSecond = -1;

        public void SetOnline(bool connected)
        {
            if (online == connected) return;
            online = connected;
            dirty = true;
        }

        public void SetSelection(int totalFavorites, int gridColumns, int gridRows)
        {
            totalFavorites = Mathf.Max(0, totalFavorites);
            gridColumns = Mathf.Max(1, gridColumns);
            gridRows = Mathf.Max(1, gridRows);
            if (favoriteCount == totalFavorites && columns == gridColumns && rows == gridRows) return;
            favoriteCount = totalFavorites;
            columns = gridColumns;
            rows = gridRows;
            dirty = true;
        }

        private void OnEnable()
        {
            manager = GetComponentInParent<UIManager>();
            if (manager) manager.DroneModeChanged += SetMode;
            SetMode(manager ? manager.IsDroneActive : droneCanvas && droneCanvas.gameObject.activeSelf);
        }

        private void OnDisable()
        {
            if (manager) manager.DroneModeChanged -= SetMode;
        }

        private void SetMode(bool drones)
        {
            showingDrones = drones;
            dirty = true;
        }

        private void OnValidate() => dirty = true;

        // TestPlayer가 Update에서 캔버스를 바꾼 뒤 같은 프레임에 표시를 맞춘다.
        private void LateUpdate()
        {
            bool playing = Application.IsPlaying(gameObject);
            if (!playing)
            {
                bool preview = droneCanvas && droneCanvas.gameObject.activeSelf;
                if (preview != showingDrones) SetMode(preview);
            }
            if (dirty)
            {
                if (!watchStation || !droneSelect || !statusDot || !statusLabel || !clock || !favorites || !gridSize)
                    return;

                watchStation.SetActive(!showingDrones);
                droneSelect.SetActive(showingDrones);
                dirty = false;
                if (showingDrones)
                {
                    favorites.text = favoriteCount.ToString("D2", CultureInfo.InvariantCulture);
                    gridSize.text = FormattableString.Invariant($"{columns} × {rows}");
                }
                else
                {
                    statusDot.color = online ? new Color32(63, 249, 183, 255) : new Color32(255, 163, 87, 255);
                    statusLabel.text = online ? "온라인" : "오프라인";
                }
            }

            if (showingDrones || !playing || !clock) return;

            DateTime now = DateTime.Now;
            long second = now.Ticks / TimeSpan.TicksPerSecond;
            if (second == lastSecond) return;
            lastSecond = second;
            clock.text = now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        }
    }
}
