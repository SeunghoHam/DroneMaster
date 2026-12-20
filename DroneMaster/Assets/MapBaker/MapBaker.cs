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

    [Header("CCTV Visibility")]
    [SerializeField, Tooltip("비워 두면 같은 씬의 CCTVMonitor를 사용합니다.")]
    private CCTVMonitor visibilityMonitor;
    [SerializeField, Range(128, 1024)] private int visibilityResolution = 512;
    [SerializeField, Min(0f), Tooltip("지형 표면의 미세한 높이 오차 허용치 (m)")]
    private float visibilityBias = .15f;

    public string OutputFolder => $"Assets/Maps/Baked/{gameObject.scene.name}";
    [SerializeField, HideInInspector] private MapInfo bakedMap;

    public MapInfo SceneMap
    {
        get
        {
#if UNITY_EDITOR
            return AssetDatabase.LoadAssetAtPath<MapInfo>(OutputFolder + "/MapInfo.asset");
#else
            return bakedMap;
#endif
        }
    }

#if UNITY_EDITOR
    public void BindForBuild() => bakedMap = SceneMap;

    public void BakeVisibility(MapInfo info)
    {
        var monitor = visibilityMonitor;
        if (!monitor)
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                monitor = root.GetComponentInChildren<CCTVMonitor>(true);
                if (monitor) break;
            }
        }
        if (!monitor)
        {
            info.visibilityMap = null;
            info.visibilityOrigins = null;
            Debug.LogWarning("[MapBaker] CCTVMonitor가 없어 가시성 베이크를 건너뜁니다.", this);
            return;
        }

        Vector3[] origins = monitor.GetBakeOrigins();
        int size = Mathf.Clamp(visibilityResolution, 128, 1024);
        var heights = info.heightMap.GetPixelData<float>(0).ToArray();
        var rgba = new byte[size * size * 4];
        var masks = new System.Collections.Generic.Dictionary<Vector3, byte[]>();
        for (int channel = 0; channel < origins.Length; channel++)
        {
            var eye = origins[channel];
            if (!masks.TryGetValue(eye, out var mask))
            {
                Vector2 uv = info.WorldToUV(eye);
                if (uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1)
                    throw new System.InvalidOperationException($"CCTV {channel + 1} 위치가 지도 범위 밖입니다: {eye}");
                mask = ComputeVisibility(heights, info.heightMap.width, size, uv, eye.y, visibilityBias);
                masks.Add(eye, mask);
            }
            for (int pixel = 0; pixel < mask.Length; pixel++)
                rgba[4 * pixel + channel] = mask[pixel];
        }

        string path = OutputFolder + "/MapVisibility.asset";
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
        {
            name = "MapVisibility", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixelData(rgba, 0);
        texture.Apply(false, false);
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing)
        {
            EditorUtility.CopySerialized(texture, existing);
            DestroyImmediate(texture);
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssetIfDirty(existing);
        }
        else AssetDatabase.CreateAsset(texture, path);
        info.visibilityMap = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        info.visibilityOrigins = origins;
        Debug.Log($"[MapBaker] {path} / CCTV {origins.Length}대, 계산 위치 {masks.Count}개", this);
    }

    // Trace against the baked top surface, independent of camera orientation and zoom.
    // Workers use only copied height samples and write disjoint output rows.
    private static byte[] ComputeVisibility(float[] heights, int width, int size, Vector2 uv,
        float eyeHeight, float bias)
    {
        var mask = new byte[size * size];
        float eyeX = uv.x * width - .5f, eyeZ = uv.y * width - .5f;
        float scale = (float)width / size;
        float Height(float x, float z)
        {
            x = System.Math.Clamp(x, 0, width - 1);
            z = System.Math.Clamp(z, 0, width - 1);
            int left = System.Math.Min((int)x, width - 2);
            int bottom = System.Math.Min((int)z, width - 2);
            int i = bottom * width + left;
            float a = heights[i] + (heights[i + 1] - heights[i]) * (x - left);
            i += width;
            float b = heights[i] + (heights[i + 1] - heights[i]) * (x - left);
            return a + (b - a) * (z - bottom);
        }

        System.Threading.Tasks.Parallel.For(0, size, row =>
        {
            float z = (row + .5f) * scale - .5f;
            for (int col = 0; col < size; col++)
            {
                float x = (col + .5f) * scale - .5f;
                float dx = x - eyeX, dz = z - eyeZ;
                float dy = Height(x, z) - eyeHeight;
                int steps = (int)System.Math.Ceiling(System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)));
                bool visible = true;
                for (int k = 1; k < steps; k++)
                {
                    float t = (float)k / steps;
                    if (Height(eyeX + dx * t, eyeZ + dz * t) <= eyeHeight + dy * t + bias) continue;
                    visible = false;
                    break;
                }
                mask[row * size + col] = visible ? (byte)255 : (byte)0;
            }
        });
        return mask;
    }
