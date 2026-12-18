using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Captures the world once with an orthographic camera. URP's MapHeightCaptureFeature
/// converts the camera depth into world-space Y, so colliders are not required.
/// </summary>
public class MapBaker : MonoBehaviour
{
    [Header("Map area (world XZ, square)")]
    public Vector2 originXZ = new Vector2(-500f, -500f);
    public float mapSize = 1000f;
    //[Range(256, 4096)]
    
    private int resolution = 2048; // 1024 2048 4096 중 선택하기

    [Header("Capture camera (world coordinates)")]
    public float topY = 600f;
    public float bottomY = -100f;
    public LayerMask captureMask = ~0;
    public float noHitHeight = 0f;
    public Color emptyColor = new Color(0.20f, 0.32f, 0.45f, 1f);

    [Header("Color capture")]
    public Light sun;

    [Header("Output")]
    public string outputFolder = "Assets/Maps/Baked";

    [ContextMenu("Bake Map")]
    public void Bake()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[MapBaker] Play 모드에서 Bake Map을 실행하세요.", this);
            return;
        }
        if (mapSize <= 0f || resolution < 16 || topY <= bottomY)
        {
            Debug.LogError("[MapBaker] mapSize, resolution, topY/bottomY 설정을 확인하세요.", this);
            return;
        }

        var color = CaptureColor();
        var height = CaptureHeight(out float minHeight, out float maxHeight);
        if (color == null || height == null)
        {
            if (color != null) Destroy(color);
            if (height != null) Destroy(height);
            return;
        }
        Save(color, height, minHeight, maxHeight);
        Destroy(color);
        // The height texture becomes a project asset in Save and must remain alive there.
    }


    /// <summary>
    /// Color.png 를 만듭니다.
    /// </summary>
    /// <returns></returns>
    Texture2D CaptureColor()
    {
        var cameraObject = new GameObject("MapColorCaptureCamera");
        var camera = cameraObject.AddComponent<Camera>();
        SetupCamera(camera);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = emptyColor;
        camera.allowHDR = false;
        camera.allowMSAA = false;

        var additional = camera.GetUniversalAdditionalCameraData();
        additional.renderShadows = false;
        additional.renderPostProcessing = false;
        additional.requiresDepthTexture = false;
        additional.requiresColorTexture = false;

        var target = new RenderTexture(resolution, resolution, 24, RenderTextureFormat.ARGB32)
        {
            name = "MapColorCapture",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            antiAliasing = 1
        };
        target.Create();
        camera.targetTexture = target;

        var oldActive = RenderTexture.active;
        var oldRotation = sun != null ? sun.transform.rotation : Quaternion.identity;
        var oldShadows = sun != null ? sun.shadows : LightShadows.None;
        try
        {
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                sun.shadows = LightShadows.None;
            }
            camera.Render();
            RenderTexture.active = target;
            var result = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, false);
            result.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
            result.Apply(false, false);
            return result;
        }
        finally
        {
            RenderTexture.active = oldActive;
            if (sun != null)
            {
                sun.transform.rotation = oldRotation;
                sun.shadows = oldShadows;
            }
            camera.targetTexture = null;
            target.Release();
            Destroy(target);
            Destroy(cameraObject);
        }
    }

    /// <summary>
    /// 카메라 + MapHeightCaptureCamera + MapHeightCaptureFeature + 쉐이더
    /// </summary>
    /// <param name="minHeight"></param>
    /// <param name="maxHeight"></param>
    /// <returns></returns>
    Texture2D CaptureHeight(out float minHeight, out float maxHeight)
    {
        minHeight = float.MaxValue;
        maxHeight = float.MinValue;

        var cameraObject = new GameObject("MapHeightCaptureCamera");
        var camera = cameraObject.AddComponent<Camera>();
        SetupCamera(camera);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(noHitHeight, 0f, 0f, 1f);
        camera.allowHDR = false;
        camera.allowMSAA = false;
        camera.depthTextureMode = DepthTextureMode.Depth;

        var additional = camera.GetUniversalAdditionalCameraData();
        additional.renderShadows = false;
        additional.renderPostProcessing = false;
        additional.requiresDepthTexture = true;
        additional.requiresColorTexture = false;

        var capture = cameraObject.AddComponent<MapHeightCaptureCamera>();
        capture.noHitHeight = noHitHeight;
        capture.didCapture = false;

        var descriptor = new RenderTextureDescriptor(resolution, resolution)
        {
            graphicsFormat = GraphicsFormat.R32_SFloat,
            depthBufferBits = 24,
            msaaSamples = 1,
            sRGB = false,
            useMipMap = false,
            autoGenerateMips = false
        };
        var target = new RenderTexture(descriptor)
        {
            name = "MapHeightCapture",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        target.Create();
        camera.targetTexture = target;

        var oldActive = RenderTexture.active;
        try
        {
            camera.Render();
            if (!capture.didCapture)
            {
                Debug.LogError("[MapBaker] MapHeightCaptureFeature가 실행되지 않았습니다. 메뉴 Tools > Map > Create Map Scene Setup으로 URP Renderer 설정을 추가하세요.", this);
                return null;
            }

            RenderTexture.active = target;
            var result = new Texture2D(resolution, resolution, TextureFormat.RFloat, false, true)
            {
                name = "MapHeight"
            };
            result.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
            result.Apply(false, false);
            var pixels = result.GetPixelData<float>(0);
            for (int i = 0; i < pixels.Length; i++)
            {
                minHeight = Mathf.Min(minHeight, pixels[i]);
                maxHeight = Mathf.Max(maxHeight, pixels[i]);
            }
            return result;
        }
        finally
        {
            RenderTexture.active = oldActive;
            camera.targetTexture = null;
            target.Release();
            Destroy(target);
            Destroy(cameraObject);
        }
    }

    /// <summary>
    /// Bake용 위에서 아래를 보는 정사영 카메라 
    /// 위치 : 지도중심XZ , 높이는 TopY
    /// </summary>
    /// <param name="camera"></param>
    void SetupCamera(Camera camera)
    {
        camera.enabled = false;
        camera.orthographic = true;
        camera.orthographicSize = mapSize * 0.5f;
        camera.aspect = 1f;
        camera.nearClipPlane = 0.01f;
        camera.farClipPlane = Mathf.Max(0.02f, topY - bottomY);
        camera.cullingMask = captureMask;
        camera.transform.SetPositionAndRotation(
            new Vector3(originXZ.x + mapSize * 0.5f, topY, originXZ.y + mapSize * 0.5f),
            Quaternion.Euler(90f, 0f, 0f));
    }

    /// <summary>
    /// Color.png, Height.asset, Mapinfo.asset
    /// </summary>
    /// <param name="colorTexture"></param>
    /// <param name="heightTexture"></param>
    /// <param name="minHeight"></param>
    /// <param name="maxHeight"></param>
    void Save(Texture2D colorTexture, Texture2D heightTexture, float minHeight, float maxHeight)
    {
#if UNITY_EDITOR
        Directory.CreateDirectory(outputFolder);
        string colorPath = outputFolder + "/Color.png";
        string heightPath = outputFolder + "/MapHeight.asset";
        string infoPath = outputFolder + "/MapInfo.asset";

        File.WriteAllBytes(colorPath, colorTexture.EncodeToPNG());
        AssetDatabase.ImportAsset(colorPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(colorPath);
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = Mathf.Max(32, resolution);
        importer.SaveAndReimport();

        AssetDatabase.DeleteAsset(heightPath);
        AssetDatabase.CreateAsset(heightTexture, heightPath);
        var info = AssetDatabase.LoadAssetAtPath<MapInfo>(infoPath);
        if (info == null)
        {
            info = ScriptableObject.CreateInstance<MapInfo>();
            AssetDatabase.CreateAsset(info, infoPath);
        }
        info.originXZ = originXZ;
        info.mapSize = mapSize;
        info.minHeight = minHeight;
        info.maxHeight = maxHeight;
        info.colorMap = AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath);
        info.heightMap = AssetDatabase.LoadAssetAtPath<Texture2D>(heightPath);
        EditorUtility.SetDirty(info);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[MapBaker] 완료: Y {minHeight:F1}m ~ {maxHeight:F1}m → {outputFolder}", this);
#else
        Debug.LogError("[MapBaker] 에디터에서만 에셋으로 저장할 수 있습니다.", this);
        Destroy(heightTexture);
#endif
    }
}
