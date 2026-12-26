using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DroneHQ.Editor
{
    // 모델과 배치 정보는 모두 Unity 좌표로 저장됩니다. 런타임에 원본 데이터를 읽지 않습니다.
    public static class HQPrefabBuilder
    {
        private const string PathRoot = "Assets/DroneWorks";
        private const string Menu = "Tools/Drone HQ/Build Prefabs";

        private static string Interior(string kind) => PathRoot + "/" + kind + "/HQ/Interior";

        [MenuItem(Menu, true)]
        private static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Menu)]
        private static void Build()
        {
            var data = AssetDatabase.LoadAssetAtPath<TextAsset>(PathRoot + "/Data/HQ/Editor/DroneHQ.bytes");
            var screen = AssetDatabase.LoadAssetAtPath<Shader>(PathRoot + "/Shaders/HQ/Interior/HQMonitor.shader");
            if (data == null || screen == null)
                throw new InvalidOperationException("Assets/DroneWorks의 HQ 조립 데이터와 모니터 셰이더를 확인해 주세요.");
            var pipeline = GraphicsSettings.currentRenderPipeline;
            var type = pipeline != null ? pipeline.GetType().Name : "";
            string shaderName = type.Contains("Universal") ? "Universal Render Pipeline/Lit" :
                                type.Contains("HDRender") ? "HDRP/Lit" : "Standard";
            var lit = Shader.Find(shaderName);
            if (lit == null)
                throw new InvalidOperationException("사용 중인 렌더 파이프라인에서 셰이더를 찾지 못했습니다. " + shaderName);

            // 한 번에 생성한 메시, 재질과 프리팹은 같은 폴더 번호를 사용합니다.
            var kinds = new[] { "Meshes", "Materials", "Prefabs" };
            string output = "Generated";
            for (int i = 2; Array.Exists(kinds, kind => AssetDatabase.IsValidFolder(Interior(kind) + "/" + output)); i++)
                output = "Generated_" + i;
            foreach (string kind in kinds)
            {
                string parent = Interior(kind);
                if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, output)))
                    throw new IOException("폴더를 만들 수 없습니다. " + parent + "/" + output);
            }

            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                using var r = new BinaryReader(new MemoryStream(data.bytes, false));
                var session = new Session(output, lit, screen, scene);
                GameObject prefab = session.Generate(r);
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
                Debug.Log("Drone HQ 조립 완료 • " + AssetDatabase.GetAssetPath(prefab) +
                          "  |  이 프리팹을 씬에 배치하세요.", prefab);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                EditorUtility.ClearProgressBar();
            }
        }

        private sealed class Session
        {
            private readonly Dictionary<string, Material> materials = new();
            private readonly Dictionary<string, Mesh> meshes = new();
            private readonly Dictionary<string, Material[]> slots = new();
            private readonly Dictionary<string, Vector3> pivots = new();
            private readonly Dictionary<string, GameObject> prefabs = new();
            private readonly string dir;
            private readonly Shader lit, screen;
            private readonly Scene stage;

            public Session(string output, Shader surfaceShader, Shader displayShader, Scene preview)
            {
                dir = output;
                lit = surfaceShader;
                screen = displayShader;
                stage = preview;
            }
            private static Vector3 V3(BinaryReader r) =>
                new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            private static int Count(BinaryReader r, int limit)
            {
                int n = r.ReadInt32();
                if (n < 0 || n > limit) throw new InvalidDataException("DroneHQ.bytes 범위 오류");
                return n;
            }
            private static string Id(BinaryReader r)
            {
                string n = r.ReadString();
                if (n.Length < 1 || n.Length > 64) throw new InvalidDataException();
                foreach (char c in n)
                    if (c != '_' && !char.IsLetterOrDigit(c)) throw new InvalidDataException();
                return n;
            }
            public GameObject Generate(BinaryReader r)
            {
                if (r.ReadString() != "DroneHQ1") throw new InvalidDataException("DroneHQ.bytes 버전 오류");
                int n = Count(r, 128);
                for (int i = 0; i < n; i++) ReadMaterial(r);
                n = Count(r, 128);
                for (int i = 0; i < n; i++)
                {
                    EditorUtility.DisplayProgressBar("Drone HQ", "메시 및 재질 생성", .5f * i / n);
                    ReadMesh(r);
                }
                n = Count(r, 64);
                for (int i = 0; i < n; i++)
                {
                    EditorUtility.DisplayProgressBar("Drone HQ", "프리팹 조립", .5f + .5f * i / n);
                    ReadPrefab(r);
                }
                if (r.ReadString() != "END" || r.BaseStream.Position != r.BaseStream.Length)
                    throw new InvalidDataException("DroneHQ.bytes 파일 끝을 확인하세요.");
                AssetDatabase.SaveAssets();
                GameObject hub = prefabs["DroneHQ"];
                if (hub.GetComponentsInChildren<HQDisplay>(true).Length != 16 ||
                    hub.GetComponentsInChildren<BoxCollider>(true).Length != 25 ||
                    hub.GetComponentInChildren<HQResearch>(true)?.Hologram == null)
                    throw new InvalidDataException("프리팹의 화면, 충돌체 또는 홀로그램 연결을 확인하세요.");
                return hub;
            }
            private void ReadMaterial(BinaryReader r)
            {
                string name = Id(r);
                if (!ColorUtility.TryParseHtmlString("#" + r.ReadString(), out Color color))
                    throw new InvalidDataException("재질 색상 오류");
                float metallic = r.ReadSingle(), roughness = r.ReadSingle(), glow = r.ReadSingle();
                bool display = name.StartsWith("Screen_") || name.StartsWith("Touch_");
                var mat = new Material(display ? screen : lit) { name = name };
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (!display)
                {
                    mat.enableInstancing = true;
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1 - roughness);
                    if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 1 - roughness);
                    if (glow > 0)
                    {
                        mat.EnableKeyword("_EMISSION");
                        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color.linear * glow);
                        if (mat.HasProperty("_EmissiveColor")) mat.SetColor("_EmissiveColor", color.linear * glow);
                        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    }
                }
                AssetDatabase.CreateAsset(mat, Interior("Materials") + "/" + dir + "/" + name + ".mat");
                materials.Add(name, mat);
            }
            private void ReadMesh(BinaryReader r)
            {
                string name = Id(r);
                pivots.Add(name, V3(r));
                int n = Count(r, 65534);
                var v = new Vector3[n];
                var normals = new Vector3[n];
                var uv = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    v[i] = V3(r);
                    normals[i] = V3(r);
                    uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                }
                var mesh = new Mesh { name = name, vertices = v, normals = normals, uv = uv };
                int sub = Count(r, 24);
                mesh.subMeshCount = sub;
                Material[] mats = new Material[sub];
                for (int i = 0; i < sub; i++)
                {
                    mats[i] = materials[Id(r)];
                    int count = Count(r, 1000000);
                    int[] indices = new int[count];
                    for (int j = 0; j < count; j++) indices[j] = r.ReadInt32();
                    mesh.SetTriangles(indices, i, false);
                }
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                // 화면은 기존 사각형 UV를 유지합니다. 발광선과 가동부는 라이트맵 대상에서 제외합니다.
                if (name.StartsWith("Wall_") || name == "Floor" || name.EndsWith("_Body"))
                    Unwrapping.GenerateSecondaryUVSet(mesh);
                AssetDatabase.CreateAsset(mesh, Interior("Meshes") + "/" + dir + "/" + name + ".asset");
                meshes.Add(name, mesh);
                slots.Add(name, mats);
            }
            private void ReadPrefab(BinaryReader r)
            {
                string id = Id(r);
                var root = new GameObject(id);
                SceneManager.MoveGameObjectToScene(root, stage);
                Transform parent = root.transform;
                Vector3 origin = Vector3.zero;
                int count = Count(r, 32);
                for (int j = 0; j < count; j++)
                {
                    string key = Id(r);
                    string label = key == "Research_Touch" ? "Table_Touch" :
                                   key == "Research_Body" ? "Table_Body" : key;
                    if (key == id) label = key + "_Mesh";
                    GameObject obj = new GameObject(label);
                    SceneManager.MoveGameObjectToScene(obj, stage);
                    obj.transform.SetParent(parent, false);
                    obj.transform.localPosition = pivots[key] - origin;
                    obj.AddComponent<MeshFilter>().sharedMesh = meshes[key];
                    var mr = obj.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = slots[key];
                    if (key.EndsWith("_Screen") || key.EndsWith("_Touch"))
                    {
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                        obj.AddComponent<HQDisplay>();
                    }
                    if (key == "Hologram")
                    {
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                    }
                    if (id == "Arm")
                    {
                        parent = obj.transform;
                        origin = pivots[key];
                    }
                }
                count = Count(r, 16);
                for (int j = 0; j < count; j++)
                {
                    BoxCollider box = root.AddComponent<BoxCollider>();
                    box.center = V3(r);
                    box.size = V3(r);
                }
                count = Count(r, 64);
                for (int j = 0; j < count; j++)
                {
                    GameObject asset = prefabs[Id(r)];
                    string label = Id(r);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, stage);
                    instance.name = label;
                    instance.transform.SetParent(root.transform, false);
                    instance.transform.localPosition = V3(r);
                    instance.transform.localRotation = Quaternion.Euler(0f, r.ReadSingle(), 0f);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                    if (label == "Hologram")
                    {
                        var behaviour = root.AddComponent<HQResearch>();
                        using var data = new SerializedObject(behaviour);
                        data.FindProperty("hologram").objectReferenceValue = instance;
                        data.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                var result = PrefabUtility.SaveAsPrefabAsset(root, Interior("Prefabs") + "/" + dir + "/" + id + ".prefab", out bool ok);
                Object.DestroyImmediate(root);
                if (!ok || result == null) throw new IOException("프리팹 저장 실패 " + id);
                prefabs.Add(id, result);
            }
        }
    }
}
