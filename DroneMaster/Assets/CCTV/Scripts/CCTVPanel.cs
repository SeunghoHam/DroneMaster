using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Reusable framed panel with a configurable header and swappable content view.</summary>
[RequireComponent(typeof(RectTransform), typeof(Image))]
public class CCTVPanel : MonoBehaviour
{
    public enum PanelType { Map, CCTV, SoundSense, Operator, Status, Radar }

    [Min(20f)] public float headerHeight = 36f;
    public Color headerColor = new Color(0.09f, 0.17f, 0.23f, 1f);
    public Color frameColor = new Color(0.04f, 0.09f, 0.13f, 1f);

    private RectTransform body;
    private TextMeshProUGUI titleLabel;
    private Image iconImage;
    private CCTVMonitor monitor;
    private Camera sourceCamera;
    private PanelType panelType;

    public PanelType Type => panelType;
    public Camera SourceCamera => sourceCamera;

    public RectTransform Body
    {
        get
        {
            EnsureVisuals();
            return body;
        }
    }

    private void Awake()
    {
        EnsureVisuals();
    }

    public void Configure(CCTVMonitor owner, PanelType type, string title, Sprite icon,
        CCTVPanelLayoutController.TitleStyle style, Camera camera = null)
    {
        monitor = owner;
        panelType = type;
        sourceCamera = camera;
        EnsureVisuals();
        if (style.font != null) titleLabel.font = style.font;
        titleLabel.color = style.color;
        titleLabel.enableAutoSizing = false;
        titleLabel.fontSize = style.fontSize;
        titleLabel.text = title;
        if (icon != null) iconImage.sprite = icon;
        iconImage.enabled = iconImage.sprite != null;
        DoubleClickEvent doubleClick = GetComponent<DoubleClickEvent>();
        if (doubleClick == null) doubleClick = gameObject.AddComponent<DoubleClickEvent>();
        doubleClick.Initialize(owner, this);
    }

    
    public void SetContent(GameObject content)
    {
        if (content == null) return;
        Transform contentTransform = content.transform;
        contentTransform.SetParent(Body, false);
        RectTransform contentRect = contentTransform as RectTransform;
        if (contentRect == null) return;
        contentRect.anchorMin = Vector2.zero;
        contentRect.anchorMax = Vector2.one;
        contentRect.offsetMin = Vector2.zero;
        contentRect.offsetMax = Vector2.zero;
        contentRect.localScale = Vector3.one;
        contentRect.localRotation = Quaternion.identity;
    }

    private void EnsureVisuals()
    {
        Image background = GetComponent<Image>();
        background.color = frameColor;
        background.raycastTarget = true;
        Outline outline = GetComponent<Outline>();
        if (outline == null) outline = gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.25f, 0.42f, 0.5f, 0.95f);
        outline.effectDistance = new Vector2(1f, -1f);
        outline.useGraphicAlpha = true;

        RectTransform root = (RectTransform)transform;
        Transform existingHeader = root.Find("Header");
        GameObject headerObject = existingHeader != null
            ? existingHeader.gameObject
            : new GameObject("Header", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform headerRect = headerObject.GetComponent<RectTransform>();
        if (existingHeader == null) headerRect.SetParent(root, false);
        headerRect.anchorMin = new Vector2(0f, 1f);
        headerRect.anchorMax = Vector2.one;
        headerRect.pivot = new Vector2(0.5f, 1f);
        headerRect.sizeDelta = new Vector2(0f, headerHeight);
        headerRect.anchoredPosition = Vector2.zero;
        Image headerImage = headerObject.GetComponent<Image>();
        if (headerImage == null) headerImage = headerObject.AddComponent<Image>();
        headerImage.color = headerColor;
        headerImage.raycastTarget = false;

        Transform existingBody = root.Find("Body");
        GameObject bodyObject = existingBody != null ? existingBody.gameObject : new GameObject("Body", typeof(RectTransform));
        body = bodyObject.GetComponent<RectTransform>();
        if (existingBody == null) body.SetParent(root, false);
        body.anchorMin = Vector2.zero;
        body.anchorMax = Vector2.one;
        body.offsetMin = Vector2.zero;
        body.offsetMax = new Vector2(0f, -headerHeight);

        Transform existingTitle = headerRect.Find("Title");
        GameObject titleObject = existingTitle != null
            ? existingTitle.gameObject
            : new GameObject("Title", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        RectTransform titleRect = titleObject.GetComponent<RectTransform>();
        if (existingTitle == null) titleRect.SetParent(headerRect, false);
        titleRect.anchorMin = Vector2.zero;
        titleRect.anchorMax = Vector2.one;
        titleRect.offsetMin = new Vector2(10f, 0f);
        titleRect.offsetMax = new Vector2(-36f, 0f);
<<<<<<< Updated upstream
        titleLabel = titleObject.GetComponent<Text>();
        if (titleLabel == null) titleLabel = titleObject.AddComponent<Text>();
        if (titleLabel.font == null)
            titleLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        titleLabel.fontSize = 16;
        titleLabel.fontStyle = FontStyle.Bold;
        titleLabel.color = new Color(0.86f, 0.93f, 0.96f, 1f);
        titleLabel.alignment = TextAnchor.MiddleLeft;
=======
        titleLabel = titleObject.GetComponent<TextMeshProUGUI>();
        if (titleLabel == null) titleLabel = titleObject.AddComponent<TextMeshProUGUI>();
        titleLabel.alignment = TextAlignmentOptions.MidlineLeft;
        titleLabel.textWrappingMode = TextWrappingModes.NoWrap;
        titleLabel.overflowMode = TextOverflowModes.Ellipsis;
>>>>>>> Stashed changes
        titleLabel.raycastTarget = false;
        if (string.IsNullOrEmpty(titleLabel.text)) titleLabel.text = "PANEL";

        Transform existingIcon = headerRect.Find("HeaderIcon");
        GameObject iconObject = existingIcon != null
            ? existingIcon.gameObject
            : new GameObject("HeaderIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform iconRect = iconObject.GetComponent<RectTransform>();
        if (existingIcon == null) iconRect.SetParent(headerRect, false);
        iconRect.anchorMin = new Vector2(1f, 0.5f);
        iconRect.anchorMax = new Vector2(1f, 0.5f);
        iconRect.pivot = new Vector2(1f, 0.5f);
        iconRect.anchoredPosition = new Vector2(-8f, 0f);
        iconRect.sizeDelta = new Vector2(20f, 20f);
        iconImage = iconObject.GetComponent<Image>();
        if (iconImage == null) iconImage = iconObject.AddComponent<Image>();
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        iconImage.enabled = iconImage.sprite != null;
    }
}
