#if UNITY_EDITOR
//using System.Drawing;
using Codice.CM.Triggers;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>MapBaker inspector helpers and a one-click scene setup for the map pipeline.</summary>
[CustomEditor(typeof(MapBaker))]
public class MapBakerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.LabelField("Output Folder", ((MapBaker)target).OutputFolder);
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            if (GUILayout.Button("Bake Map", GUILayout.Height(30f)))
                ((MapBaker)target).Bake();
        }
        if (!Application.isPlaying)
            EditorGUILayout.HelpBox("베이크하려면 먼저 Play 모드로 들어간 뒤 위 버튼을 누르세요.", MessageType.Info);

        if (GUILayout.Button("Fit Map Area to Scene Geometry"))
        {
            Undo.RecordObject(target, "Fit Map Area to Scene Geometry");
            MapSetupTools.FitBaker((MapBaker)target);
            EditorUtility.SetDirty(target);
        }
        if (GUILayout.Button("Install / Repair URP Height Capture Feature"))
            MapSetupTools.InstallHeightFeature();
        EditorGUILayout.HelpBox("URP 카메라 깊이에서 월드 높이를 복원하므로 캡처 대상에 Collider가 필요하지 않습니다.", MessageType.Info);
    }
}

public static class MapSetupTools
{
    const string MaterialPath = "Assets/Maps/Materials/MapDisplay.mat";

    [MenuItem("Tools/Map/Create Map Scene Setup")]
    static void CreateSceneSetup()
    {
        var baker = Object.FindAnyObjectByType<MapBaker>();
        if (baker == null)
        {
            var go = new GameObject("MapBaker");
            Undo.RegisterCreatedObjectUndo(go, "Create Map Baker");
            baker = go.AddComponent<MapBaker>();
        }
        FitBaker(baker);
        InstallHeightFeature();
        CreateMapUI(baker);
        Selection.activeGameObject = baker.gameObject;
        EditorSceneManager.MarkSceneDirty(baker.gameObject.scene);
        Debug.Log("[Map] MapBaker와 지도 UI를 만들었습니다. 씬을 저장한 뒤 Play → Bake Map 순으로 진행하세요.");
    }

    /// <summary>
    /// 씬 범위를 측정해서 MapBaker값 자동설정해줌
    /// </summary>
    /// <param name="baker"></param>
    public static void FitBaker(MapBaker baker)
    {
        var bounds = new Bounds();
        bool hasBounds = false;
        foreach (var terrain in Object.FindObjectsByType<Terrain>())
        {
            if (terrain.terrainData == null) continue;
            var size = terrain.terrainData.size;
            var b = new Bounds(terrain.transform.position + new Vector3(size.x, size.y, size.z) * 0.5f, size);
            Encapsulate(ref bounds, ref hasBounds, b);
        }
        foreach (var renderer in Object.FindObjectsByType<Renderer>())
            if (renderer.enabled && renderer.gameObject.activeInHierarchy) Encapsulate(ref bounds, ref hasBounds, renderer.bounds);
        foreach (var collider in Object.FindObjectsByType<Collider>())
            if (collider.enabled && collider.gameObject.activeInHierarchy) Encapsulate(ref bounds, ref hasBounds, collider.bounds);

        if (!hasBounds)
        {
            Debug.LogWarning("[Map] 씬에서 Terrain, Renderer 또는 Collider를 찾지 못했습니다.");
            return;
        }

        float sizeXZ = Mathf.Max(bounds.size.x, bounds.size.z);
        float margin = Mathf.Max(10f, sizeXZ * 0.02f);
        sizeXZ += margin * 2f;
        baker.originXZ = new Vector2(bounds.center.x - sizeXZ * 0.5f, bounds.center.z - sizeXZ * 0.5f);
        baker.mapSize = sizeXZ;
        baker.topY = bounds.max.y + margin;
        baker.bottomY = bounds.min.y - margin;
        baker.sun = Object.FindAnyObjectByType<Light>();
    }

