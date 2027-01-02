using System;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DroneMaster.Station
{
    public sealed class DroneCraftPanel : MonoBehaviour
    {
        [Serializable]
        private class GradeImages
        {
            public Sprite C = null, B = null, A = null, S = null;
            public Sprite Get(int grade) => grade switch { 0 => C, 1 => B, 2 => A, _ => S };
        }

        [SerializeField] private RectTransform header, research, production;
        [Header("Workshop artwork")]
        [SerializeField] private Texture2D partSheet;
        [Header("Part sprites (empty slots use the temporary sheet)")]
        [SerializeField] private GradeImages frame = new(), engine = new(), battery = new(),
            cameraModule = new(), payload = new();

        private static readonly string[] Parts = { "기체", "엔진", "배터리", "카메라", "부착물" };
        private const int StepCount = 4;
        private static readonly string[] Titles = {
            "기본 경량 뼈대", "강화 합금 하우징", "카본 에어로 바디", "스텔스 나노 티타늄 복합 장갑",
            "기본 모터 · 2엽 프로펠러", "고토크 모터 · 3엽 강화 로터", "하이브리드 카본 로터 · 방열 핀", "덕티드 팬 · 플라즈마 터보 추진체",
            "기본 리튬팩", "밀폐형 러기드 배터리", "방열 핀 · 잔량 LED 배터리", "양자 전고체 코어 셀",
            "기본 광학 · 싱글 렌즈", "야간투시 · 듀얼 IR", "열화상 · 대형 열 감지 렌즈", "투과 탐지 · 복합 라이다",
            "폭탄 · 드롭형 랙", "전파방해 · 재밍 모듈", "지원 · 보급 및 구조 모듈", "미사일 · 정밀 유도 런처"
        };
        private static readonly Color32 Ink = new(5, 14, 23, 255), Slate = new(15, 32, 47, 255),
            Line = new(43, 68, 86, 255), Mint = new(86, 245, 184, 255), Ice = new(174, 202, 222, 255),
            White = new(238, 246, 255, 255), Dim = new(124, 149, 168, 255);

        [SerializeField] private WorkshopModel model;
        private static readonly string[] Effects = {
            "경량 프레임 해금", "측면 합금 하우징 추가", "카본 공력 패널 추가", "후방 복합 장갑 추가",
            "2엽 프로펠러 해금", "3엽 강화 로터 장착", "4엽 카본 로터 장착", "덕티드 팬 추진부 해금",
            "리튬 전원 모듈 해금", "밀폐형 케이스 장착", "방열 핀과 잔량 표시등 추가", "전고체 코어 해금",
            "단일 광학 렌즈 해금", "야간 관측용 듀얼 렌즈 해금", "열 감지용 대구경 렌즈 해금", "복합 센서 어레이 해금",
            "하부 드롭 랙 해금", "전파 방해 모듈 해금", "보급 및 구조 모듈 해금", "유도 런처 모듈 해금"
        };
        private GradeImages[] icons;
        private DroneFieldTablet tablet;
        private Action close;
        [Serializable]
        private sealed class PartTag
        {
            public Button button = null;
            public TMP_Text caption = null;
            public Image stem = null, leader = null, pin = null;
            public Image equippedOutline = null, symbol = null;
            public Image[] steps = null;
        }

        [Serializable]
        private sealed class GradeCard
        {
            public Button button = null;
            public TMP_Text caption = null;
            public RawImage fallback = null;
            public Image art = null;
            public GameObject locked = null;
        }

        [Header("Shared controls")]
        [SerializeField] private RawImage viewport;
        [SerializeField] private EventTrigger gestures;
        [SerializeField] private Button closeButton, researchTab, productionTab;
        [SerializeField] private TMP_Text message, hint;
        [Header("Research")]
        [SerializeField] private PartTag[] researchTags;
        [SerializeField] private Button unlock;
        [SerializeField] private Image nextArt, researchIcon, productionIcon;
        [SerializeField] private TMP_Text nextName, effect;
        [Header("Production")]
        [SerializeField] private RectTransform overview, focusPanel;
        [SerializeField] private PartTag[] productionTags;
        [SerializeField] private GradeCard[] cards;
        [SerializeField] private Button assemble, backButton;
        [SerializeField] private TMP_Text detail, status;
        [Header("Production · Part colors")]
        [SerializeField] private Color emptyBackground = Slate;
        [SerializeField] private Color emptyText = Ice;
        [SerializeField] private Color equippedBackground = new Color32(15, 66, 60, 255);
        [SerializeField] private Color equippedText = Mint;
        [SerializeField] private Color equippedBorder = Mint;
        [SerializeField] private Color hoverBackground = new Color32(22, 78, 73, 255);

        private RectTransform[] sections;
        private readonly int[] unlocked = new int[Parts.Length];
        private readonly int[] equipped = new int[Parts.Length]; // Start with the five basic parts.
        private int part;
        private bool researching, focused;

        internal void Open(bool researchFirst, DroneFieldTablet owner, Action exit)
        {
            tablet = owner;
            close = exit;
            if (sections == null) Bind();
            gameObject.SetActive(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Fit();
            Switch(researchFirst);
        }

        private void OnDisable()
        {
            if (model) model.Show(false);
        }

        internal bool Back()
        {
            if (!focused) return false;
            Overview();
            return true;
        }

        internal void ReadTabs()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.qKey.wasPressedThisFrame) Switch(true);
            else if (keyboard != null && keyboard.eKey.wasPressedThisFrame) Switch(false);
            if (Mouse.current?.rightButton.wasPressedThisFrame == true) Back();
        }

        private void Switch(bool plan)
        {
            researching = plan;
            focused = false;
            research.gameObject.SetActive(plan);
            production.gameObject.SetActive(!plan);
            model.Show(true);
            model.View(-1,plan,true);
            Refresh();
        }

        private void Overview()
        {
            focused = false;
            model.View(-1,false);
            Refresh();
        }

        private void Choose(int index)
        {
            part = index;
            if (!researching)
            {
                focused = true;
                model.View(part,false);
            }
            Refresh();
        }

        private void Research()
        {
            if (unlocked[part] == 3) return;
            unlocked[part]++;
            Refresh($"{Parts[part]} {Titles[part*4+unlocked[part]]} 연구 완료");
        }

        private void ApplyPart(int grade)
        {
            if (!focused || grade > unlocked[part]) return;
            equipped[part] = grade;
            Refresh($"{Parts[part]} {Titles[part*4+grade]} 적용 완료");
        }

        private void Assemble()
        {
            var parts = new System.Collections.Generic.List<string>(Parts.Length);
            for (int i=0;i<5;i++)
            {
                if (equipped[i]<0 || equipped[i]>unlocked[i]) continue;
                int id = i*4+equipped[i];
                parts.Add($"{Parts[i]} · {Titles[id]}");
            }
            tablet.Store(parts.ToArray());
            Refresh("조립 완료 · 드론 1대를 저장고에 보관했습니다.");
        }

        private void Bind()
        {
            icons = new[] { frame, engine, battery, cameraModule, payload };
            sections = new[] { header, research, production };
            viewport.texture = model.Texture;
            foreach (var label in GetComponentsInChildren<TMP_Text>(true))
                if (!label.font || label.font.name == "Paperlogy-7Bold SDF")
                    label.font = tablet.WorkshopFont;

            closeButton.onClick.AddListener(() => close());
            researchTab.onClick.AddListener(() => Switch(true));
            productionTab.onClick.AddListener(() => Switch(false));
            unlock.onClick.AddListener(Research);
            assemble.onClick.AddListener(Assemble);
            backButton.onClick.AddListener(Overview);
            for (int i=0;i<Parts.Length;i++)
            {
                int index = i;
                BindTag(researchTags[i],index);
                BindTag(productionTags[i],index);
            }
            for (int g=0;g<StepCount;g++)
            {
                int grade = g;
                cards[g].button.onClick.AddListener(() => ApplyPart(grade));
            }

            void Listen(EventTriggerType type, Action<PointerEventData> handler)
            {
                var entry = new EventTrigger.Entry { eventID=type };
                entry.callback.AddListener(data => handler((PointerEventData)data));
                gestures.triggers.Add(entry);
            }
            Listen(EventTriggerType.Drag, e => {
                e.eligibleForClick = false;
                if (!researching && e.button == PointerEventData.InputButton.Left)
                    model.Orbit(e.delta/Mathf.Max(.1f,header.lossyScale.x),0);
            });
            Listen(EventTriggerType.Scroll, e => { if (!researching) model.Orbit(Vector2.zero,Mathf.Sign(e.scrollDelta.y)); });
            Listen(EventTriggerType.PointerClick, e => {
                if (focused || e.button != PointerEventData.InputButton.Left) return;
                int hit = Hit(e.position);
                if (hit >= 0) Choose(hit);
            });

        }

        private void BindTag(PartTag tag, int index)
        {
            tag.button.onClick.AddListener(() => Choose(index));
            tag.stem.gameObject.SetActive(true);
            tag.leader.gameObject.SetActive(true);
            tag.pin.gameObject.SetActive(true);
        }

        private void Refresh(string note = "")
        {
            message.text = note;
            hint.text = researching ? "부위를 선택해 다음 연구 단계를 확인하세요" :
                focused ? "연구한 부품을 클릭하면 바로 장착됩니다     ·     우클릭  전체 보기" :
                "드래그  회전      /      휠  확대 · 축소      /      부위 또는 라벨 클릭  부품 선택";
            Style(researchTab,researching);
            Style(productionTab,!researching);
            researchIcon.color = researching ? Ink : Ice;
            productionIcon.color = researching ? Ice : Ink;
            message.rectTransform.anchoredPosition = researching ? new Vector2(474,-947) : new Vector2(1010,-972);
            hint.rectTransform.anchoredPosition = researching ? new Vector2(474,-996) : new Vector2(1010,-1012);
            message.rectTransform.sizeDelta = hint.rectTransform.sizeDelta = new Vector2(researching ? 720 : 1260,40);
            viewport.rectTransform.anchoredPosition = researching ? new Vector2(1012,-444) : new Vector2(1012,-508);
            overview.gameObject.SetActive(!focused);
            focusPanel.gameObject.SetActive(focused);
            for (int i=0;i<Parts.Length;i++)
            {
                model.Set(i, researching ? unlocked[i] : equipped[i]);
                researchTags[i].caption.text = Parts[i];
                productionTags[i].caption.text = Parts[i]+(equipped[i]<0 ? "    미장착" : "    장착 중");
                for(int g=0;g<StepCount;g++) researchTags[i].steps[g].color = unlocked[i]>=g ? Mint : Line;
            }
            if (researching)
            {
                int next = unlocked[part]+1;
                int id = part*4+Mathf.Min(3,next);
                nextArt.sprite = icons[part].Get(id%StepCount);
                nextName.text = Titles[id];
                effect.text = next==4 ? "모든 연구를 완료했습니다." : Effects[id];
                ActionState(unlock,next<4,next<4?"연구":"연구 완료");
            }
            else if (!focused)
            {
                ActionState(assemble,Array.Exists(equipped, grade => grade >= 0),"드론 조립");
            }
            else
            {
                for (int g=0;g<4;g++)
                {
                    var card = cards[g];
                    bool locked = g>unlocked[part], active = g==equipped[part];
                    Artwork(card,part*4+g);
                    card.locked.SetActive(locked);
                    card.button.interactable = !locked;
                    card.button.targetGraphic.color = active ? Mint : Line;
                    string state = locked ? "미연구" : active ? "장착 중" : "장착 가능";
                    card.caption.text = state;
                    card.caption.color = active ? Mint : locked ? Dim : Ice;
                }
                int current = equipped[part];
                detail.text = current<0 ? $"{Parts[part]}    미장착" : $"{Parts[part]}    장착 중\n{Titles[part*4+current]}";
                status.text = $"연구 진행    {unlocked[part]+1} / {StepCount}";
            }
        }

        private void Artwork(GradeCard card, int id)
        {
            int p = id / 4, g = id % 4;
            Sprite sprite = icons[p].Get(g);
            card.art.gameObject.SetActive(sprite != null);
            card.fallback.gameObject.SetActive(!sprite);
            card.art.sprite = sprite;
            if (sprite) return;
            var image = card.fallback;
            // The approved concept sheet has four columns and five rows in its upper panel.
            image.texture = partSheet;
            var crop = new Rect(174+g*131, 1619-225-p*68, 104, 54);
            if (p == 1)
                crop = new Rect(18+g*240, 1619-1490, 210, 158);
            image.uvRect = new Rect(crop.x/971, crop.y/1619, crop.width/971, crop.height/1619);
        }

        private int Hit(Vector2 pointer)
        {
            var rect = viewport.rectTransform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,pointer,null,out var local) ||
                !rect.rect.Contains(local)) return -1;
            return model.Pick(Rect.PointToNormalized(rect.rect,local));
        }

        private static void Segment(Image graphic, Vector2 a, Vector2 b, Color color)
        {
            var rect = graphic.rectTransform;
            var delta = b-a;
            rect.anchoredPosition = (a+b)*.5f;
            rect.sizeDelta = new Vector2(delta.magnitude,1.6f);
            rect.localRotation = Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
            graphic.color = color;
        }

        private void LateUpdate()
        {
            if (sections == null || !model) return;
            Fit();
            model.Tick();
            if (focused)
            {
                model.Highlight(part);
                return;
            }
            var tags = researching ? researchTags : productionTags;
            var mouse = Mouse.current;
            Vector2 pointer = mouse == null ? new Vector2(-1,-1) : mouse.position.ReadValue();
            int hover = Hit(pointer);
            for (int i=0;i<tags.Length;i++)
                if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)tags[i].button.transform,pointer))
                    hover = i;
            int hot = hover>=0 ? hover : researching ? part : -1;
            model.Highlight(hot);
            for (int i=0;i<tags.Length;i++)
            {
                var tag = tags[i];
                var rect = (RectTransform)tag.button.transform;
                var parent = (RectTransform)tag.pin.transform.parent;
                var view = viewport.rectTransform;
                Vector2 pin = model.Pin(i);
                Vector2 end = parent.InverseTransformPoint(view.TransformPoint(Rect.NormalizedToPoint(view.rect,pin)));
                Vector2 middle = parent.InverseTransformPoint(view.TransformPoint(view.rect.center));
                bool left = parent.InverseTransformPoint(rect.TransformPoint(rect.rect.center)).x < middle.x;
                Vector2 start = parent.InverseTransformPoint(rect.TransformPoint(new Vector2(
                    left ? rect.rect.xMax : rect.rect.xMin, rect.rect.center.y)));
                bool below = researching && i == 4;
                if (below) start = parent.InverseTransformPoint(rect.TransformPoint(new Vector2(0,rect.rect.yMax)));
                Vector2 origin = new Vector2(parent.rect.xMin,parent.rect.yMax);
                end -= origin;
                start -= origin;
                var elbow = start+(below ? Vector2.up*42 : Vector2.right*(left?54:-54));
                Color color = hot==i || (researching && i==part) ? Mint : Ice;
                if (researching) tag.symbol.color = color;
                bool equippedPart = !researching && equipped[i] >= 0;
                tag.button.targetGraphic.color = hot==i ? hoverBackground :
                    researching ? Slate : equippedPart ? equippedBackground : emptyBackground;
                tag.caption.color = researching ? color : equippedPart ? equippedText : hot==i ? Mint : emptyText;
                if (tag.equippedOutline)
                {
                    tag.equippedOutline.gameObject.SetActive(researching || equippedPart);
                    tag.equippedOutline.color = researching ? color : equippedBorder;
                }
                Segment(tag.stem,start,elbow,color);
                Segment(tag.leader,elbow,end,color);
                tag.pin.rectTransform.anchoredPosition = end;
                tag.pin.rectTransform.sizeDelta = Vector2.one*(hot==i?18:12);
                tag.pin.color = color;
            }
        }

        private void Fit()
        {
            var root = (RectTransform)transform;
            var safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0 || root.lossyScale.x <= 0) return;
            float scale = Mathf.Min(safe.width/1920f, safe.height/1080f) / root.lossyScale.x;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, safe.center, null, out var center);
            foreach (var section in sections)
            {
                section.localScale = Vector3.one * scale;
                section.anchoredPosition = center;
            }
        }

        private static void ActionState(Button button, bool available, string text)
        {
            button.interactable = available;
            Style(button, available, text);
        }

        private static void Style(Button button, bool active, string text = null)
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (text != null) label.text = text;
            label.color = active ? Ink : White;
            button.targetGraphic.color = active ? Mint : Line;
        }
    }
}
