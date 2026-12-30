using System;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace RiftReachRecast.Editor
{
    public static class RecastDemo
    {
        private const string Menu = "Tools/Rift Reach Recast/";
        private const string Root = "Assets/RiftReachRecast/";
        private const string Map = Root + "RiftReach.rrmap";
        private const string Out = Root + "Generated/";

        [MenuItem(Menu+"Create Demo Scene",true)]
        static bool Ready() => !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !EditorApplication.isUpdating && PrefabStageUtility.GetCurrentPrefabStage()==null;

        [MenuItem(Menu+"Export Editable Prefab",true)]
        static bool CanExport() => Ready();

        [MenuItem(Menu+"Check Flight Clearance",true)]
        static bool CanCheck() => Ready();

        static GameObject Load()
        {
            string pipe=GraphicsSettings.currentRenderPipeline ? GraphicsSettings.currentRenderPipeline.GetType().Name : "BuiltIn";
            if (!pipe.Contains("UniversalRenderPipeline"))
                throw new InvalidOperationException("URP용 패키지입니다. 현재 렌더 파이프라인을 확인해 주세요. " + pipe);
            GameObject obj=AssetDatabase.LoadAssetAtPath<GameObject>(Map);
            if (!obj)
            {
                AssetDatabase.ImportAsset(Map,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                obj=AssetDatabase.LoadAssetAtPath<GameObject>(Map);
            }
            if (!obj) throw new InvalidOperationException("임포트 오류를 해결한 뒤 RiftReach.rrmap을 Reimport해 주세요.");
            if (!AssetDatabase.IsValidFolder(Out.TrimEnd('/'))) AssetDatabase.CreateFolder(Root.TrimEnd('/'),"Generated");
            return obj;
        }

        [MenuItem(Menu+"Create Demo Scene",false,10)]
        public static void Create()
        {
            GameObject obj=Load();
            var skyShader=AssetDatabase.LoadAssetAtPath<Shader>(Root+"Shaders/RecastSky.shader");
            if (!skyShader) throw new InvalidOperationException("RecastSky.shader를 찾지 못했습니다.");
            string path=AssetDatabase.GenerateUniqueAssetPath(Out+"RiftReachDemo.unity");
            string skyPath=Out+"CanyonSky.mat";
            Material sky=AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (!sky)
            {
                sky=new Material(skyShader){name="CanyonSky"};
                AssetDatabase.CreateAsset(sky,AssetDatabase.GenerateUniqueAssetPath(skyPath));
            }
            Scene old=SceneManager.GetActiveScene();
            Scene demo=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            try
            {
                if (SceneManager.GetActiveScene() != demo && !SceneManager.SetActiveScene(demo)) throw new InvalidOperationException("예제 씬 활성화 실패");
                if (!PrefabUtility.InstantiatePrefab(obj,demo)) throw new InvalidOperationException("맵 인스턴스 생성 실패");
                var sun=new GameObject("Canyon Sun").AddComponent<Light>();
                sun.type=LightType.Directional;
                sun.color=new Color(1f,.90f,.79f);
                sun.intensity=1.83f;
                sun.shadows=LightShadows.Soft;
                sun.shadowStrength=.91f;
                sun.shadowBias=.055f;
                sun.shadowNormalBias=.3f;
                sun.transform.rotation=Quaternion.LookRotation(new Vector3(.63f,-.50f,-.625f));
                RenderSettings.sun=sun;
                RenderSettings.skybox=sky;
                RenderSettings.ambientMode=AmbientMode.Trilight;
                RenderSettings.ambientSkyColor=new Color(.56f,.63f,.72f);
                RenderSettings.ambientEquatorColor=new Color(.45f,.44f,.43f);
                RenderSettings.ambientGroundColor=new Color(.31f,.26f,.22f);
                RenderSettings.fogMode=FogMode.Linear;
                RenderSettings.fogColor=new Color(.755f,.745f,.74f);
                RenderSettings.fogStartDistance=43;
                RenderSettings.fogEndDistance=1750;
                RenderSettings.fog=true;
                var cam=new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag="MainCamera";
                cam.nearClipPlane=.15f;
                cam.farClipPlane=4100;
                cam.clearFlags=CameraClearFlags.Skybox;
                RecastSurveyCamera.SetView(cam.transform,1);
                cam.gameObject.AddComponent<AudioListener>();
                var controller=cam.gameObject.AddComponent<RecastSurveyCamera>();
                var test=cam.gameObject.AddComponent<RecastFlightBenchmark>();
                test.flightController=controller;
                if (AssetImporter.GetAtPath(Map) is RecastMapImporter imported)
                    test.runLabel="Recast "+imported.detail;
                if (!EditorSceneManager.SaveScene(demo,path)) throw new InvalidOperationException("예제 씬 저장 실패");
            }
            finally
            {
                if (old.IsValid() && old.isLoaded) SceneManager.SetActiveScene(old);
                if (demo.IsValid() && demo.isLoaded) EditorSceneManager.CloseScene(demo,true);
            }
            Selection.activeObject=AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            EditorGUIUtility.PingObject(Selection.activeObject);
            Debug.Log("선택된 씬을 열고 Play를 누르세요. 1~8 시점 이동, Z/X/C/V 비행, F8 측정. "+path,Selection.activeObject);
        }

        [MenuItem(Menu+"Export Editable Prefab",false,11)]
        static void Export()
        {
            var obj=Load();
            var stage=EditorSceneManager.NewPreviewScene();
            try
            {
                var inst=(GameObject)PrefabUtility.InstantiatePrefab(obj,stage);
                PrefabUtility.UnpackPrefabInstance(inst,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                string file=AssetDatabase.GenerateUniqueAssetPath(Out+"RiftReachEditable.prefab");
                var result=PrefabUtility.SaveAsPrefabAsset(inst,file);
                if (!result) throw new InvalidOperationException("프리팹 저장 실패");
                Selection.activeObject=result;
                EditorGUIUtility.PingObject(result);
                Debug.Log("편집 가능한 프리팹을 저장했습니다. 메시와 재질은 .rrmap을 계속 참조합니다. "+file,result);
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
        }

        [MenuItem(Menu+"Check Flight Clearance",false,12)]
        static void Sweep()
        {
            var text=AssetDatabase.LoadAssetAtPath<TextAsset>(Root+"Data/FlightRoutes.txt");
            if (!text) throw new InvalidOperationException("경로 파일을 찾지 못했습니다.");
            Scene stage=SceneManager.GetActiveScene();
            GameObject instance=null;
            foreach (var root in stage.GetRootGameObjects())
            {
                if (!root.activeInHierarchy || !root.transform.Find("LaunchBase/BastionAnchor")) continue;
                if (instance) throw new InvalidOperationException("맵이 여러 개입니다. 측정할 맵 하나만 켜 주세요.");
                instance=root;
            }
            if (!instance) throw new InvalidOperationException("예제 씬을 먼저 열어 주세요. 맵 루트가 씬 최상단에 있어야 합니다.");
            {
                Physics.SyncTransforms();
                var physics=stage.GetPhysicsScene();
                string route="";
                var start=Vector3.zero;
                var overlaps=new Collider[1];
                int examined=0, blocked=0;
                const float radius=1f;
                foreach (string line in text.text.Split('\n'))
                {
                    var row=line.Trim().Split(',');
                    if (row.Length<5 || !int.TryParse(row[1],out int seq)) continue;
                    var end=new Vector3(float.Parse(row[2],CultureInfo.InvariantCulture),
                        float.Parse(row[3],CultureInfo.InvariantCulture),float.Parse(row[4],CultureInfo.InvariantCulture));
                    end=instance.transform.TransformPoint(end);
                    if (route==row[0])
                    {
                        examined++;
                        Vector3 delta=end-start;
                        int n=physics.OverlapSphere(start,radius,overlaps,~0,QueryTriggerInteraction.Ignore);
                        Collider obstruction=n>0 ? overlaps[0] : null;
                        if (!obstruction && physics.SphereCast(start,radius,delta.normalized,out RaycastHit hit,
                            delta.magnitude,~0,QueryTriggerInteraction.Ignore)) obstruction=hit.collider;
                        if (obstruction)
                        {
                            ++blocked;
                            Debug.LogWarning(route+" "+(seq-1)+" → "+seq+" · "+obstruction.name);
                        }
                    }
                    route=row[0];start=end;
                }
                if (examined!=37) throw new InvalidOperationException("경로 파일의 구간 수를 확인해 주세요. "+examined);
                Debug.Log("Recast | 반경 1 m 구체, 구간 "+examined+"개, 접촉 "+blocked+"개, 활성 충돌체 "+
                    instance.GetComponentsInChildren<Collider>().Length+"개. 실제 기체의 기동 및 회전 시험은 별도입니다.");
            }

        }
    }
}

