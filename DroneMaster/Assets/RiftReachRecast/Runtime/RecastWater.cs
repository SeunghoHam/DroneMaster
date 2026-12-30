using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RiftReachRecast
{
    public sealed partial class RecastAtmosphere
    {
        static readonly int MirrorName = Shader.PropertyToID("_RRMirror");
        static readonly int MirrorVP = Shader.PropertyToID("_RRMirrorVP");
        static readonly int MirrorBlend = Shader.PropertyToID("_RRMirrorBlend");

        Camera mirror;
        RenderTexture reflection;
        UniversalRenderPipeline.SingleCameraRequest request;
        Matrix4x4 mirrorProjection;
        bool[] hidden;
        bool mirrorReady;
        float nextUpdate, lastVisible;
        int sampleCursor;
        public int ReflectionUpdates { get; private set; }

        void ReleaseMirror()
        {
            mirrorReady = false;
            if (!reflection) return;
            Shader.SetGlobalFloat(MirrorBlend,0f);
            Shader.SetGlobalTexture(MirrorName,Texture2D.blackTexture);
            request.destination = null;
            reflection.Release();
            Destroy(reflection);
            reflection = null;
        }

        // Water and flooded craters have no physics geometry. Probe only points with
        // substantial depth, in the primary frustum and visible past terrain/structures.
        bool VisibleWater(out float height)
        {
            height = 0;
            Vector3 eye = primary.transform.position;
            int tested = 0;
            for (int n = 0; n < waterSamples.Length; n++)
            {
                if (sampleCursor >= waterSamples.Length) sampleCursor = 0;
                var point = transform.TransformPoint(waterSamples[sampleCursor++]);
                Vector3 ray = point-eye;
                if (ray.sqrMagnitude > 230f*230f || ray.y > -.18f) continue;
                Vector3 vp = primary.WorldToViewportPoint(point);
                if (vp.z < primary.nearClipPlane || vp.z > primary.farClipPlane ||
                    vp.x < .02f || vp.x > .98f || vp.y < .02f || vp.y > .98f) continue;

                var dir = ray.normalized;
                if (!Physics.Raycast(eye + dir*.18f,dir,Mathf.Max(0,ray.magnitude-.27f),
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                {
                    height = point.y;
                    --sampleCursor;
                    return true;
                }
                if (++tested == 8) return false;
            }
            return false;
        }

        void PrepareMirror()
        {
            if (!mirror)
            {
                var go = new GameObject("Recast water reflection",typeof(Camera));
                go.transform.SetParent(transform,false);
                mirror = go.GetComponent<Camera>();
                mirror.enabled = false;
                mirror.cameraType = CameraType.Reflection;
                mirror.allowHDR = false;
                mirror.allowMSAA = false;
                var data = mirror.GetUniversalAdditionalCameraData();
                data.renderShadows = false;
                data.renderPostProcessing = false;
                data.requiresColorOption = CameraOverrideOption.Off;
                data.requiresDepthOption = CameraOverrideOption.Off;
                data.volumeLayerMask = 0;
                hidden = new bool[water.Length];
                request = new UniversalRenderPipeline.SingleCameraRequest();
            }
            if (!reflection)
            {
                reflection = new RenderTexture(480,270,24,RenderTextureFormat.ARGB32)
                {
                    name = "Recast planar 12 Hz", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                reflection.Create();
                request.destination = reflection;
            }
        }

        void UpdateMirror()
        {
            if (!primary || !highDetail || !planarReflections || waterSamples==null || waterSamples.Length==0 ||
                transform.up.y < .9999f || !(RenderPipelineManager.currentPipeline is UniversalRenderPipeline))
            {
                ReleaseMirror();
                return;
            }
            if (Time.unscaledTime < nextUpdate) return;
            nextUpdate = Time.unscaledTime + 1f/12f;
            if (!VisibleWater(out float height))
            {
                mirrorReady = false;
                if (Time.unscaledTime-lastVisible > .35f) ReleaseMirror();
                return;
            }
            lastVisible = Time.unscaledTime;
            PrepareMirror();
            var flip = Matrix4x4.identity;
            flip.m11 = -1;
            flip.m13 = 2 * height;
            var cameraPose = primary.transform;
            mirror.transform.SetPositionAndRotation(flip.MultiplyPoint3x4(cameraPose.position),
                Quaternion.LookRotation(flip.MultiplyVector(cameraPose.forward),-flip.MultiplyVector(cameraPose.up)));
            mirror.clearFlags = CameraClearFlags.Skybox;
            mirror.backgroundColor = primary.backgroundColor;
            mirror.cullingMask = primary.cullingMask & ~((1 << 1) | (1 << 4) | (1 << 5));
            mirror.fieldOfView = primary.fieldOfView;
            mirror.nearClipPlane = .08f;
            mirror.farClipPlane = Mathf.Min(310f,primary.farClipPlane);
            mirror.aspect = primary.aspect;
            mirror.worldToCameraMatrix = primary.worldToCameraMatrix * flip;
            mirror.ResetProjectionMatrix();
            var view = mirror.worldToCameraMatrix;
            Vector3 pos = view.MultiplyPoint3x4(new Vector3(0,height+.03f,0));
            Vector3 normal = view.MultiplyVector(Vector3.up).normalized;
            Vector4 plane = new Vector4(normal.x,normal.y,normal.z,-Vector3.Dot(normal,pos));
            mirror.projectionMatrix = mirror.CalculateObliqueMatrix(plane);
            mirrorProjection = mirror.projectionMatrix * view;

            // Synchronous URP request, never recursive or triggered from preview callbacks.
            // Preserve rendering state and original object layers even when a render fails.
            var oldCulling = GL.invertCulling;
            for (int i=0; i<water.Length; ++i)
            {
                if (!water[i]) continue;
                hidden[i] = water[i].forceRenderingOff;
                water[i].forceRenderingOff = true;
            }
            try
            {
                GL.invertCulling = !oldCulling;
                RenderPipeline.SubmitRenderRequest(mirror,request);
                mirrorReady = true;
                ++ReflectionUpdates;
            }
            finally
            {
                GL.invertCulling = oldCulling;
                for (int i=0; i<water.Length; ++i)
                    if (water[i]) water[i].forceRenderingOff = hidden[i];
            }
        }
    }
}
