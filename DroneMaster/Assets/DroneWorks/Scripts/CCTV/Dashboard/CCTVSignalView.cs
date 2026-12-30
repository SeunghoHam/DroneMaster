using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Fixed reference layout in the fullscreen prefab. Its parent covers any letterbox area.
public sealed class CCTVSignalView : MonoBehaviour
{
    public RectTransform layout;
    public CanvasGroup blackout;
    public RectTransform scan;
    public GameObject transmission;
    public TMP_Text message, sourceLabel;
    public RawImage video;
    [Header("Operator signal")]
    [SerializeField] private RawImage portrait;
    [SerializeField] private Shader signalShader;
    [SerializeField, Min(0)] private float powerOnSeconds = .32f;
    [SerializeField, Min(0)] private float powerOffSeconds = .2f;
    [SerializeField] private string testMessage = "통신 상태를 확인 중입니다. 영상 신호가 정상입니다.";

    private Material portraitMaterial;
    private RectTransform card;
    private Vector2 cardOrigin;
    private bool receiving;
    private float power;
    private float elapsed, duration, remaining;
    private static readonly int Power = Shader.PropertyToID("_Power");
    private static readonly int SignalTime = Shader.PropertyToID("_SignalTime");

    private void EnsureCard()
    {
        if (card) return;
        card = (RectTransform)transmission.transform;
        cardOrigin = card.anchoredPosition;
        if (!signalShader || !portrait) return;
        portraitMaterial = new Material(signalShader);
        var uv = portrait.uvRect;
        portraitMaterial.SetVector("_Crop", new Vector4(uv.x, uv.y, uv.width, uv.height));
        portrait.material = portraitMaterial;
    }

    private void OnDestroy()
    {
        if (portraitMaterial) Destroy(portraitMaterial);
    }

    private Rect lastSafeArea;
    private Vector2 lastSize;
    public bool Connecting => blackout.gameObject.activeSelf;

    public void Connect(float seconds, string title)
    {
        sourceLabel.text = title;
        video.uvRect = new Rect(0, 0, 1, 1);
        elapsed = 0;
        duration = Mathf.Max(0, seconds);
        blackout.alpha = 1;
        scan.gameObject.SetActive(false);
        blackout.gameObject.SetActive(duration > 0);
        Fit();
    }

    public void ToggleOperatorTest()
    {
        if (receiving) receiving = false;
        else ShowTransmission(testMessage, float.PositiveInfinity);
    }

    public void ShowTransmission(string text, float seconds)
    {
        receiving = !string.IsNullOrWhiteSpace(text) && seconds > 0;
        if (!receiving) return;
        message.text = text;
        remaining = seconds;
        EnsureCard();
    }

    public void ResetSignal()
    {

        blackout.gameObject.SetActive(false);
    }

    // Driven by the monitor even when the CCTV canvas is inactive.
    internal void UpdateOperator(RectTransform fieldRoot, bool console)
    {
        if (!receiving && power <= 0) return;
        RectTransform parent = fieldRoot ? fieldRoot : layout;
        if (card.parent != parent) card.SetParent(parent, false);
        bool visible = fieldRoot || (console && !Connecting);
        if (transmission.activeSelf != visible) transmission.SetActive(visible);
        if (visible && receiving && power >= 1 && (remaining -= Time.unscaledDeltaTime) <= 0)
            receiving = false;
        if (visible || !receiving) UpdatePower(Time.unscaledDeltaTime, fieldRoot);
    }

    private void UpdatePower(float delta, RectTransform fieldRoot)
    {
        float seconds = receiving ? powerOnSeconds : powerOffSeconds;
        float target = receiving ? 1 : 0;
        power = seconds > 0 ? Mathf.MoveTowards(power, target, delta / seconds) : target;
        if (!receiving && power <= 0)
        {
            transmission.SetActive(false);
            return;
        }

        // Open from a central line and collapse back into it on loss of signal.
        float width = Mathf.SmoothStep(.02f, 1f, Mathf.InverseLerp(0, .25f, power));
        float height = Mathf.SmoothStep(.008f, 1f, Mathf.InverseLerp(.18f, .94f, power));
        float scale = 1f;
        Vector2 offset = Vector2.zero;
        if (fieldRoot)
        {
            Vector2 size = fieldRoot.rect.size;
            Rect safe = Screen.safeArea;
            if (Screen.width == 0 || Screen.height == 0 || safe.width <= 0 || safe.height <= 0) return;
            Vector2 units = new(size.x / Screen.width, size.y / Screen.height);
            scale = Mathf.Min(safe.width * units.x / layout.sizeDelta.x, safe.height * units.y / layout.sizeDelta.y);
            offset = Vector2.Scale(safe.center, units) - size * .5f
                + Vector2.Scale(size - layout.sizeDelta * scale, new Vector2(.5f, -.5f));
        }
        card.localScale = new Vector3(width * scale, height * scale, 1);
        card.anchoredPosition = offset + scale * (cardOrigin + Vector2.Scale(card.rect.center, Vector2.one - new Vector2(width, height)));
        if (portraitMaterial)
        {
            portraitMaterial.SetFloat(Power, power);
            portraitMaterial.SetFloat(SignalTime, Time.unscaledTime);
        }
    }

    private void Fit()
    {
        var size = ((RectTransform)transform).rect.size;
        Rect safe = Screen.safeArea;
        if (size.x <= 0 || size.y <= 0 || Screen.width == 0 || Screen.height == 0) return;
        if (safe.width <= 0 || safe.height <= 0) safe = new Rect(0, 0, Screen.width, Screen.height);
        if (lastSafeArea == safe && lastSize == size) return;
        lastSafeArea = safe;
        lastSize = size;
        var units = new Vector2(size.x / Screen.width, size.y / Screen.height);
        layout.anchoredPosition = Vector2.Scale(safe.center, units) - size * .5f;
        layout.localScale = Vector3.one * Mathf.Min(safe.width * units.x / layout.sizeDelta.x,
            safe.height * units.y / layout.sizeDelta.y);
    }

    private void LateUpdate()
    {
        Fit();
        if (Connecting)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            elapsed += Time.unscaledDeltaTime;
            scan.gameObject.SetActive(t >= .16f && t < .78f);
            scan.anchorMin = new Vector2(0, 1 - Mathf.InverseLerp(.16f, .78f, t));
            scan.anchorMax = new Vector2(1, scan.anchorMin.y);
            blackout.alpha = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.78f, 1, t));
            if (t >= 1) blackout.gameObject.SetActive(false);
        }
    }
}
