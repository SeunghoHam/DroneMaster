using UnityEngine;

namespace DroneMaster.Flight
{
    internal sealed class HQLaunchSite
    {
        private const float HeightAboveRoof = 10f;
        private const float Spacing = 3f;
        private const float Clearance = 1.5f;

        // Center first, then spread over the roof without reaching the surrounding cliffs.
        private static readonly Vector2Int[] Slots =
        {
            new(0, 0),
            new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
            new(1, 1), new(-1, 1), new(1, -1), new(-1, -1),
            new(2, 0), new(-2, 0),
            new(2, 1), new(-2, 1), new(2, -1), new(-2, -1)
        };

        private readonly MeshRenderer roof;

        internal HQLaunchSite(Transform headquarters)
        {
            if (!headquarters) return;
            foreach (var surface in headquarters.GetComponentsInChildren<MeshRenderer>())
            {
                if (surface.name != "Ceiling") continue;
                roof = surface;
                break;
            }
        }

        internal bool TryGetPose(out Pose pose)
        {
            pose = default;
            if (!roof || !roof.gameObject.activeInHierarchy) return false;

            var bounds = roof.bounds;
            Vector3 center = bounds.center;
            center.y = bounds.max.y + HeightAboveRoof;
            // HQ local +Z faces the open valley on RiftOutpost_Test.
            var heading = Quaternion.Euler(0f, roof.transform.eulerAngles.y, 0f);
            for (int level = 0; level < 2; level++)
            {
                foreach (var slot in Slots)
                {
                    var offset = new Vector3(slot.x, level, slot.y) * Spacing;
                    var point = center + heading * offset;
                    if (Physics.CheckSphere(point, Clearance, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                        continue;

                    pose = new Pose(point, heading);
                    return true;
                }
            }
            return false;
        }
    }
}
