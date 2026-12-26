using System;
using System.Collections.Generic;
using UnityEngine;

namespace WarSim.Radar
{
    [DisallowMultipleComponent]
    public sealed class RadarNetwork : MonoBehaviour
    {
        public readonly struct Contact
        {
            public readonly Transform Observer, Target;
            public readonly Vector3 WorldPosition;
            public readonly Vector2 OffsetXZ;
            public readonly float TimeSeen, RangeMeters;
            internal readonly int Frame;
            public float Distance => OffsetXZ.magnitude;
            public Contact(Transform observer, Transform target, Vector3 position, Vector2 offset, float range)
            {
                Observer = observer;
                Target = target;
                WorldPosition = position;
                OffsetXZ = offset;
                RangeMeters = range;
                TimeSeen = Time.time;
                Frame = Time.frameCount;
            }
        }
        [SerializeField, Min(.05f)] float tagRefreshSeconds = .25f;
        [SerializeField, Range(0, 40)] float jammingDb;
        public float JammingDb { get => jammingDb; set => jammingDb = Mathf.Clamp(value, 0, 40); }
        public event Action<Contact> Detected;
        public IReadOnlyList<Contact> Contacts => contacts;
        readonly List<Contact> contacts = new();
        readonly Dictionary<string, List<GameObject>> groups = new();
        readonly HashSet<string> invalidTags = new();
        readonly HashSet<string> refreshed = new();
        readonly List<RadarSensor> sensors = new();
        float refreshAt;

        public static RadarSensor SensorFor(Transform observer) =>
            observer && observer.TryGetComponent(out RadarSensor sensor) && sensor.isActiveAndEnabled ? sensor : null;

        public float DisplayRange(Transform observer)
        {
            var sensor = SensorFor(observer);
            return sensor ? sensor.DetectionRange : 0;
        }

        public bool TryGetContact(Transform observer, Transform target, out Contact result)
        {
            result = default;
            var sensor = SensorFor(observer);
            return sensor && sensor.TryGetContact(target, out result);
        }

        void OnDisable()
        {
            sensors.Clear();
            groups.Clear();
            contacts.Clear();
            refreshAt = 0;
        }

        // Each tag is searched only once per refresh, regardless of sensor count.
        internal List<GameObject> Targets(string tagName)
        {
            if (string.IsNullOrWhiteSpace(tagName) || invalidTags.Contains(tagName)) return null;
            if (!groups.TryGetValue(tagName, out var list)) groups[tagName] = list = new();
            if (!refreshed.Add(tagName)) return list;
            list.Clear();
            try { GameObject.FindGameObjectsWithTag(tagName, list); }
            catch (UnityException)
            {
                invalidTags.Add(tagName);
                Debug.LogWarning($"Radar tag '{tagName}' is missing from Tags and Layers.", this);
            }
            return list;
        }

        void Update()
        {
            if (Time.time >= refreshAt || RadarSensor.Revision != revision)
            {
                revision = RadarSensor.Revision;
                refreshed.Clear();
                sensors.Clear();
                sensors.AddRange(RadarSensor.Active);
                foreach (var sensor in sensors)
                    if (sensor && sensor.isActiveAndEnabled) sensor.Refresh(this);
                refreshAt = Time.time + tagRefreshSeconds;
            }

            contacts.Clear();
            float attenuation = Mathf.Pow(10, -jammingDb / 40);
            for (int i = 0; i < sensors.Count; i++)
            {
                var sensor = sensors[i];
                if (!sensor || !sensor.isActiveAndEnabled) continue;
                sensor.Scan(attenuation);
                contacts.AddRange(sensor.Returns);
            }
            for (int i = 0; i < contacts.Count; i++)
                if (contacts[i].Frame == Time.frameCount) Detected?.Invoke(contacts[i]);
        }

        int revision = -1;
    }
}
