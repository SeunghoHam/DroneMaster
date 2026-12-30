using System.Collections.Generic;
using DroneMaster.Flight;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiftReachRecast
{
    /// <summary>Local effects for a Recast map. No new colliders, camera layers, or global quality changes.</summary>
    [DefaultExecutionOrder(620), DisallowMultipleComponent]
    public sealed partial class RecastAtmosphere : MonoBehaviour
    {
        public Camera primaryOverride;
        public bool highDetail;
        public bool planarReflections;
        public bool localScattering = true;
        public bool rotorDust = true;
        public Shader localShader;
        public Texture2D plume;

        [SerializeField, HideInInspector] MeshRenderer[] water;
        [SerializeField, HideInInspector] Vector3[] waterSamples;
        [SerializeField, HideInInspector] byte[] sediment;
        const int Grid = 321;
        const float Step = 3.2f;

        DronePilot pilot;
        Camera flight, survey, primary;
        Transform bridge, flue;
        Mesh boundsMesh;
        Material column;

#if UNITY_EDITOR
        // LOD0 carries the actual rock/grit blend in vertex alpha. Cache the 3.2 m
        // grid and sparse points over open water once instead of reading meshes at runtime.
        public void BakeSurfaces()
        {
            sediment = new byte[Grid * Grid];
            var liquids = new List<MeshRenderer>();
            var open = new Dictionary<Vector2Int,Vector3>();
            var landscape = transform.Find("Landscape");
            if (!landscape) return;
            foreach (Transform piece in landscape)
            {
                var first = piece.Find("LOD0");
                if (!first) first = piece;
                if (!first.TryGetComponent(out MeshFilter mf)) continue;
                var mesh = mf.sharedMesh;
                bool tile = mesh.name.StartsWith("Basin_", System.StringComparison.Ordinal);
                if (!tile)
                {
                    if (!(mesh.name.StartsWith("Runoff", System.StringComparison.Ordinal) ||
                          mesh.name.StartsWith("CraterPool", System.StringComparison.Ordinal))) continue;
                    if (mesh.bounds.size.y > .03f) continue;
                    liquids.Add(first.GetComponent<MeshRenderer>());
                }
                var points = mesh.vertices;
                var tint = mesh.colors32;
                var matrix = transform.worldToLocalMatrix * first.localToWorldMatrix;
                for (int i=0; i<tint.Length; ++i)
                {
                    var p = matrix.MultiplyPoint3x4(points[i]);
                    if (tile)
                    {
                        int g = GridIndex(p);
                        if (g>=0 && tint[i].a > sediment[g]) sediment[g] = tint[i].a;
                    }
                    else if (tint[i].g > 80)
                    {
                        var cell = new Vector2Int(Mathf.RoundToInt(p.x/16f), Mathf.RoundToInt(p.z/16f));
                        if (!open.ContainsKey(cell)) open.Add(cell,p);
                    }
                }
            }
            water = liquids.ToArray();
            waterSamples = new List<Vector3>(open.Values).ToArray();
        }
#endif

        static int GridIndex(Vector3 p)
        {
            int x = Mathf.RoundToInt(p.x / Step) + Grid/2;
            int z = Mathf.RoundToInt(p.z / Step) + Grid/2;
            return x < 0 || z < 0 || x >= Grid || z >= Grid ? -1 : z*Grid+x;
        }

        void Start()
        {
            pilot = FindAnyObjectByType<DronePilot>();
            var surveyRig = FindAnyObjectByType<RecastSurveyCamera>();
            if (surveyRig && surveyRig.gameObject.scene == gameObject.scene) survey = surveyRig.GetComponent<Camera>();
            bridge = transform.Find("Bridge/WestSpan");
            flue = transform.Find("CoolingPlant/BrokenFlue");
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            RenderPipelineManager.endCameraRendering += AfterCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            ReleaseMirror();
            ClearDust();
        }

        void OnDestroy()
        {
            if (boundsMesh) Destroy(boundsMesh);
            if (column) Destroy(column);
            if (dustMaterial) Destroy(dustMaterial);
            if (mirror) Destroy(mirror.gameObject);
            if (dust) Destroy(dust.gameObject);
        }

        void LateUpdate()
        {
            if (pilot && pilot.ActiveDrone && !flight)
            {
                var mount = pilot.transform.Find("FlightCamera");
                if (mount) flight = mount.GetComponent<Camera>();
            }
            primary = primaryOverride ? primaryOverride : flight && flight.isActiveAndEnabled ? flight : survey;
            if (primary && (!primary.isActiveAndEnabled || primary.cameraType != CameraType.Game)) primary = null;
            UpdateMirror();
            if (!localScattering || !primary || !localShader || !plume) return;
            if (bridge) Column(bridge.TransformPoint(23f,-10f,.5f),new Vector3(6.8f,14f,5f),1f);
            if (flue) Column(flue.TransformPoint(-1f,24f,1.5f),new Vector3(8f,23f,9f),.44f);
        }

        void Column(Vector3 center, Vector3 radii, float tilt)
        {
            if ((primary.transform.position-center).sqrMagnitude > 180f*180f) return;
            if (!column)
            {
                column = new Material(localShader) {name="Recast local sun shafts"};
                column.SetTexture("_Plume",plume);
                boundsMesh = new Mesh {name="Recast scattering bounds"};
                boundsMesh.vertices = new[]{
                    new Vector3(-1,-1,-1),new Vector3(1,-1,-1),new Vector3(1,1,-1),new Vector3(-1,1,-1),
                    new Vector3(-1,-1,1),new Vector3(1,-1,1),new Vector3(1,1,1),new Vector3(-1,1,1)};
                boundsMesh.triangles = new[]{0,2,1,0,3,2,4,5,6,4,6,7,0,4,7,0,7,3,1,2,6,1,6,5,
                                             0,1,5,0,5,4,2,3,7,2,7,6};
                boundsMesh.UploadMeshData(true);
            }
            Vector3 axis = RenderSettings.sun ? -RenderSettings.sun.transform.forward : Vector3.up;
            var orientation = Quaternion.FromToRotation(Vector3.up,Vector3.Lerp(Vector3.up,axis,tilt));
            var rp = new RenderParams(column)
            {
                camera = primary, shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false, lightProbeUsage = LightProbeUsage.Off,
                motionVectorMode = MotionVectorGenerationMode.ForceNoMotion
            };
            Graphics.RenderMesh(rp,boundsMesh,0,Matrix4x4.TRS(center,orientation,radii));
        }

        void BeforeCamera(ScriptableRenderContext ctx, Camera camera)
        {
            if (dustRenderer) dustRenderer.forceRenderingOff = camera != primary;
            if (camera == primary && mirrorReady && reflection)
            {
                Shader.SetGlobalTexture(MirrorName,reflection);
                Shader.SetGlobalMatrix(MirrorVP,mirrorProjection);
                Shader.SetGlobalFloat(MirrorBlend,.86f);
            }
        }

        void AfterCamera(ScriptableRenderContext ctx, Camera camera)
        {
            if (camera == primary && mirrorReady) Shader.SetGlobalFloat(MirrorBlend,0f);
        }
    }
}
