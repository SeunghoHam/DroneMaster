using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WarSim.Radar
{
    /// <summary>
    /// 월드의 RadarTrackable을 레이더 화면의 점으로 변환한다.
    /// 스윕이 대상의 방위를 지나가는 순간에만 점이 갱신된다(실제 회전식 레이더 방식).
    /// </summary>
    public class RadarController : MonoBehaviour
    {
        [Header("월드 ↔ 화면 매핑")]
        private UIManager uiManager;
        RadarNetwork network;
        RadarEchoLayer echoes;
        [SerializeField, Tooltip("비워두면 UIManager의 Radar Origin 사용")] Transform observerOverride;
        public Transform Observer
        {
            get => observerOverride ? observerOverride : uiManager ? uiManager.RadarOrigin : null;
            set => observerOverride = value;
        }
        [SerializeField] RectTransform plotArea;           // 점들이 놓이는 영역 (중심 앵커, 크기 = 레이더 지름)
        [SerializeField] RadarSweep sweep;
        [SerializeField] RadarBlip blipPrefab;
        [SerializeField, Min(1f)] float displayRangeMeters = 1000f;     // 화면 최대 거리 링에 대응하는 실제 거리
        [SerializeField, Range(0.5f, 1f)] float plotRadiusNormalized = 0.92f; // Radar_RangeRings의 최대 링 위치
        [SerializeField] float northOffsetDeg = 0f;        // 월드 +Z가 화면 위쪽이 아닐 때 보정
        [SerializeField] RawImage noiseImage;
        [SerializeField] Image[] alertSectors = new Image[4];
        [SerializeField, Min(0f)] float noiseScrollSpeed = 0.15f;

        [Header("탐지 성능")]
        [SerializeField, Min(1f), Tooltip("반사면적 1㎡ 대상의 최대 탐지거리(m)")]
        float referenceRangeMeters = 800f;

        [Header("재밍 / EMP")]
        [SerializeField, Range(0f, 40f), Tooltip("잡음 바닥 상승량(dB). 사거리는 10^(-dB/40)배로 줄어든다.")]
        float jammingDb = 0f;
        [SerializeField] float maxJitterPixels = 12f;      // 재밍이 최대일 때 점 위치 흔들림

        readonly Dictionary<RadarTrackable, RadarBlip> blips = new Dictionary<RadarTrackable, RadarBlip>();
        readonly List<RadarTrackable> stale = new List<RadarTrackable>();

        public float DisplayRangeMeters { get => network ? network.DisplayRange(Observer) : displayRangeMeters; internal set => displayRangeMeters = Mathf.Max(1f, value); }
        public float JammingDb { get => jammingDb; set => jammingDb = Mathf.Clamp(value, 0f, 40f); }
        public float RangeScale => Mathf.Pow(10f, -jammingDb / 40f);

        private void OnEnable()
        {
            uiManager = GetComponentInParent<UIManager>();
            network = GetComponentInParent<RadarNetwork>();
            echoes = plotArea ? plotArea.GetComponent<RadarEchoLayer>() : null;
        }

        public void Initialize(RectTransform area, RadarSweep radarSweep, RadarBlip blipTemplate,
            RawImage noise, Image[] sectors, float rangeMeters)
        {
            plotArea = area;
            sweep = radarSweep;
            blipPrefab = blipTemplate;
            noiseImage = noise;
            alertSectors = sectors;
            DisplayRangeMeters = rangeMeters;
        }

        public void SetSectorAlert(int directionIndex, Color color, float alpha = 0.6f)
        {
            if (alertSectors == null || directionIndex < 0 || directionIndex >= alertSectors.Length) return;
            Image sector = alertSectors[directionIndex];
            if (sector == null) return;
            color.a = Mathf.Clamp01(alpha);
            sector.color = color;
        }

        public void ClearSectorAlert(int directionIndex)
        {
            if (alertSectors == null || directionIndex < 0 || directionIndex >= alertSectors.Length) return;
            if (alertSectors[directionIndex] != null)
            {
                Color color = alertSectors[directionIndex].color;
                color.a = 0f;
                alertSectors[directionIndex].color = color;
            }
        }

        /// <summary>레이더 방정식: R ∝ (σ)^(1/4), 잡음이 S_min을 올리면 R ∝ S_min^(-1/4).</summary>
        public float DetectionRange(float crossSection) =>
            referenceRangeMeters * Mathf.Pow(Mathf.Max(crossSection, 0.0001f), 0.25f) * RangeScale;

        // The instrument bar remains visible while the sweep panel is inactive.
        public int? CountTargetsInRange()
        {
            if (!uiManager) uiManager = GetComponentInParent<UIManager>(true);
            if (!network) network = GetComponentInParent<RadarNetwork>(true);
            if (!echoes && plotArea) echoes = plotArea.GetComponent<RadarEchoLayer>();
            Transform origin = Observer;
            if (!origin) return null;
            int count = 0;
            if (network && echoes)
            {
                var sensor = RadarNetwork.SensorFor(origin);
                return sensor ? sensor.Contacts.Count : 0;
            }
            Vector3 center = origin.position;
            foreach (var target in RadarTrackable.All)
            {
                if (!target) continue;
                Vector3 delta = target.transform.position - center;
                delta.y = 0;
                if (InRange(delta.magnitude, target)) count++;
            }
            return count;
        }

        private bool InRange(float distance, RadarTrackable target) =>
            distance <= displayRangeMeters && distance <= DetectionRange(target.crossSection);

        void LateUpdate()
        {
            if (network && echoes) jammingDb = network.JammingDb;
            UpdateNoise();
            Transform origin = Observer;
            if (network && echoes && sweep)
            {
                var sensor = RadarNetwork.SensorFor(origin);
                sweep.SetAngle((sensor ? sensor.Angle : 0) + northOffsetDeg);
                echoes.Display(sensor, plotRadiusNormalized, northOffsetDeg);
                return;
            }
            if (!origin || !plotArea || !sweep || !blipPrefab) return;

            float plotRadiusPx = plotArea.rect.width * 0.5f * plotRadiusNormalized;
            Vector3 o = origin.position;

            foreach (var t in RadarTrackable.All)
            {
                if (!t) continue;

                Vector3 d = t.transform.position - o;
                d.y = 0f;
                float dist = d.magnitude;
                float bearing = Mathf.Repeat(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + northOffsetDeg, 360f);

                if (!sweep.Crossed(bearing)) continue;                       // 스윕이 지나갈 때만 갱신
                if (!InRange(dist, t)) continue;

                float rad = bearing * Mathf.Deg2Rad;
                Vector2 pos = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * (dist / displayRangeMeters * plotRadiusPx);
                pos += Random.insideUnitCircle * (maxJitterPixels * jammingDb / 40f);

                Vector3 v = t.Velocity; v.y = 0f;
                Vector3 outward = dist > 0.01f ? d / dist : Vector3.zero;
                float radialSpeed = Vector3.Dot(v, outward);
                float heading = Mathf.Repeat(Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg + northOffsetDeg, 360f);

                GetBlip(t).Ping(pos, radialSpeed, v.magnitude, heading, sweep.SecondsPerRevolution);
            }

            Cleanup();
        }

        void UpdateNoise()
        {
            if (!noiseImage) return;
            Color tint = noiseImage.color;
            tint.a = Mathf.Clamp01(jammingDb / 40f);
            noiseImage.color = tint;
            if (jammingDb > 0f)
            {
                Rect uv = noiseImage.uvRect;
                uv.position += Vector2.one * (Time.deltaTime * noiseScrollSpeed * jammingDb / 40f);
                noiseImage.uvRect = uv;
            }
        }

        RadarBlip GetBlip(RadarTrackable t)
        {
            if (!blips.TryGetValue(t, out var b) || !b)
            {
                b = Instantiate(blipPrefab, plotArea);
                b.gameObject.SetActive(true);
                blips[t] = b;
            }
            return b;
        }

        void Cleanup()
        {
            stale.Clear();
            foreach (var kv in blips)
                if (!kv.Key || !kv.Value || (kv.Value.IsFaded && !RadarTrackable.All.Contains(kv.Key)))
                    stale.Add(kv.Key);

            foreach (var k in stale)
            {
                if (blips.TryGetValue(k, out var b) && b) Destroy(b.gameObject);
                blips.Remove(k);
            }
        }
    }
}
