using UnityEngine;

namespace WarSim.Radar
{
    /// <summary>
    /// 레이더 점 하나. 스윕이 지나갈 때 Ping()으로 갱신되고, 이후 잔광처럼 서서히 사라진다.
    /// 프리팹 구성: 루트(RectTransform, CanvasGroup) + Dot + Ring(선택) + Arrow(선택)
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class RadarBlip : MonoBehaviour
    {
        [SerializeField] UnityEngine.UI.Image dot;     // Radar_Blip_Dot
        [SerializeField] UnityEngine.UI.Image ring;    // Radar_Blip_Ring (핑 파문, 선택)
        [SerializeField] UnityEngine.UI.Image arrow;   // Radar_Blip_Arrow (진행 방향, 선택)
        [SerializeField] float ringSeconds = 0.6f;
        [SerializeField] float ringMaxScale = 2.5f;
        [SerializeField] Color approachColor = new Color(1f, 0.35f, 0.25f);   // 접근 (도플러 청이동 개념)
        [SerializeField] Color recedeColor = new Color(0.35f, 0.75f, 1f);     // 이탈
        [SerializeField] Color neutralColor = new Color(0.4f, 1f, 0.55f);
        [SerializeField, Tooltip("이 속도(m/s) 미만이면 정지/중립으로 표시")] float neutralSpeed = 1f;

        CanvasGroup group;
        RectTransform rt;
        float lastPing = -999f;
        float persistence = 4f;

        public bool IsFaded => Time.time - lastPing >= persistence;

        public void Initialize(UnityEngine.UI.Image dotImage, UnityEngine.UI.Image ringImage, UnityEngine.UI.Image arrowImage)
        {
            dot = dotImage;
            ring = ringImage;
            arrow = arrowImage;
        }

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            rt = (RectTransform)transform;
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        /// <param name="radialSpeed">기지 기준 방사 속도(m/s). 음수 = 접근, 양수 = 이탈</param>
        public void Ping(Vector2 anchoredPos, float radialSpeed, float speed, float headingDeg, float persistenceSeconds)
        {
            rt.anchoredPosition = anchoredPos;
            persistence = Mathf.Max(0.1f, persistenceSeconds);
            lastPing = Time.time;

            Color c = Mathf.Abs(radialSpeed) < neutralSpeed ? neutralColor : (radialSpeed < 0f ? approachColor : recedeColor);
            if (dot) dot.color = c;
            if (ring)
            {
                ring.color = c;
                ring.rectTransform.localScale = Vector3.one;
            }
            if (arrow)
            {
                arrow.enabled = speed >= neutralSpeed;
                arrow.color = c;
                arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, -headingDeg);
            }
        }

        void Update()
        {
            float t = (Time.time - lastPing) / persistence;
            group.alpha = t >= 1f ? 0f : Mathf.Pow(1f - t, 1.5f);

            if (ring)
            {
                float k = (Time.time - lastPing) / ringSeconds;
                bool on = k >= 0f && k < 1f;
                ring.enabled = on;
                if (on)
                {
                    ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, ringMaxScale, k);
                    Color rc = ring.color; rc.a = 1f - k; ring.color = rc;
                }
            }
        }
    }
}
