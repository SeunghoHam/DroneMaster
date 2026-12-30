using System;
using System.Collections.Generic;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace RiftReachRecast.Editor
{
    // Runs once per import on fresh shared visual meshes. Physics subassets are never touched.
    internal static class RecastSurfaceFinish
    {
        internal static void Apply(AssetImportContext ctx, Transform world, RecastMapImporter.Detail detail)
        {
            var patina = WeatherMap();
            ctx.AddObjectToAsset("texture.weather", patina);
            var meshes = new Dictionary<string, Mesh>();
            var water = new HashSet<Vector2Int>();
            var bound = new HashSet<Material>();
            foreach (var filter in world.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                meshes[mesh.name] = mesh;
                if (mesh.name.StartsWith("Runoff_", StringComparison.Ordinal) ||
                    mesh.name.StartsWith("CraterPool_", StringComparison.Ordinal))
                    foreach (var v in mesh.vertices)
                        water.Add(Cell(filter.transform.TransformPoint(v)));

                foreach (var mat in filter.GetComponent<Renderer>().sharedMaterials)
                    if (mat && bound.Add(mat) && mat.HasProperty("_Weather"))
                    {
                        mat.SetTexture("_Weather", patina);
                        mat.SetFloat("_Armor", mat.name == "RR_Armor" ? 1f : 0f);
                    }
            }

            foreach (var pair in meshes)
            {
                var mesh = pair.Value;
                if (pair.Key == "OreVein_LOD0") BakeOreThickness(mesh);
                if (pair.Key == "FarRidge_LOD0") WeatherRidge(mesh);
                if (pair.Key == "BrokenSpan_LOD0") Scatter(mesh, true, 33, Vector3.zero);
                if (!pair.Key.StartsWith("Basin_", StringComparison.Ordinal)) continue;

                // RC06 basin indices are X/Z on a 4x4 grid. Keep all border samples unchanged.
                int x = pair.Key[6] - '0', z = pair.Key[7] - '0';
                var origin = new Vector3(256 * x - 384, 0, 256 * z - 384);
                if (detail != RecastMapImporter.Detail.Low && pair.Key.EndsWith("_LOD0", StringComparison.Ordinal))
                    Scatter(mesh, false, 731 + x + z * 4, origin);

                var p = mesh.vertices;
                var normals = mesh.normals;
                var tangents = mesh.tangents;
                var banks = new Vector2[p.Length];
                for (int i = 0; i < p.Length; ++i)
                {
                    // All rim faces use XZ UVs. Derive dP/dU from the common authored
                    // normal so independent tangent reconstruction cannot split a seam.
                    if (Mathf.Max(Mathf.Abs(p[i].x), Mathf.Abs(p[i].z)) >= 127.999f)
                    {
                        var n = normals[i];
                        var t = new Vector3(n.y, -n.x, 0).normalized;
                        tangents[i] = new Vector4(t.x, t.y, t.z, -1);
                    }
                    if (p[i].y > 8) continue;
                    Vector2Int tile = Cell(origin + p[i]);
                    if (water.Contains(tile) || water.Contains(tile + Vector2Int.left) ||
                        water.Contains(tile + Vector2Int.right) || water.Contains(tile + Vector2Int.up) ||
                        water.Contains(tile + Vector2Int.down)) banks[i].x = 1;
                }
                mesh.tangents = tangents;
                mesh.uv2 = banks;
            }
        }

        static Vector2Int Cell(Vector3 v) => new Vector2Int(Mathf.FloorToInt(v.x * .125f), Mathf.FloorToInt(v.z * .125f));

        // RC06 OreVein slot 1 contains the 24 gold crystals. Slot 0 is their rock base.
        // Measure each face's nearest opposing wall in metres along the inward normal.
        static void BakeOreThickness(Mesh mesh)
        {
            var p = mesh.vertices;
            var t = mesh.GetTriangles(1);
            var data = new Vector2[p.Length];
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = p[t[i]], b = p[t[i + 1]], c = p[t[i + 2]];
                var origin = (a + b + c) / 3;
                var inward = Vector3.Cross(c - a, b - a).normalized;
                float nearest = float.PositiveInfinity;
                for (int j = 0; j < t.Length; j += 3)
                {
                    if (i == j) continue;
                    Vector3 first = p[t[j]], e = p[t[j + 1]] - first, f = p[t[j + 2]] - first;
                    var h = Vector3.Cross(inward, f);
                    float det = Vector3.Dot(e, h);
                    if (det >= -1e-8f) continue;
                    var s = origin - first;
                    float u = Vector3.Dot(s, h) / det;
                    if (u < 0 || u > 1) continue;
                    var q = Vector3.Cross(s, e);
                    float v = Vector3.Dot(inward, q) / det;
                    if (v < 0 || u + v > 1) continue;
                    float distance = Vector3.Dot(f, q) / det;
                    if (distance > .001f && distance < nearest) nearest = distance;
                }
                if (float.IsInfinity(nearest)) continue;
                for (int k = i; k < i + 3; ++k) data[t[k]] += new Vector2(1, nearest);
            }
            for (int i = 0; i < data.Length; ++i)
                if (data[i].x > 0) data[i] = new Vector2(0, data[i].y / data[i].x);
            mesh.uv2 = data;
        }

        // Macro weathering, fracture cavity and two signed slopes. The tile is shared
        // by every surface, including all auxiliary cameras. No procedural loops on the GPU.
        static Texture2D WeatherMap()
        {
            const int size = 256;
            var random = new System.Random(350827);
            float[] values = new float[size * size];
            for (int i = 0; i < values.Length; ++i) values[i] = (float)random.NextDouble();
            float Noise(float x, float y, int cells)
            {
                x *= cells; y *= cells;
                int u = Mathf.FloorToInt(x), v = Mathf.FloorToInt(y), mask = cells - 1;
                float s = Mathf.SmoothStep(0, 1, x - u), t = Mathf.SmoothStep(0, 1, y - v);
                int x0 = u & mask, x1 = (u + 1) & mask, y0 = (v & mask) * size, y1 = ((v + 1) & mask) * size;
                return Mathf.Lerp(Mathf.Lerp(values[y0+x0], values[y0+x1], s), Mathf.Lerp(values[y1+x0], values[y1+x1], s), t);
            }
            var pixels = new Color32[size * size];
            var relief = new float[pixels.Length];
            for (int i = 0; i < pixels.Length; ++i)
            {
                float u = (i % size) / (float)size, v = (i / size) / (float)size;
                float grains = Noise(u, v, 128), silt = Noise(v, u, 32);
                float macro = Noise(u, v, 4) * .55f + Noise(v, u, 8) * .25f + silt * .14f + grains * .06f;
                float vein = Noise(u + .065f * macro, v + .026f * silt, 8) + .08f * grains;
                float crack = Mathf.Clamp01(1 - Mathf.Abs(vein - .55f) * 17) * Mathf.SmoothStep(0, 1, silt * 1.5f);
                pixels[i] = new Color(macro, crack, 0, 0);
                relief[i] = grains * .17f + silt * .32f - .36f * crack;
            }
            for (int i = 0; i < pixels.Length; ++i)
            {
                int x = i % size, y = i / size;
                float H(int a, int b) => relief[((a + x) & (size-1)) + ((b + y) & (size-1)) * size];
                Color packed = pixels[i];
                packed.b = .5f + H(-1, 0) - H(1, 0);
                packed.a = .5f + H(0, -1) - H(0, 1);
                pixels[i] = packed;
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "RR_Weather", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 2
            };
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        // The decorative perimeter has no collision. Deform only high, distant crests,
        // updating normals by the inverse transpose of the same height field.
        static void WeatherRidge(Mesh mesh)
        {
            float Rise(Vector3 v)
            {
                float weight = Mathf.Clamp01((v.y - 95) / 175) *
                    Mathf.Clamp01((Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.z)) - 550) / 240);
                return weight * (76 * (Mathf.PerlinNoise(27 + v.x / 168, 41 + v.z / 168) - .5f)
                    + 30 * (Mathf.PerlinNoise(67 + v.x / 43, 49 + v.z / 43) - .5f));
            }
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            for (int i = 0; i < vertices.Length; ++i)
            {
                var p = vertices[i];
                float dy = Rise(p);
                if (dy == 0) continue;
                Vector3 n = normals[i];
                n.y /= 1f + Rise(p + Vector3.up) - dy;
                n.x -= n.y * (Rise(p + Vector3.right) - dy);
                n.z -= n.y * (Rise(p + Vector3.forward) - dy);
                normals[i] = n.normalized;
                vertices[i].y += dy;
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
        }

        // Embed low-profile gravel along the actual dry faces and broken concrete in
        // both bridge ends. All pieces share the original LOD0 draw and disappear with it.
        static void Scatter(Mesh mesh, bool span, int seed, Vector3 origin)
        {
            var random = new System.Random(seed);
            float Rand() => (float)random.NextDouble();
            var p = new List<Vector3>(mesh.vertices);
            var n = new List<Vector3>(mesh.normals);
            var uv = new List<Vector2>(mesh.uv);
            var tint = new List<Color32>(mesh.colors32);
            var indices = new List<int>(mesh.GetTriangles(0));
            int original = indices.Count;
            for (int t = 0; t < original; t += 3)
            {
                int a = indices[t], b = indices[t+1], c = indices[t+2];
                var center = (p[a] + p[b] + p[c]) / 3;
                var normal = Vector3.Cross(p[b] - p[a], p[c] - p[a]);
                float area = normal.magnitude * .5f;
                normal.Normalize();
                if (span)
                {
                    // Slot 9 is concrete. Stay inside the torn face, clear of rods and cables.
                    if (center.x < 12 || center.y < -.325f || normal.x < .35f || area < .025f ||
                        Mathf.FloorToInt(uv[a].x * 4) != 1 || Mathf.FloorToInt(uv[a].y * 4) != 2) continue;
                }
                else
                {
                    if (normal.y < .86f || center.y < .55f || center.y > 85 || tint[a].a < 152 ||
                        Mathf.Max(Mathf.Abs(center.x), Mathf.Abs(center.z)) > 124) continue;
                    var q = center + origin;
                    if (Rand() > (center.y < 6 ? .24f : .026f) * Mathf.PerlinNoise(60 + q.x * .09f, 50 + q.z * .09f)) continue;
                }
                var axis = (p[b] - p[a]).normalized;
                var side = Vector3.Cross(normal, axis);
                int count = span ? Mathf.CeilToInt(area * 30) : 2 + random.Next(4);
                for (int j = 0; j < count; ++j)
                {
                    float u = .1f + .65f * Rand(), v = .1f + (.8f - u) * Rand();
                    var point = p[a] * (1 - u - v) + p[b] * u + p[c] * v;
                    float radius = span ? .019f + .048f * Rand() : .049f + .149f * Rand();
                    int first = p.Count;
                    float angle = 6.28318f * Rand();
                    float hue = .68f + .31f * Rand();
                    for (int k = 0; k < 6; ++k)
                    {
                        float theta = angle + k * 1.256637f;
                        var dir = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta) * .78f);
                        var edge = axis * dir.x + side * dir.y;
                        bool tip = k == 5;
                        var q = point + radius * (tip ? normal * (.30f + .31f * Rand()) :
                            edge * (.8f + Rand() * .4f) - normal * .07f);
                        p.Add(q);
                        n.Add(tip ? normal : (normal + edge * 1.2f).normalized);
                        var chart = tip ? Vector2.zero : dir;
                        uv.Add(span ? new Vector2(.375f, .625f) + chart * .027f :
                            new Vector2(point.x, point.z) * .17f + chart * (.23f * radius));
                        float tone = tip ? hue : hue * .63f;
                        tint.Add(new Color(tone, tone * .96f, tone * .91f, span ? 0 : .15f));
                    }
                    for (int k = 0; k < 5; ++k)
                    {
                        indices.Add(first + k);
                        indices.Add(first + (k + 1) % 5);
                        indices.Add(first + 5);
                    }
                }
            }
            if (indices.Count == original) return;
            mesh.SetVertices(p);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetColors(tint);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateTangents();
        }
    }
}
