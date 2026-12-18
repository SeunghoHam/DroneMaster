using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>Converts the height camera's URP depth texture into world-space Y.</summary>
public sealed class MapHeightCaptureFeature : ScriptableRendererFeature
{
    [SerializeField] Shader heightShader;
    Material material;
    HeightPass pass;

    public Shader CaptureShader
    {
        get => heightShader;
        set => heightShader = value;
    }

    public override void Create()
    {
        CoreUtils.Destroy(material);
        material = heightShader != null ? CoreUtils.CreateEngineMaterial(heightShader) : null;
        pass = new HeightPass(material) { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
        pass.ConfigureInput(ScriptableRenderPassInput.Depth);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (material == null || pass == null) return;
        var capture = renderingData.cameraData.camera.GetComponent<MapHeightCaptureCamera>();
        if (capture == null) return;
        if (heightShader == null || !heightShader.isSupported || material.passCount == 0) return;
#if UNITY_EDITOR
        // This is a one-shot readback. A pending/error shader must never count as a capture.
        UnityEditor.ShaderUtil.CompilePass(material, 0, true);
        if (UnityEditor.ShaderUtil.ShaderHasError(heightShader) ||
            !UnityEditor.ShaderUtil.IsPassCompiled(material, 0)) return;
#endif
        pass.Setup(material, capture);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(material);
    }

    sealed class HeightPass : ScriptableRenderPass
    {
        static readonly int DepthTextureId = Shader.PropertyToID("_MapCameraDepth");
        Material material;
        MapHeightCaptureCamera captureCamera;

        sealed class PassData
        {
            public Material material;
            public TextureHandle depth;
            public float noHitHeight;
            public MapHeightCaptureCamera captureCamera;
        }

        public HeightPass(Material material) => this.material = material;

        public void Setup(Material passMaterial, MapHeightCaptureCamera capture)
        {
            material = passMaterial;
            captureCamera = capture;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null || captureCamera == null) return;
            var resources = frameData.Get<UniversalResourceData>();
            if (!resources.cameraDepthTexture.IsValid() || !resources.activeColorTexture.IsValid())
            {
                Debug.LogError("[MapHeightCaptureFeature] URP depth/color texture is unavailable for the height capture camera.");
                return;
            }

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Map: Depth to World Height", out var data))
            {
                data.material = material;
                data.depth = resources.cameraDepthTexture;
                data.noHitHeight = captureCamera.noHitHeight;
                data.captureCamera = captureCamera;
                builder.UseTexture(data.depth, AccessFlags.Read);
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.Write);
                builder.SetRenderFunc(static (PassData passData, RasterGraphContext context) => Execute(passData, context));
            }
        }

        static void Execute(PassData data, RasterGraphContext context)
        {
            data.material.SetTexture(DepthTextureId, data.depth);
            data.material.SetFloat("_MapNoHitHeight", data.noHitHeight);
            context.cmd.DrawProcedural(Matrix4x4.identity, data.material, 0, MeshTopology.Triangles, 3, 1);
            data.captureCamera.didCapture = true;
        }
    }
}
