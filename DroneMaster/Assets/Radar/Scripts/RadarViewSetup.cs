using UnityEngine;
using UnityEngine.UI;

namespace WarSim.Radar
{
    /// <summary>Fits the prefab radar to its panel, building the layers only when absent.</summary>
    [RequireComponent(typeof(RawImage))]
    public class RadarViewSetup : MonoBehaviour
    {
        [Header("Display")]
        [Min(64)] public float diameter = 320f;
        [Min(1f)] public float displayRangeMeters = 1000f;
        [Min(0.1f)] public float secondsPerRevolution = 4f;
        [Range(0f, 40f)] public float jammingDb;

        private RectTransform radarRoot;
        private float lastAppliedDiameter = -1f;
        public RadarController Controller { get; private set; }

        public void SetJamming(float decibels)
        {
            jammingDb = Mathf.Clamp(decibels, 0f, 40f);
            var network = GetComponentInParent<RadarNetwork>(true);
            if (network) network.JammingDb = jammingDb;
            if (Controller != null) Controller.JammingDb = jammingDb;
        }

        public void SetSectorAlert(int directionIndex, Color color, float alpha = 0.6f)
        {
            if (Controller != null) Controller.SetSectorAlert(directionIndex, color, alpha);
        }

        private void Awake()
        {
            Controller = GetComponent<RadarController>();
            radarRoot = transform.Find("RadarRoot") as RectTransform;
            if (radarRoot == null)
                BuildRadar();
            else
            {
                // Prefabs already wire the plot, blip template, sectors and sweep image.
                if (Controller != null) Controller.DisplayRangeMeters = displayRangeMeters;
                if (radarRoot.TryGetComponent(out RadarSweep sweep))
                    sweep.SecondsPerRevolution = secondsPerRevolution;
            }

            if (Controller) Controller.JammingDb = jammingDb;
            FitToView();
        }

        private void BuildRadar()
        {
            radarRoot = CreateRect("RadarRoot", transform, Vector2.one * diameter, false);
            radarRoot.anchorMin = radarRoot.anchorMax = new Vector2(0.5f, 0.5f);
            radarRoot.anchoredPosition = Vector2.zero;

            CreateImage(radarRoot, "BG", "Radar_BG", Color.white, Vector2.one * diameter);
            Image[] sectors = new Image[4];
            string[] directionNames = { "SectorN", "SectorE", "SectorS", "SectorW" };
            for (int i = 0; i < sectors.Length; i++)
            {
                sectors[i] = CreateImage(radarRoot, directionNames[i], "Radar_Sector90",
                    new Color(1f, 0.75f, 0.25f, 0f), Vector2.one * diameter);
                sectors[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, -90f * i);
            }

            CreateImage(radarRoot, "RangeRings", "Radar_RangeRings", new Color(0.25f, 1f, 0.4f), Vector2.one * diameter);
            Image sweepImage = CreateImage(radarRoot, "Sweep", "Radar_SweepWedge", new Color(0.3f, 1f, 0.45f, 0.8f), Vector2.one * diameter);
            CreateImage(radarRoot, "BaseIcon", "Radar_Icon_Base", new Color(0.35f, 1f, 0.5f), Vector2.one * 40f);

            RectTransform blips = CreateRect("Blips", radarRoot, Vector2.zero, true);
            RawImage noise = CreateRawImage(radarRoot, "Noise", "Radar_Noise_Tile", new Color(1f, 1f, 1f, 0f), Vector2.one * diameter);
            noise.uvRect = new Rect(0f, 0f, 5f, 5f);
            CreateRawImage(radarRoot, "Scanlines", "Radar_Scanlines_Tile", new Color(1f, 1f, 1f, 0.5f), Vector2.one * diameter)
                .uvRect = new Rect(0f, 0f, 5f, 5f);
            CreateImage(radarRoot, "Ticks", "Radar_Ticks", new Color(0.25f, 1f, 0.4f), Vector2.one * diameter);
            CreateImage(radarRoot, "Vignette", "Radar_Vignette", new Color(1f, 1f, 1f, 0.65f), Vector2.one * diameter);
            CreateImage(radarRoot, "Border", "Radar_Border", new Color(0.25f, 1f, 0.4f), Vector2.one * diameter);

            RadarBlip blipTemplate = CreateBlipTemplate(blips);
            RadarSweep sweep = radarRoot.gameObject.AddComponent<RadarSweep>();
            sweep.Initialize(sweepImage.rectTransform, secondsPerRevolution);

            if (Controller == null) Controller = gameObject.AddComponent<RadarController>();
            Controller.Initialize(blips, sweep, blipTemplate, noise, sectors, displayRangeMeters);
        }

        private void LateUpdate()
        {
            if (radarRoot != null) FitToView();
        }

        private void FitToView()
        {
            Rect bounds = ((RectTransform)transform).rect;
            float fitDiameter = Mathf.Max(0f, Mathf.Min(diameter, Mathf.Min(bounds.width, bounds.height)));
            if (Mathf.Approximately(lastAppliedDiameter, fitDiameter)) return;
            lastAppliedDiameter = fitDiameter;
            radarRoot.sizeDelta = Vector2.one * fitDiameter;

            float ratio = fitDiameter / Mathf.Max(1f, diameter);
            for (int i = 0; i < radarRoot.childCount; i++)
            {
                RectTransform child = radarRoot.GetChild(i) as RectTransform;
                if (child == null || child.name == "Blips") continue;
                child.sizeDelta = child.name == "BaseIcon"
                    ? Vector2.one * (40f * ratio)
                    : Vector2.one * fitDiameter;
            }
        }

        private static RectTransform CreateRect(string objectName, Transform parent, Vector2 size, bool stretch)
        {
            GameObject child = new GameObject(objectName, typeof(RectTransform));
            RectTransform rect = child.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.pivot = new Vector2(0.5f, 0.5f);
            if (stretch)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }
            else
            {
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = size;
            }
            return rect;
        }

        private static Image CreateImage(Transform parent, string objectName, string resourceName, Color color, Vector2 size)
        {
            RectTransform rect = CreateRect(objectName, parent, size, false);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = Resources.Load<Sprite>(resourceName);
            image.color = color;
            image.raycastTarget = false;
            image.preserveAspect = true;
            return image;
        }

        private static RawImage CreateRawImage(Transform parent, string objectName, string resourceName, Color color, Vector2 size)
        {
            RectTransform rect = CreateRect(objectName, parent, size, false);
            RawImage image = rect.gameObject.AddComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>(resourceName);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static RadarBlip CreateBlipTemplate(Transform parent)
        {
            RectTransform rect = CreateRect("RadarBlipTemplate", parent, Vector2.zero, false);
            CanvasGroup group = rect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            Image dot = CreateImage(rect, "Dot", "Radar_Blip_Dot", Color.white, Vector2.one * 28f);
            Image ring = CreateImage(rect, "Ring", "Radar_Blip_Ring", new Color(0.3f, 1f, 0.45f, 0f), Vector2.one * 28f);
            Image arrow = CreateImage(rect, "Arrow", "Radar_Blip_Arrow", Color.white, Vector2.one * 18f);
            arrow.rectTransform.anchoredPosition = new Vector2(0f, 13f);

            RadarBlip blip = rect.gameObject.AddComponent<RadarBlip>();
            blip.Initialize(dot, ring, arrow);
            rect.gameObject.SetActive(false);
            return blip;
        }
    }
}
