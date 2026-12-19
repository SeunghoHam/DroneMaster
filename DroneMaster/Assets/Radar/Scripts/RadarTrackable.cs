using System.Collections.Generic;
using UnityEngine;

namespace WarSim.Radar
{
    /// <summary>레이더에 잡힐 수 있는 대상(적, 드론 등)에 붙인다.</summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class RadarTrackable : MonoBehaviour
    {
        public static readonly List<RadarTrackable> All = new List<RadarTrackable>();

        [Tooltip("레이더 반사 면적(㎡). 클수록 멀리서도 잡힌다. 탐지거리는 이 값의 4제곱근에 비례.")]
        public float crossSection = 1f;

        [Tooltip("CCTV 시야에 들어왔을 때 위험 경고를 표시합니다.")]
        public bool cctvThreat;

        public Vector3 Velocity { get; private set; }
        Vector3 prevPos;

        void OnEnable() { All.Add(this); prevPos = transform.position; }
        void OnDisable() { All.Remove(this); }

        void LateUpdate()
        {
            if (Time.deltaTime > 0f) Velocity = (transform.position - prevPos) / Time.deltaTime;
            prevPos = transform.position;
        }
    }
}
