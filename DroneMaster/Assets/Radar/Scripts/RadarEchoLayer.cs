using UnityEngine;
using UnityEngine.UI;

namespace WarSim.Radar
{
    // One pre-attached graphic renders all returns. No per-target UI instances.
    public sealed class RadarEchoLayer : MaskableGraphic
    {
        RadarSensor sensor;
        float radiusScale, north;
        bool hadContacts;

        public void Display(RadarSensor source, float radius, float offset)
        {
            sensor = source;
            radiusScale = radius;
            north = offset;
            bool visible = source && source.Contacts.Count > 0;
            if (visible || hadContacts) SetVerticesDirty();
            hadContacts = visible;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!sensor) return;
            float range = sensor.DetectionRange;
            if (range <= 0) return;
            Rect rect = rectTransform.rect;
            float radius = Mathf.Min(rect.width, rect.height) * .5f * radiusScale;
            var rotation = Quaternion.Euler(0, 0, -north);
            var hits = sensor.Contacts;
            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                if (!hit.Target || hit.Distance > range || mesh.currentVertCount > 64900) continue;
                Vector2 point = rect.center + (Vector2)(rotation * hit.OffsetXZ) * (radius / range);
                float age = Time.time - hit.TimeSeen;
                float alpha = Mathf.Clamp01(1 - age / sensor.Period);
                float pulse = Mathf.Clamp01(1 - age / .45f);
                float size = Mathf.Max(2.5f, radius * .019f);
                Disc(mesh, point, size * (2.5f + pulse * 2), new Color(1,0,0,alpha), new Color(1,0,0,0));
                Disc(mesh, point, size * (1 + pulse * .55f), new Color(1,.45f,.35f,alpha), new Color(1,.02f,.01f,alpha));
            }
        }

        static void Disc(VertexHelper mesh, Vector2 center, float radius, Color inner, Color outer)
        {
            int n = mesh.currentVertCount;
            mesh.AddVert(center, inner, Vector2.zero);
            for (int i = 0; i <= 16; i++)
            {
                float angle = i * (Mathf.PI / 8);
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, outer, Vector2.zero);
                if (i > 0) mesh.AddTriangle(n, n + i + 1, n + i);
            }
        }
    }
}
