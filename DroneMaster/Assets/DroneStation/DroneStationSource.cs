using System.Collections.Generic;
using UnityEngine;

namespace DroneMaster.Station
{
    /// <summary>Enable on a controllable drone. The station never takes ownership of its camera or texture.</summary>
    [DisallowMultipleComponent]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // ResetRegistry handles domain-reload-free play.
    public sealed class DroneStationSource : MonoBehaviour
    {
        [SerializeField, Min(1)] private int number = 1;
        [Tooltip("Optional feed already rendered by the drone. Takes precedence over the camera target.")]
        public RenderTexture FeedTexture;
        [Tooltip("Optional camera. Its target texture is shared read-only when available.")]
        public Camera FeedCamera;
        [Tooltip("Preview pose when no feed is supplied. Defaults to the camera or this drone.")]
        public Transform Viewpoint;

        public int Number
        {
            get => number;
            set
            {
                int next = Mathf.Max(1, value);
                if (next == number) return;
                number = next;
                if (isActiveAndEnabled) Revision++;
            }
        }

        internal RenderTexture Texture => FeedTexture ? FeedTexture : FeedCamera ? FeedCamera.targetTexture : null;
        internal Transform View => Viewpoint ? Viewpoint : FeedCamera ? FeedCamera.transform : transform;

        private static readonly List<DroneStationSource> active = new();
        internal static IReadOnlyList<DroneStationSource> Active => active;
        internal static int Revision { get; private set; }
        internal static bool HasRegistered { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            active.Clear();
            HasRegistered = false;
            Revision = 0;
        }

        private void OnEnable()
        {
            active.Add(this);
            HasRegistered = true;
            Revision++;
        }

        private void OnDisable()
        {
            if (active.Remove(this)) Revision++;
        }

        private void OnValidate()
        {
            number = Mathf.Max(1, number);
            Revision++;
        }
    }
}
