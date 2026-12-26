using System.Collections.Generic;
using UnityEngine;

namespace DroneMaster.Flight
{
    /// <summary>One shared mesh and material for the fleet. The shader turns the four propellers.</summary>
    internal sealed class DroneAirframe : System.IDisposable
    {
        private readonly Mesh mesh = Build();
        private readonly Material material = new(Resources.Load<Shader>("DroneHull"))
        {
            name = "Drone hull",
            enableInstancing = true
        };

        public void Attach(Transform body)
        {
            var hull = new GameObject("Airframe", typeof(MeshFilter), typeof(MeshRenderer));
            hull.transform.SetParent(body, false);
            hull.GetComponent<MeshFilter>().sharedMesh = mesh;
            hull.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }

        private static Mesh Build()
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color32>();
            var rotors = new List<Vector3>();
            var indices = new List<int>();
            Vector3 rotor = default;
            Color32 carbon = new(31, 40, 53, 0), steel = new(86, 105, 125, 0);
            Color32 white = new(220, 232, 238, 0), amber = new(255, 158, 38, 0);
            Color32 light = new(67, 255, 200, 255), lens = new(15, 57, 85, 0);
            Quaternion flat = Quaternion.identity;

            // Revolve a cross-section around local Y. Each band has its own paint and flat normals.
            void Sweep(Vector3 center, Quaternion rotation, Vector2 radii, int sides,
                       params (float radius, float y, Color32 paint)[] rings)
            {
                Vector3 Edge(int i)
                {
                    float angle = (i + .5f) * (2 * Mathf.PI / sides);
                    return new Vector3(radii.x * Mathf.Cos(angle), 0, radii.y * Mathf.Sin(angle));
                }

                for (int i = 0; i < sides; i++)
                {
                    Vector3 a = Edge(i), b = Edge(i + 1);
                    for (int k = 1; k < rings.Length; k++)
                    {
                        var lo = rings[k - 1];
                        var hi = rings[k];
                        void Vertex(Vector3 edge, float radius, float y)
                        {
                            vertices.Add(center + rotation * (edge * radius + Vector3.up * y));
                            colors.Add(hi.paint);
                            rotors.Add(rotor);
                        }

                        int start = vertices.Count;
                        Vertex(a, lo.radius, lo.y);
                        Vertex(a, hi.radius, hi.y);
                        if (hi.radius > 0) Vertex(b, hi.radius, hi.y);
                        if (lo.radius > 0) Vertex(b, lo.radius, lo.y);
                        indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
                        if (vertices.Count == start + 4)
                        {
                            indices.Add(start); indices.Add(start + 2); indices.Add(start + 3);
                        }
                    }
                }
            }

            void Box(Vector3 center, Vector3 size, Color32 color, float yaw = 0)
            {
                float h = size.y * .5f;
                Sweep(center, Quaternion.Euler(0, yaw, 0), new Vector2(size.x, size.z) * .707107f, 4,
                    (0, -h, color), (1, -h, color), (1, h, color), (0, h, color));
            }

            // Faceted chassis, inset battery, cooling slots and rear status bar.
            Sweep(Vector3.zero, flat, new(.204f, .467f), 8,
                (0, -.138f, carbon), (.76f, -.138f, carbon), (1, -.063f, steel), (1, .043f, carbon),
                (.97f, .058f, steel), (.94f, .102f, white), (.7f, .154f, white), (0, .154f, white));
            Box(new(0, .156f, -.04f), new(.146f, .021f, .37f), carbon);
            Box(new(0, .168f, .10f), new(.145f, .005f, .035f), amber);
            for (int i = 0; i < 4; i++)
                Box(new(0, .17f, -.174f + i * .048f), new(.105f, .01f, .017f), steel);
            Box(new(0, -.004f, -.432f), new(.122f, .033f, .009f), light);

            // Forward gimbal and recessed optical glass.
            Sweep(new(0, -.06f, .415f), Quaternion.Euler(90, 0, 0), Vector2.one, 16,
                (0, -.06f, carbon), (.105f, -.06f, carbon), (.105f, .049f, steel), (.089f, .075f, carbon),
                (.069f, .075f, amber), (.06f, .064f, carbon), (0, .067f, lens));

            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 hub = new(.337f * x, 0, .495f * z);
                Box(hub * .59f, new(.082f, .063f, .50f), carbon, x * z * 34f);
                Box(hub * .53f + Vector3.up * .032f, new(.043f, .01f, .21f), steel, x * z * 34f);
                Sweep(hub, flat, Vector2.one, 24,
                    (.199f, .026f, carbon), (.217f, .026f, carbon), (.217f, .083f, carbon),
                    (.21f, .095f, steel), (.199f, .095f, z > 0 ? white : amber), (.199f, .026f, steel));
                Sweep(hub, flat, Vector2.one, 12,
                    (0, -.066f, carbon), (.052f, -.066f, carbon), (.052f, .07f, steel),
                    (.052f, .086f, light), (.038f, .119f, carbon), (0, .119f, steel));

                // UV0 holds the pivot and direction only for the blades.
                rotor = new(hub.x, hub.z, x * z);
                Box(hub + Vector3.up * .073f, new(.04f, .012f, .369f), carbon);
                for (int tip = -1; tip <= 1; tip += 2)
                    Box(hub + new Vector3(0, .073f, tip * .175f), new(.042f, .014f, .02f), white);
                rotor = default;
            }

            var result = new Mesh { name = "Quadcopter" };
            result.SetVertices(vertices);
            result.SetColors(colors);
            result.SetUVs(0, rotors);
            result.SetTriangles(indices, 0);
            result.RecalculateNormals();
            result.UploadMeshData(true);
            return result;
        }
    }
}
