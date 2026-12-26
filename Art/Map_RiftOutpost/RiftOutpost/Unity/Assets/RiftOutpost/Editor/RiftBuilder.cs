#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RiftOutpost.Editor
{
    /// <summary>에디터에서만 메시와 프리팹을 만들어 저장합니다. 원본 데이터는 빌드에 필요하지 않습니다.</summary>
    public static class RiftBuilder
    {
        private const string Root = "Assets/RiftOutpost";
        private const string Menu = "Tools/Rift Outpost/Build Prefabs";
        private const string Title = "Rift Outpost";

        [MenuItem(Menu, true)]
        private static bool Ready() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

        [MenuItem(Menu)]
        private static void Build()
        {
            var source = Required<TextAsset>(Root + "/Editor/Rift.bytes");
            var mist = Required<Shader>(Root + "/Runtime/RiftMist.shader");
            string pipeline = GraphicsSettings.currentRenderPipeline?.GetType().Name ?? "";
            string shaderName = pipeline.Contains("Universal") ? "Universal Render Pipeline/Lit" :
                pipeline.Contains("HDRender") ? "HDRP/Lit" : "Standard";
            var lit = Shader.Find(shaderName);
            if (lit == null)
                throw new InvalidOperationException("사용 중인 렌더 파이프라인에서 셰이더를 찾을 수 없습니다. " + shaderName);

            using var reader = new BinaryReader(new MemoryStream(source.bytes, false));
            if (reader.ReadString() != "RIFT1")
                throw new InvalidDataException("Rift.bytes 버전을 확인해 주세요.");

            // 텍스처 재임포트가 필요한 경우 프리뷰 씬을 열기 전에 처리합니다.
            foreach (string id in new[] { "Strata_Normal", "Shale_Normal" })
            {
                string path = TexturePath(id);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new FileNotFoundException("법선 맵을 확인해 주세요.", path);
                if (importer.textureType == TextureImporterType.NormalMap && !importer.convertToNormalmap)
                    continue;
                importer.textureType = TextureImporterType.NormalMap;
                importer.convertToNormalmap = false;
                importer.SaveAndReimport();
            }

            string name = "Generated";
            for (int i = 2; AssetDatabase.IsValidFolder(Root + "/" + name); i++)
                name = "Generated_" + i;
            string output = Folder(Root, name);
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var session = new Session(output, preview, lit, mist);
                var valley = session.Create(reader);
                Selection.activeObject = valley;
                EditorGUIUtility.PingObject(valley);
                Debug.Log("Rift Outpost 생성 완료 • " + AssetDatabase.GetAssetPath(valley), valley);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                EditorUtility.ClearProgressBar();
            }
        }

        private static string Folder(string parent, string child)
        {
            string path = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(path) && string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, child)))
                throw new IOException("폴더를 만들 수 없습니다. " + path);
            return path;
        }

        private static T Required<T>(string path) where T : Object
        {
            var item = AssetDatabase.LoadAssetAtPath<T>(path);
            if (item == null) throw new FileNotFoundException("패키지 파일을 찾을 수 없습니다.", path);
            return item;
        }

        private static string TexturePath(string name) => Root + "/Textures/" + name + ".png";
        private static Texture2D Map(string name) => Required<Texture2D>(TexturePath(name));
        private static bool IsMist(string name) => name == "Plume" || name == "Vapor";

        private static int Count(BinaryReader r, int max)
        {
            int n = r.ReadInt32();
            if (n < 0 || n > max) throw new InvalidDataException("항목 개수가 범위를 벗어났습니다.");
            return n;
        }

        private static string Id(BinaryReader r)
        {
            string text = r.ReadString();
            if (text.Length == 0 || text.Length > 128) throw new InvalidDataException("식별자 길이를 확인해 주세요.");
            foreach (char c in text)
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_'))
                    throw new InvalidDataException("식별자로 사용할 수 없는 문자입니다. " + text);
            return text;
        }

        private static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        private sealed class Session
        {
            private readonly Scene stage;
            private readonly Shader lit, mist;
            private readonly string meshDir, prefabDir, matDir;
            private readonly Dictionary<string, Material> materials = new();
            private readonly Dictionary<string, GameObject> prefabs = new();

            public Session(string dir, Scene scene, Shader surface, Shader smoke)
            {
                stage = scene;
                lit = surface;
                mist = smoke;
                meshDir = Folder(dir, "Meshes");
                prefabDir = Folder(dir, "Prefabs");
                matDir = Folder(dir, "Materials");
            }

            private GameObject NewObject(string name)
            {
                var item = new GameObject(name);
                SceneManager.MoveGameObjectToScene(item, stage);
                return item;
            }

            private static GameObject Save(GameObject instance, string path)
            {
                var result = PrefabUtility.SaveAsPrefabAsset(instance, path, out bool success);
                if (!success || result == null) throw new IOException("프리팹 저장 실패 " + path);
                return result;
            }

            // 렌더 파이프라인별로 실제로 존재하는 속성만 설정합니다.
            private static void TextureSlot(Material m, string key, Texture2D tex)
            {
                if (m.HasProperty(key)) m.SetTexture(key, tex);
            }

            private static void ColorSlot(Material m, string key, Color value)
            {
                if (m.HasProperty(key)) m.SetColor(key, value);
            }

            private Material SharedMaterial(string name)
            {
                if (materials.TryGetValue(name, out var existing)) return existing;
                bool plume = IsMist(name);
                var m = new Material(plume ? mist : lit) { name = name, enableInstancing = true };
                if (plume)
                {
                    m.SetTexture("_MainTex", Map("Plume"));
                    m.SetColor("_Color", name == "Plume" ? new Color(1f, .95f, .58f, .52f) :
                        new Color(.90f, .91f, .90f, .46f));
                }
                else
                {
                    string baseName = name switch
                    {
                        "DeepRock" => "Strata", "Scree" => "Shale",
                        "Compound" => "Compound", "Fissure" => "Fissure",
                        "Strata" => "Strata", "Shale" => "Shale",
                        _ => throw new InvalidDataException("알 수 없는 재질입니다. " + name)
                    };
                    Texture2D albedo = Map(baseName);
                    TextureSlot(m, "_BaseMap", albedo);
                    TextureSlot(m, "_MainTex", albedo);
                    TextureSlot(m, "_BaseColorMap", albedo);
                    float lum = name == "DeepRock" ? .65f : name == "Scree" ? .72f : 1f;
                    var tint = new Color(lum, lum, lum, 1f);
                    ColorSlot(m, "_BaseColor", tint);
                    ColorSlot(m, "_Color", tint);
                    float smooth = name == "Compound" ? .38f : .135f;
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                    if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", name == "Compound" ? .38f : 0f);
                    if (baseName == "Strata" || baseName == "Shale")
                    {
                        var normal = Map(baseName + "_Normal");
                        TextureSlot(m, "_BumpMap", normal);
                        TextureSlot(m, "_NormalMap", normal);
                        m.EnableKeyword("_NORMALMAP");
                        if (m.HasProperty("_NormalMap")) m.EnableKeyword("_NORMALMAP_TANGENT_SPACE");
                    }
                    else
                    {
                        var light = name == "Compound" ? Map("Lights") : albedo;
                        float intensity = name == "Compound" ? .95f : .86f;
                        var emission = new Color(intensity, intensity, intensity, 1f);
                        TextureSlot(m, "_EmissionMap", light);
                        ColorSlot(m, "_EmissionColor", emission);
                        m.EnableKeyword("_EMISSION");
                        if (m.HasProperty("_EmissiveColorMap"))
                        {
                            m.SetTexture("_EmissiveColorMap", light);
                            ColorSlot(m, "_EmissiveColor", emission);
                            m.EnableKeyword("_EMISSIVE_COLOR_MAP");
                        }
                        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    }
                }
                AssetDatabase.CreateAsset(m, matDir + "/" + name + ".mat");
                materials.Add(name, m);
                return m;
            }

            private void ReadMesh(BinaryReader r)
            {
                string category = Id(r);
                string name = Id(r);
                if (prefabs.ContainsKey(name)) throw new InvalidDataException("메시 이름이 중복됩니다. " + name);
                byte collision = r.ReadByte();
                if (collision > 4) throw new InvalidDataException("지원하지 않는 충돌 유형입니다.");
                int n = Count(r, 8_000_000);
                if (n < 3 || n * 32L > r.BaseStream.Length - r.BaseStream.Position)
                    throw new InvalidDataException(name);
                var vertices = new Vector3[n];
                var normals = new Vector3[n];
                var uv = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    vertices[i] = V3(r);
                    normals[i] = V3(r);
                    uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                }
                int subCount = Count(r, 64);
                var mesh = new Mesh
                {
                    name = name,
                    indexFormat = n > 65534 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                    vertices = vertices,
                    normals = normals,
                    uv = uv,
                    subMeshCount = subCount
                };
                bool fog = false;
                var slots = new Material[subCount];
                for (int i = 0; i < subCount; i++)
                {
                    string key = Id(r);
                    slots[i] = SharedMaterial(key);
                    fog |= IsMist(key);
                    int count = Count(r, 32_000_000);
                    if (count % 3 != 0 || count * 4L > r.BaseStream.Length - r.BaseStream.Position)
                        throw new InvalidDataException(name);
                    var indices = new int[count];
                    for (int j = 0; j < count; j++)
                    {
                        int index = r.ReadInt32();
                        if ((uint)index >= (uint)n) throw new InvalidDataException(name);
                        indices[j] = index;
                    }
                    mesh.SetTriangles(indices, i, false);
                }
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                AssetDatabase.CreateAsset(mesh, Folder(meshDir, category) + "/" + name + ".asset");
                var item = NewObject(name);
                try
                {
                    item.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = item.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = slots;
                    if (fog)
                    {
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        renderer.receiveShadows = false;
                    }
                    if (collision == 1)
                    {
                        var collider = item.AddComponent<MeshCollider>();
                        collider.convex = false;
                        collider.sharedMesh = mesh;
                    }
                    else if (collision >= 2)
                    {
                        // 이동용 모듈 역시 경량 상자만 제공합니다. 이동 방식은 게임에서 결정합니다.
                        var box = item.AddComponent<BoxCollider>();
                        box.center = mesh.bounds.center;
                        box.size = mesh.bounds.size;
                        box.isTrigger = collision == 3;
                    }
                    string path = Folder(prefabDir, category) + "/" + name + ".prefab";
                    prefabs.Add(name, Save(item, path));
                }
                finally { Object.DestroyImmediate(item); }
            }

            public GameObject Create(BinaryReader r)
            {
                int n = Count(r, 16_384);
                for (int i = 0; i < n; i++)
                {
                    EditorUtility.DisplayProgressBar(Title, "모듈 프리팹 생성", .60f * i / n);
                    ReadMesh(r);
                }

                int count = Count(r, 500_000);
                var area = NewObject("RiftValley");
                var zones = new Dictionary<string, Transform>();
                for (int i = 0; i < count; i++)
                {
                    if ((i & 15) == 0)
                        EditorUtility.DisplayProgressBar(Title, "구역별 모듈 배치", .60f + .39f * i / count);
                    string zone = Id(r), key = Id(r), label = Id(r);
                    if (!zones.TryGetValue(zone, out var group))
                    {
                        group = NewObject(zone).transform;
                        group.SetParent(area.transform, false);
                        zones.Add(zone, group);
                    }
                    if (!prefabs.TryGetValue(key, out var prefab))
                        throw new InvalidDataException("배치할 모듈을 찾을 수 없습니다. " + key);
                    var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage);
                    obj.name = label;
                    var t = obj.transform;
                    t.SetParent(group, false);
                    t.localPosition = V3(r);
                    t.localRotation = Quaternion.Euler(0, r.ReadSingle(), 0);
                    t.localScale = V3(r);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                }
                if (r.ReadString() != "END" || r.BaseStream.Position != r.BaseStream.Length)
                    throw new InvalidDataException("Rift.bytes의 끝을 확인해 주세요.");
                EditorUtility.DisplayProgressBar(Title, "RiftValley 저장", 1f);
                var world = Save(area, prefabDir + "/RiftValley.prefab");
                AssetDatabase.SaveAssets();
                return world;
            }
        }
    }
}
#endif