#endif

    [ContextMenu("Bake Map")]
    public void Bake()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[MapBaker] Play 모드에서 Bake Map을 실행하세요.", this);
            return;
        }
        if (!float.IsFinite(mapSize) || !float.IsFinite(topY) || !float.IsFinite(bottomY) ||
            !float.IsFinite(noHitHeight) || mapSize <= 0f || resolution < 16 || topY <= bottomY)
        {
            Debug.LogError("[MapBaker] mapSize, resolution, topY/bottomY, noHitHeight 설정을 확인하세요.", this);
            return;
        }

        var height = CaptureHeight(out float minHeight, out float maxHeight);
        if (height == null) return;

        Texture2D color = null;
        try
        {
            color = CaptureColor();
            if (color != null) Save(color, height, minHeight, maxHeight);
        }
        finally
        {
            if (color != null) Destroy(color);
#if UNITY_EDITOR
            if (!EditorUtility.IsPersistent(height)) Destroy(height);
#else
            Destroy(height);
#endif
        }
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
        var oldActive = RenderTexture.active;
        var oldRotation = sun != null ? sun.transform.rotation : Quaternion.identity;
        var oldShadows = sun != null ? sun.shadows : LightShadows.None;
        try
        {
            if (!target.Create())
            {
                Debug.LogError("[MapBaker] 색상 캡처용 텍스처를 생성할 수 없습니다.", this);
                return null;
            }
            camera.targetTexture = target;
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
        // Reserve a value outside the clip volume so flat ground at noHitHeight still counts.
        float skyHeight = bottomY - 1f;
        camera.backgroundColor = new Color(skyHeight, 0f, 0f, 1f);
        camera.allowHDR = false;
        camera.allowMSAA = false;
        camera.depthTextureMode = DepthTextureMode.Depth;

        var additional = camera.GetUniversalAdditionalCameraData();
        additional.renderShadows = false;
        additional.renderPostProcessing = false;
        additional.requiresDepthTexture = true;
        additional.requiresColorTexture = false;

        var capture = cameraObject.AddComponent<MapHeightCaptureCamera>();
        capture.noHitHeight = skyHeight;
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
        var oldActive = RenderTexture.active;
        try
        {
            if (!target.Create() || target.graphicsFormat != GraphicsFormat.R32_SFloat)
            {
                Debug.LogError("[MapBaker] RFloat 높이 캡처용 텍스처를 생성할 수 없습니다.", this);
                return null;
            }
            camera.targetTexture = target;
            camera.Render();
            if (!capture.didCapture)
            {
                Debug.LogError("[MapBaker] 높이 캡처에 실패했습니다. URP Renderer의 MapHeightCaptureFeature와 셰이더 컴파일 오류를 확인하세요.", this);
                return null;
            }

            RenderTexture.active = target;
            var result = new Texture2D(resolution, resolution, TextureFormat.RFloat, false, true)
            {
                name = "MapHeight"
            };
            result.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
            var pixels = result.GetPixelData<float>(0);
            bool hasSurface = false;
            for (int i = 0; i < pixels.Length; i++)
            {
                float y = pixels[i];
                if (y == skyHeight)
                    pixels[i] = y = noHitHeight;
                else if (y >= bottomY && y <= topY)
                    hasSurface = true;
                else
                {
                    Debug.LogError($"[MapBaker] 잘못된 높이 값({y})이 감지되어 저장을 취소했습니다.", this);
                    Destroy(result);
                    return null;
                }
                minHeight = Mathf.Min(minHeight, y);
                maxHeight = Mathf.Max(maxHeight, y);
            }
            if (!hasSurface)
            {
                Debug.LogError("[MapBaker] 캡처된 지형이 없어 저장을 취소했습니다. 캡처 범위와 레이어를 확인하세요.", this);
                Destroy(result);
                return null;
            }
            result.Apply(false, false);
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
        string outputFolder = OutputFolder;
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

        var existingHeight = AssetDatabase.LoadAssetAtPath<Texture2D>(heightPath);
        if (existingHeight == null)
            AssetDatabase.CreateAsset(heightTexture, heightPath);
        else
        {
            // Keep the existing asset's GUID and any references held by open map views.
            EditorUtility.CopySerialized(heightTexture, existingHeight);
            EditorUtility.SetDirty(existingHeight);
            AssetDatabase.SaveAssetIfDirty(existingHeight);
        }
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
        BakeVisibility(info);
        EditorUtility.SetDirty(info);
        AssetDatabase.SaveAssetIfDirty(info);
        foreach (var view in FindObjectsByType<MapView>(FindObjectsInactive.Include))
            if (view.gameObject.scene == gameObject.scene) view.ApplySceneMap(info);
        Debug.Log($"[MapBaker] 완료: Y {minHeight:F1}m ~ {maxHeight:F1}m → {outputFolder}", this);
#else
        Debug.LogError("[MapBaker] 에디터에서만 에셋으로 저장할 수 있습니다.", this);
#endif
    }
}
