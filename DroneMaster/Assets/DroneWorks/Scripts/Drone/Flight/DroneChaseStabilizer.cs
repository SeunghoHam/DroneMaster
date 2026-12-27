using DroneMaster.Station;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DroneMaster.Flight
{
    // Run after DronePilot (-30) positions its runtime camera, before station previews (-20).
    [DefaultExecutionOrder(-28), DisallowMultipleComponent]
    internal sealed class DroneChaseStabilizer : MonoBehaviour
    {
        private const float HoldTime = .075f;
        private const float EdgeTolerance = .04f;
        private const float RecoveryRate = 16f;
        private const float MaxRecoverySpeed = 8f; // Match the chase arm's extension speed.
        private DronePilot pilot;
        private Camera flightCamera;
        private DroneMotor target;
        private DroneStationSource source;
        private float distance;
        // Hold the closest recent result across short gaps in a wall or terrain seam.
        private readonly (float limit, float dt)[] samples = new (float, float)[20];
        private int next, count;

        // DronePilot registers before scene load and creates its host in sceneLoaded.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= Attach;
            SceneManager.sceneLoaded += Attach;
            AttachToPilots();
        }

        private static void Attach(Scene scene, LoadSceneMode mode)
        {
            AttachToPilots();
        }

        private static void AttachToPilots()
        {
            foreach (var owner in FindObjectsByType<DronePilot>())
            {
                if (!owner.TryGetComponent<DroneChaseStabilizer>(out _))
                    owner.gameObject.AddComponent<DroneChaseStabilizer>().pilot = owner;
            }
        }

        private void Start()
        {
            flightCamera = pilot.GetComponentInChildren<Camera>();
        }

        private void LateUpdate()
        {
            var drone = pilot && pilot.isActiveAndEnabled ? pilot.ActiveDrone : null;
            if (!drone || !flightCamera || !flightCamera.enabled)
            {
                target = null;
                return;
            }

            if (target != drone)
            {
                target = drone;
                source = drone.GetComponent<DroneStationSource>();
                count = 0;
            }

            var lens = flightCamera.transform;
            if (!source || lens.position == source.View.position)
            {
                // FPV tracks its lens exactly. Start the next chase at its own safe distance.
                count = 0;
                return;
            }

            // Follow already casts against the world. Never move the camera past that result.
            Vector3 pivot = drone.transform.position;
            Vector3 offset = lens.position - pivot;
            float limit = offset.magnitude;
            float dt = Time.deltaTime;
            if (count == 0 || limit <= distance)
            {
                // Contact must take effect immediately. Older, longer distances no longer matter.
                distance = limit;
                count = 0;
            }
            else
            {
                float goal = RecoveryTarget(limit);
                float step = (goal - distance) * (1f - Mathf.Exp(-RecoveryRate * dt));
                distance += Mathf.Min(step, MaxRecoverySpeed * dt);
                lens.position = pivot + offset * (distance / limit);
            }

            samples[next] = (limit, dt);
            next = (next + 1) % samples.Length;
            count = Mathf.Min(count + 1, samples.Length);
        }

        private float RecoveryTarget(float limit)
        {
            float farthest = limit;
            float age = 0f;
            int i = next;
            for (int n = 0; n < count && age < HoldTime; n++)
            {
                i = i == 0 ? samples.Length - 1 : i - 1;
                limit = Mathf.Min(limit, samples[i].limit);
                farthest = Mathf.Max(farthest, samples[i].limit);
                age += samples[i].dt;
            }
            // At a grazing edge, alternating hits can vary by a few centimetres.
            // Only suppress this small rebound while the samples actually disagree.
            if (farthest - limit > EdgeTolerance && limit - distance < EdgeTolerance)
                return distance;
            return limit;
        }
    }
}
