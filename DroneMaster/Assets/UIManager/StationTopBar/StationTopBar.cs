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
            favoriteCount = Mathf.Max(0, totalFavorites);
            columns = Mathf.Max(1, gridColumns);
            rows = Mathf.Max(1, gridRows);
            dirty = true;
        }

        private void OnEnable() => dirty = true;
        private void OnValidate() => dirty = true;

        // TestPlayer가 Update에서 캔버스를 바꾼 뒤 같은 프레임에 표시를 맞춘다.
        private void LateUpdate()
        {
            bool drones = droneCanvas != null && droneCanvas.gameObject.activeSelf;
            if (dirty || showingDrones != drones)
            {
                if (!watchStation || !droneSelect || !statusDot || !statusLabel || !clock || !favorites || !gridSize)
                    return;

                watchStation.SetActive(!drones);
                droneSelect.SetActive(drones);
                showingDrones = drones;
                dirty = false;
                if (drones)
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

            if (drones || !Application.IsPlaying(gameObject) || !clock) return;

            DateTime now = DateTime.Now;
            long second = now.Ticks / TimeSpan.TicksPerSecond;
            if (second == lastSecond) return;
            lastSecond = second;
            clock.text = now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        }
    }
}
