using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Runs above Screen Space Overlay canvases, which URP camera passes cannot sample.
[RequireComponent(typeof(RawImage), typeof(Canvas))]
public sealed class FullScreenPassRenderFeatureGlitch : MonoBehaviour
{
    internal enum Transition { None, Station, StationExit, Enter, Exit, Map, Research, Production, WorkshopExit }

    [System.Serializable]
    private sealed class Settings
    {
        [Range(0, 1)] public float intensity = .42f;
        [ColorUsage(false)] public Color glitchColor = new(.2f, .95f, .91f);
        [Min(0), Tooltip("글리치 시간(초). 0이면 이 화면의 효과만 끕니다.")]
        public float transitionDuration = .25f;
    }

    [SerializeField, InspectorName("CCTV")] private Settings cctv = new();
    [SerializeField] private Settings droneStation = new();
    [SerializeField] private Settings map = new();
    private Settings active;

    [SerializeField] private Shader shader;
    [SerializeField] private Texture2D stationTitle;

    private RawImage overlay;
    private Material material;
    private RenderTexture history;
    private Coroutine capture;
    private double started;
    private static readonly int Progress = Shader.PropertyToID("_Progress");

    internal bool Playing => overlay && overlay.enabled;
    private bool Available => active != null && isActiveAndEnabled && shader && shader.isSupported &&
        active.intensity > 0 && active.transitionDuration > 0 && Screen.width > 0 && Screen.height > 0;

    private void Awake()
    {
        overlay = GetComponent<RawImage>();
        overlay.enabled = false;
    }

    // Capture only the outgoing frame. The destination stays live under the dissolving blocks.
    internal bool Prepare(Transition transition)
    {
        StopEffect();
        active = transition switch
        {
            Transition.Station or Transition.StationExit or Transition.Research or
                Transition.Production or Transition.WorkshopExit => droneStation,
            Transition.Map => map,
            _ => cctv
        };
        if (!Available) return false;
        capture = StartCoroutine(Capture());
        return true;
    }

    private IEnumerator Capture()
    {
        yield return new WaitForEndOfFrame();
        capture = null;
        if (!Available) yield break;
        history = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
        history.wrapMode = TextureWrapMode.Clamp;
        history.filterMode = FilterMode.Bilinear;
        ScreenCapture.CaptureScreenshotIntoRenderTexture(history);
    }

    internal void Reveal(bool station)
    {
        if (!history || !Available)
        {
            StopEffect();
            return;
        }
        if (!material) material = new Material(shader);
        material.SetColor("_GlitchColor", active.glitchColor);
        material.SetFloat("_Intensity", active.intensity);
        material.SetFloat("_Station", station && stationTitle ? 1 : 0);
        material.SetTexture("_Title", stationTitle);
        material.SetFloat(Progress, 0);
        started = Time.unscaledTimeAsDouble;
        overlay.texture = history;
        overlay.material = material;
        overlay.enabled = true;
    }

    private void LateUpdate()
    {
        if (!Playing) return;
        float elapsed = (float)(Time.unscaledTimeAsDouble - started);
        if (!Available || elapsed >= active.transitionDuration) { StopEffect(); return; }
        material.SetFloat(Progress, elapsed / active.transitionDuration);
    }

    internal void StopEffect()
    {
        if (capture != null) StopCoroutine(capture);
        capture = null;
        if (overlay)
        {
            overlay.enabled = false;
            overlay.texture = null;
        }
        if (history) RenderTexture.ReleaseTemporary(history);
        history = null;
    }

    private void OnDisable() => StopEffect();
    private void OnDestroy() { if (material) Destroy(material); }
}
