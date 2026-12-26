using System;
using System.Collections.Generic;
using UnityEngine;
using Contact = WarSim.Radar.RadarNetwork.Contact;

namespace WarSim.Radar
{
    [DisallowMultipleComponent]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class RadarSensor : MonoBehaviour
    {
        [SerializeField, Min(0), Tooltip("XZ 평면에서의 최대 탐지 거리(m)")]
        float detectionRange = 80;
        [SerializeField, Min(.1f), Tooltip("한 바퀴 회전에 걸리는 시간(초). 작을수록 빠릅니다.")]
        float secondsPerRevolution = 2;
        [SerializeField, Tooltip("탐지할 GameObject의 태그 목록. 자기 자신은 제외합니다.")]
        string[] targetTags = { "BaseCamp", "Drone" };

        public float DetectionRange => Mathf.Max(0, detectionRange);
        public float Period => Mathf.Max(.1f, secondsPerRevolution);
        public float Angle { get; private set; }
        public event Action<Contact> Detected;
        public IReadOnlyList<Contact> Contacts => Returns;
        internal readonly List<Contact> Returns = new();

        internal static readonly List<RadarSensor> Active = new();
        internal static int Revision { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRegistry()
        {
            Active.Clear();
            Revision = 0;
        }

        sealed class Track
        {
            public Vector3 observer, target;
            public Contact last;
        }

        readonly Dictionary<Transform, Track> tracks = new();
        readonly HashSet<Transform> wanted = new();
        readonly List<Transform> removed = new();

        void OnEnable()
        {
            Angle = 0;
            Active.Add(this);
            Revision++;
        }

        void OnDisable()
        {
            Active.Remove(this);
            Revision++;
            tracks.Clear();
            Returns.Clear();
        }

        public bool TryGetContact(Transform target, out Contact result)
        {
            result = default;
            if (!target || !tracks.TryGetValue(target, out var track) ||
                !track.last.Target || Time.time - track.last.TimeSeen >= Period) return false;
            result = track.last;
            return true;
        }

        internal void Refresh(RadarNetwork network)
        {
            wanted.Clear();
            foreach (string tagName in targetTags)
            {
                var list = network.Targets(tagName);
                if (list == null) continue;
                foreach (var obj in list)
                {
                    var target = obj.transform;
                    if (target == transform || !wanted.Add(target) || tracks.ContainsKey(target)) continue;
                    tracks.Add(target, new Track { observer = transform.position, target = target.position });
                }
            }
            removed.Clear();
            foreach (var target in tracks.Keys)
                if (!wanted.Contains(target)) removed.Add(target);
            foreach (var target in removed) tracks.Remove(target);
        }

        static Vector2 XZ(Vector3 v) => new Vector2(v.x, v.z);
        static float Bearing(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;

        // Solve the relative angular crossing, including a moving target and the north seam.
        internal static bool Crossed(float start, float travel, Vector2 before, Vector2 after, out float t)
        {
            t = 0;
            if (travel <= 0) return false;
            float bearing = Bearing(before);
            float relative = travel - Mathf.DeltaAngle(bearing, Bearing(after));
            if (Mathf.Abs(relative) < .00001f) return false;
            float gap = Mathf.Repeat((bearing - start) * Mathf.Sign(relative), 360f);
            if (gap == 0) gap = 360f;
            t = gap / Mathf.Abs(relative);
            return t <= 1f;
        }
        internal void Scan(float attenuation)
        {
            float start = Angle;
            float travel = 360f * Time.deltaTime / Period;
            Angle = Mathf.Repeat(start + travel, 360f);
            float limit = DetectionRange * attenuation;
            Vector3 from = transform.position;
            Returns.Clear();
            foreach (var entry in tracks)
            {
                var target = entry.Key;
                Track track = entry.Value;
                if (!target || !target.gameObject.activeInHierarchy)
                {
                    track.last = default;
                    continue;
                }
                Vector3 to = target.position;
                Vector2 previous = XZ(track.target - track.observer), current = XZ(to - from);
                if (limit > 0 && Crossed(start, travel, previous, current, out float t))
                {
                    Vector2 offset = Vector2.Lerp(previous, current, t);
                    if (offset.sqrMagnitude <= limit * limit)
                        track.last = new Contact(transform, target, Vector3.Lerp(track.target, to, t), offset, limit);
                }
                track.observer = from;
                track.target = to;
                if (track.last.Target && Time.time - track.last.TimeSeen < Period) Returns.Add(track.last);
            }
            for (int i = 0; i < Returns.Count; i++)
                if (Returns[i].Frame == Time.frameCount) Detected?.Invoke(Returns[i]);
        }
    }
}