    /// <summary>
    /// URP렌더러에 MapHeightCaptureFeature 추가
    /// </summary>
    public static void InstallHeightFeature()
    {
        var shader = Shader.Find("Hidden/Map/WorldHeightCapture");
        if (shader == null)
        {
            Debug.LogError("[Map] Hidden/Map/WorldHeightCapture 쉐이더를 찾지 못했습니다.");
            return;
        }

        int installed = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (pipeline == null) continue;
            var rendererDataList = pipeline.rendererDataList;
            for (int i = 0; i < rendererDataList.Length; i++)
            {
                var rendererData = rendererDataList[i];
                if (rendererData == null) continue;
                if (rendererData.TryGetRendererFeature<MapHeightCaptureFeature>(out var existing))
                {
                    existing.CaptureShader = shader;
                    existing.Create();
                    EditorUtility.SetDirty(existing);
                    rendererData.SetDirty();
                    installed++;
                    continue;
                }

                var feature = ScriptableObject.CreateInstance<MapHeightCaptureFeature>();
                feature.name = "Map Height Capture Feature";
                feature.hideFlags = HideFlags.HideInHierarchy;
                feature.CaptureShader = shader;
                AssetDatabase.AddObjectToAsset(feature, rendererData);
                rendererData.rendererFeatures.Add(feature);
                feature.Create();
                rendererData.SetDirty();
                EditorUtility.SetDirty(feature);
                EditorUtility.SetDirty(rendererData);
                installed++;
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log(installed > 0
            ? $"[Map] URP 렌더러 {installed}개에 월드 높이 캡처 기능을 추가했습니다."
            : "[Map] 모든 URP 렌더러에 월드 높이 캡처 기능이 이미 설치되어 있습니다.");
    }

    static void Encapsulate(ref Bounds bounds, ref bool hasBounds, Bounds value)
    {
        if (hasBounds) bounds.Encapsulate(value);
        else { bounds = value; hasBounds = true; }
    }


    /// <summary>
    /// MapCanvas / MapPanel / Content / MapView 생성 
    /// </summary>
    /// <param name="baker"></param>
    static void CreateMapUI(MapBaker baker)
    {
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            /*
            var canvasGo = new GameObject("MapCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(canvasGo, "Create Map Canvas");
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); // 해상도 설정
            */
            Debug.LogError("통합 Monitor Canvas 프리팹을 씬에 추가한 뒤 지도 UI를 생성하세요.");
            return;
        }
        Undo.RecordObject(canvas.transform, "Normalize Map Canvas Scale");
        canvas.transform.localScale = Vector3.one;
        if (Object.FindAnyObjectByType<EventSystem>() == null)
        {
            var eventGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Undo.RegisterCreatedObjectUndo(eventGo, "Create Map Event System");
        }

        var existingPanel = canvas.transform.Find("MapPanel");
        if (existingPanel != null && existingPanel.GetComponent<MapView>() != null)
        {
            var existingRect = existingPanel.GetComponent<RectTransform>();
            existingRect.anchorMin = new Vector2(0.0125f, 0.65556f);
            existingRect.anchorMax = new Vector2(0.33125f, 0.97778f);
            existingRect.pivot = new Vector2(0.5f, 0.5f);
            existingRect.anchoredPosition = Vector2.zero;
            existingRect.sizeDelta = Vector2.zero;
            return;
        }

        // 패널 초기값 설정
        var old = canvas.transform.Find("MapPanel");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        var oldBg = canvas.transform.Find("MapBackground");
        if (oldBg != null) Undo.DestroyObjectImmediate(oldBg.gameObject);

        // 검정 배경: 화면 전체를 덮는 Image (MapPanel보다 먼저 만들어 뒤에 깔리게 함)
        var bgGo = new GameObject("MapBackground", typeof(RectTransform), typeof(Image));
        Undo.RegisterCreatedObjectUndo(bgGo, "Create Map BackGround");
        bgGo.transform.SetParent(canvas.transform, false);

        var bgRect = bgGo.GetComponent<RectTransform>();
        bgRect.anchorMin = new Vector2(0.0125f, 0.65556f);
        bgRect.anchorMax = new Vector2(0.33125f, 0.97778f);
        bgRect.offsetMin = bgRect.offsetMax = Vector2.zero;

        var bgImage = bgGo.GetComponent<Image>();
        bgImage.color = Color.black;
        bgImage.raycastTarget = false;
        

        var panel = new GameObject("MapPanel", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(MapView));
        Undo.RegisterCreatedObjectUndo(panel, "Create Map Panel");
        panel.transform.SetParent(canvas.transform, false);
        var panelRect = panel.GetComponent<RectTransform>();

        panelRect.anchorMin = new Vector2(0.0125f, 0.65556f);
        panelRect.anchorMax = new Vector2(0.33125f, 0.97778f);
        
        //panelRect.pivot = new Vector2(1f, 1f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        //panelRect.anchoredPosition = new Vector2(-24f, -24f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = Vector2.zero;
        var background = panel.GetComponent<Image>();
        background.color = new Color(0, 0, 0, 0.01f);
        background.raycastTarget = true;

        // Content 부분
        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(RawImage));
        Undo.RegisterCreatedObjectUndo(contentGo, "Create Map Content");
        contentGo.transform.SetParent(panel.transform, false);
        var contentRect = contentGo.GetComponent<RectTransform>();
        contentRect.anchorMin = contentRect.anchorMax = contentRect.pivot = new Vector2(0.5f, 0.5f);
        contentRect.sizeDelta = Vector2.one * 1080f;
        var raw = contentGo.GetComponent<RawImage>();
        raw.raycastTarget = false;

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            var shader = Shader.Find("Game/MapDisplay");
            if (shader == null) Debug.LogError("[Map] Game/MapDisplay 쉐이더를 찾지 못했습니다.");
            else
            {
                Directory.CreateDirectory("Assets/Maps/Materials");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
        }
        raw.material = material;

        var view = panel.GetComponent<MapView>();
        var so = new SerializedObject(view);
        so.FindProperty("mapImage").objectReferenceValue = raw;
        so.FindProperty("viewport").objectReferenceValue = panelRect;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(view);
    }
}

// Include the scene's map in the player without changing the source scene or shared prefab.
public sealed class SceneMapBuildProcessor : UnityEditor.Build.IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(UnityEngine.SceneManagement.Scene scene, UnityEditor.Build.Reporting.BuildReport report)
    {
        if (report == null) return;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var baker in root.GetComponentsInChildren<MapBaker>(true))
        {
            if (!baker.SceneMap)
                Debug.LogWarning($"[Map] Bake Map 필요: {baker.OutputFolder}/MapInfo.asset", baker);
            baker.BindForBuild();
        }
    }
}
#endif
