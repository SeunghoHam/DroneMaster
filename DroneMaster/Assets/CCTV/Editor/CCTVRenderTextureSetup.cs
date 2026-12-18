using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class CCTVRenderTextureSetup
{
    private const string TextureFolder = "Assets/CCTV/RenderTextures";
    private const string CanvasPrefabPath = "Assets/CCTV/Prefabs/CCTVMapCanvas.prefab";
    private const int FeedCount = 4;
    private const int TextureWidth = 513;
    private const int TextureHeight = 289;

    [MenuItem("Tools/CCTV/Prepare Feed RenderTextures")]
    public static void PrepareFeedRenderTextures()
    {
        EnsureTextureFolder();

        RenderTexture[] textures = new RenderTexture[FeedCount];
        for (int i = 0; i < FeedCount; i++)
        {
            string path = $"{TextureFolder}/CCTV_RenderTexture_{i + 1}.renderTexture";
            RenderTexture texture = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
            if (texture == null)
            {
                texture = new RenderTexture(TextureWidth, TextureHeight, 24, RenderTextureFormat.ARGB32)
                {
                    name = $"CCTV_RenderTexture_{i + 1}"
                };
                AssetDatabase.CreateAsset(texture, path);
            }

            if (!texture.IsCreated()) texture.Create();
            EditorUtility.SetDirty(texture);
            textures[i] = texture;
        }

        GameObject canvasRoot = PrefabUtility.LoadPrefabContents(CanvasPrefabPath);
        try
        {
            CCTVMonitorCanvas canvas = canvasRoot.GetComponent<CCTVMonitorCanvas>();
            if (canvas == null)
                throw new InvalidOperationException("CCTVMapCanvas prefab has no CCTVMonitorCanvas component.");

            canvas.cameraFeedTextures = textures;
            for (int i = 0; i < FeedCount; i++)
            {
                RawImage view = canvas.GetCCTVFeedView(i);
                if (view == null)
                    throw new InvalidOperationException($"CCTV dashboard panel {i + 1} has no RawImage feed view.");

                view.texture = textures[i];
                PrefabUtility.RecordPrefabInstancePropertyModifications(view);
                EditorUtility.SetDirty(view);
            }

            EditorUtility.SetDirty(canvas);
            PrefabUtility.SaveAsPrefabAsset(canvasRoot, CanvasPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(canvasRoot);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Created four persistent CCTV render textures and assigned them to the CCTVMapCanvas dashboard.");
    }

    private static void EnsureTextureFolder()
    {
        if (AssetDatabase.IsValidFolder(TextureFolder)) return;
        if (!AssetDatabase.IsValidFolder("Assets/CCTV"))
            throw new InvalidOperationException("Assets/CCTV folder was not found.");

        AssetDatabase.CreateFolder("Assets/CCTV", "RenderTextures");
    }
}
