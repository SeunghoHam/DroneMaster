#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RiftOutpost.Editor
{
    // Creates an optional, separate example scene. No per-frame scripts or project settings.
    public static class RiftShowcase
    {
        private const string Menu = "Tools/Rift Outpost/Create Example Scene";
        private const string Root = "Assets/RiftOutpost";

        [MenuItem(Menu, true)]
        private static bool Ready() => !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && PrefabStageUtility.GetCurrentPrefabStage() == null;

        [MenuItem(Menu)]
        public static void Create()
        {
            const string suffix = "/Prefabs/RiftValley.prefab";
            string candidate = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (!candidate.StartsWith(Root + "/Generated", StringComparison.Ordinal) ||
                !candidate.EndsWith(suffix, StringComparison.Ordinal))
                candidate = Root + "/Generated" + suffix;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(candidate);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Runtime/RiftSky.shader");
            if (!prefab || !shader)
            {
                Debug.LogWarning("먼저 Tools → Rift Outpost → Build Prefabs를 실행하고 RiftValley 프리팹을 선택해 주세요.");
                return;
            }
            string dir = candidate.Substring(0, candidate.Length - suffix.Length);
            string scenePath = AssetDatabase.GenerateUniqueAssetPath(dir + "/RiftShowcase.unity");
            string skyPath = dir + "/Materials/DustSky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (!sky)
            {
                sky = new Material(shader) { name = "DustSky" };
                AssetDatabase.CreateAsset(sky, skyPath);
            }

            Scene old = SceneManager.GetActiveScene();
            Scene example = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                if (!SceneManager.SetActiveScene(example))
                    throw new InvalidOperationException("예제 씬을 활성화할 수 없습니다.");
                PrefabUtility.InstantiatePrefab(prefab, example);
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1f, .972f, .862f);
                sun.intensity = 1.55f;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.LookRotation(new Vector3(.39f,-.45f,-.88f));
                RenderSettings.sun = sun;
                RenderSettings.skybox = sky;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(.51f,.57f,.62f);
                RenderSettings.ambientEquatorColor = new Color(.41f,.42f,.36f);
                RenderSettings.ambientGroundColor = new Color(.25f,.22f,.19f);
                RenderSettings.fog = true;
                RenderSettings.fogColor = new Color(.635f,.662f,.555f);
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogStartDistance = 39;
                RenderSettings.fogEndDistance = 655;
                var cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.transform.position = new Vector3(-14,96,-161);
                cam.transform.LookAt(new Vector3(-4.35f,33,10));
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.fieldOfView = 53.36f;
                cam.nearClipPlane = .2f;
                cam.farClipPlane = 1800;
                cam.gameObject.AddComponent<AudioListener>();
                if (!EditorSceneManager.SaveScene(example, scenePath))
                    throw new InvalidOperationException("예제 씬을 저장할 수 없습니다.");
            }
            finally
            {
                if (old.IsValid() && old.isLoaded) SceneManager.SetActiveScene(old);
                if (example.IsValid() && example.isLoaded) EditorSceneManager.CloseScene(example, true);
            }
            AssetDatabase.SaveAssets();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
            EditorGUIUtility.PingObject(Selection.activeObject);
            Debug.Log("예제 씬 생성 완료 • " + scenePath, Selection.activeObject);
        }
    }
}
#endif
