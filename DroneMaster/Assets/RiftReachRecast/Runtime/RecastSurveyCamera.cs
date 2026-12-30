using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RiftReachRecast
{
    /// <summary>예제 씬 전용 자유 카메라입니다. 지형과 충돌하지 않으며 지형 경계 밖으로도 이동합니다.</summary>
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Constants for demo paths contain no scene objects.
    public sealed class RecastSurveyCamera : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float cruise = 23f;
        [SerializeField, Min(0.1f)] private float boost = 76f;
        [SerializeField, Min(0.1f)] private float slow = 5f;
        [SerializeField, Range(.01f, .6f)] private float sensitivity = .145f;

        private struct View
        {
            public readonly Vector3 start, focus;

            public View(Vector3 start, Vector3 focus)
            {
                this.start = start;
                this.focus = focus;
            }
        }

        // 월드 원점에 배치된 예제 맵을 기준으로 한 키보드 상단 1 ~ 8번 시점입니다.
        private static readonly View[] Views =
        {
            new View(new Vector3(-19.8f,92.1f,-161.6f), new Vector3(-6.5f,67.95f,-82.7f)),      // 착륙 기지
            new View(new Vector3(0,17,-48), new Vector3(0,19.77f,-4)),         // 교량 아래
            new View(new Vector3(-310.3f,77.9f,-70.54f), new Vector3(-330,60.4f,-16)),  // 화물 크레인
            new View(new Vector3(-308,129,258), new Vector3(-354,97,318)), // 대형 안테나
            new View(new Vector3(332,81,265), new Vector3(315,76,328)),     // 냉각탑
            new View(new Vector3(12,138,313), new Vector3(-35,96,382)),     // 북부 요새
            new View(new Vector3(48,97,-432), new Vector3(0,65,-365)),      // 남부 예비 기지
            new View(new Vector3(0,990,-555), new Vector3(0,5,-30))         // 전체
        };

        public static void SetView(Transform cameraTransform, int number)
        {
            if (number < 1 || number > Views.Length) return;
            View view = Views[number - 1];
            cameraTransform.position = view.start;
            cameraTransform.LookAt(view.focus);
            var cam = cameraTransform.GetComponent<Camera>();
            if (cam) cam.fieldOfView = LensFor(number);
        }

        private static float LensFor(int number)
        {
            // 16:9, matching the first three Blender reference cameras.
            switch (number)
            {
                case 1: return 57.25f;
                case 2: return 47.89f;
                case 3: return 40.97f;
                default: return 61f;
            }
        }

        // FlightRoutes.csv의 직선 구간을 실제 거리 순으로 따라갑니다. 시선만 부드럽게 보간합니다.
        private sealed class Route
        {
            private readonly Vector3[] points;
            private readonly float[] metres;
            public float Length => metres[metres.Length - 1];

            public Route(params Vector3[] points)
            {
                this.points = points;
                metres = new float[points.Length];
                for (int i = 1; i < points.Length; ++i)
                    metres[i] = metres[i - 1] + (points[i] - points[i - 1]).magnitude;
            }

            public Vector3 At(float distance)
            {
                for (int i = 1; i < points.Length; ++i)
                {
                    if (distance > metres[i]) continue;
                    float t = Mathf.InverseLerp(metres[i - 1], metres[i], distance);
                    return Vector3.Lerp(points[i - 1], points[i], t);
                }
                return points[points.Length - 1];
            }
        }

        private static readonly Route[] Routes =
        {
            new Route( // Z  Alpha
                new Vector3(-49f, 54f, -95f), new Vector3(-49f, 72f, -95f),
                new Vector3(-108f, 89f, -89f), new Vector3(-268f, 115f, -81f),
                new Vector3(-330f, 58f, -43f), new Vector3(-330f, 58f, 12f),
                new Vector3(-345f, 84f, 71f), new Vector3(-367.7f, 67f, 130f),
                new Vector3(-380.3f, 67f, 190f), new Vector3(-387f, 100f, 217f),
                new Vector3(-391f, 109f, 256f), new Vector3(-383f, 114f, 307f)),
            new Route( // X  Bravo
                new Vector3(-17f, 54f, -95f), new Vector3(-17f, 60f, -95f),
                new Vector3(0f, 59f, -79f), new Vector3(0f, 16f, -59f),
                new Vector3(0f, 16f, 69f), new Vector3(-4f, 78f, 119f),
                new Vector3(-12f, 87f, 168f), new Vector3(-25f, 112f, 295f),
                new Vector3(-44f, 114f, 354f)),
            new Route( // C  Charlie
                new Vector3(-49f, 54f, -111f), new Vector3(-49f, 69f, -111f),
                new Vector3(-134f, 75f, -145f), new Vector3(-218.5f, 45f, -163f),
                new Vector3(-261.5f, 45f, -207f), new Vector3(-317f, 75f, -235f),
                new Vector3(-344f, 61f, -277f), new Vector3(-344f, 61f, -328f)),
            new Route( // V  Delta
                new Vector3(-17f, 54f, -111f), new Vector3(-17f, 72f, -111f),
                new Vector3(66f, 83f, -95f), new Vector3(146f, 89f, -49f),
                new Vector3(221f, 98f, 84f), new Vector3(218f, 86f, 139f),
                new Vector3(225f, 60f, 165f), new Vector3(255f, 60f, 211f),
                new Vector3(296f, 88f, 260f), new Vector3(315f, 73f, 300f),
                new Vector3(315f, 73f, 328f), new Vector3(315f, 115f, 328f)),
        };

        private Route route;
        private float travelled;

        private void FollowRoute(float advance, float dt)
        {
            travelled = Mathf.Min(travelled + advance, route.Length);
            Vector3 position = route.At(travelled);
            Vector3 sight = route.At(travelled + 22f) - position;
            if (sight.sqrMagnitude > .00001f)
            {
                float horizontal = Mathf.Sqrt(sight.x * sight.x + sight.z * sight.z);
                float blend = advance == 0f ? 1f : 1f - Mathf.Exp(-9f * dt);
                // 수직 통로에서는 직전 방위각을 유지합니다.
                if (horizontal > .001f)
                    yaw += Mathf.DeltaAngle(yaw, Mathf.Atan2(sight.x, sight.z) * Mathf.Rad2Deg) * blend;
                float tilt = -Mathf.Atan2(sight.y, horizontal) * Mathf.Rad2Deg;
                pitch = Mathf.Lerp(pitch, Mathf.Clamp(tilt, -76f, 76f), blend);
            }
            transform.position = position;
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            UpdateAtmosphere();
            if (travelled >= route.Length) route = null;
        }

        private Vector3 velocity;
        private float yaw, pitch, fogStart, fogEnd, fieldOfView;
        private Vector2 previousPointer;
        private Camera lens;
        private bool dragging;

        private void OnEnable()
        {
            lens = GetComponent<Camera>();
            fieldOfView = lens.fieldOfView;
            fogStart = RenderSettings.fogStartDistance;
            fogEnd = RenderSettings.fogEndDistance;
            ResetMotion();
            UpdateAtmosphere();
        }

        private void OnDisable()
        {
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            if (lens) lens.fieldOfView = fieldOfView;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ResetMotion();
        }

        private void ResetMotion()
        {
            route = null;
            velocity = Vector3.zero;
            dragging = false;
            yaw = transform.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0f, transform.eulerAngles.x);
        }

        private void UpdateAtmosphere()
        {
            // 전경을 볼 때만 안개를 멀리 보냅니다. 낮아지면 원래 설정으로 돌아갑니다.
            float t = Mathf.InverseLerp(150f, 950f, transform.position.y);
            float factor = t * t * (3f - 2f * t);
            float near = Mathf.Lerp(fogStart, 930f, factor);
            float far = Mathf.Lerp(fogEnd, 4200f, factor);
            float fov = Mathf.Lerp(fieldOfView, 57f, factor);
            if (!Mathf.Approximately(RenderSettings.fogStartDistance, near)) RenderSettings.fogStartDistance = near;
            if (!Mathf.Approximately(RenderSettings.fogEndDistance, far)) RenderSettings.fogEndDistance = far;
            if (!Mathf.Approximately(lens.fieldOfView, fov)) lens.fieldOfView = fov;
        }

        private void Update()
        {
            int bookmark = 0, requestedRoute = -1;
            bool cancel = false;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .08f);
            Vector3 move = Vector3.zero;
            bool fast = false, precise = false, looking = false;
            Vector2 pointer = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) bookmark = 1;
                if (kb.digit2Key.wasPressedThisFrame) bookmark = 2;
                if (kb.digit3Key.wasPressedThisFrame) bookmark = 3;
                if (kb.digit4Key.wasPressedThisFrame) bookmark = 4;
                if (kb.digit5Key.wasPressedThisFrame) bookmark = 5;
                if (kb.digit6Key.wasPressedThisFrame) bookmark = 6;
                if (kb.digit7Key.wasPressedThisFrame) bookmark = 7;
                if (kb.digit8Key.wasPressedThisFrame) bookmark = 8;
                if (kb.zKey.wasPressedThisFrame) requestedRoute = 0;
                if (kb.xKey.wasPressedThisFrame) requestedRoute = 1;
                if (kb.cKey.wasPressedThisFrame) requestedRoute = 2;
                if (kb.vKey.wasPressedThisFrame) requestedRoute = 3;
                cancel = kb.escapeKey.wasPressedThisFrame;
                if (kb.wKey.isPressed) move.z++;
                if (kb.sKey.isPressed) move.z--;
                if (kb.dKey.isPressed) move.x++;
                if (kb.aKey.isPressed) move.x--;
                if (kb.eKey.isPressed) move.y++;
                if (kb.qKey.isPressed) move.y--;
                fast = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                precise = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
            }
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                looking = mouse.rightButton.isPressed;
                pointer = mouse.position.ReadValue();
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            for (int i = 0; i < Views.Length; i++)
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) bookmark = i + 1;
            if (Input.GetKeyDown(KeyCode.Z)) requestedRoute = 0;
            if (Input.GetKeyDown(KeyCode.X)) requestedRoute = 1;
            if (Input.GetKeyDown(KeyCode.C)) requestedRoute = 2;
            if (Input.GetKeyDown(KeyCode.V)) requestedRoute = 3;
            cancel = Input.GetKeyDown(KeyCode.Escape);
            if (Input.GetKey(KeyCode.W)) move.z++;
            if (Input.GetKey(KeyCode.S)) move.z--;
            if (Input.GetKey(KeyCode.D)) move.x++;
            if (Input.GetKey(KeyCode.A)) move.x--;
            if (Input.GetKey(KeyCode.E)) move.y++;
            if (Input.GetKey(KeyCode.Q)) move.y--;
            fast = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            precise = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            looking = Input.GetMouseButton(1);
            pointer = Input.mousePosition;
#endif
            if (bookmark != 0)
            {
                SetView(transform, bookmark);
                fieldOfView = LensFor(bookmark);
                ResetMotion();
            }

            else if (requestedRoute >= 0)
            {
                ResetMotion();
                fieldOfView = 61f;
                route = Routes[requestedRoute];
                travelled = 0f;
                FollowRoute(0f, dt);
                return;
            }
            else if (route != null)
            {
                if (cancel || looking || move.sqrMagnitude > 0f) ResetMotion();
                else
                {
                    FollowRoute((precise ? 5f : fast ? 40f : 20f) * dt, dt);
                    return;
                }
            }

            if (looking && dragging)
            {
                Vector2 delta = pointer - previousPointer;
                yaw += sensitivity * delta.x;
                pitch = Mathf.Clamp(pitch - sensitivity * delta.y, -89f, 89f);
                transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            }
            previousPointer = pointer;
            dragging = looking;

            float speed = precise ? slow : fast ? boost : cruise;
            Vector3 heading = transform.forward * move.z + transform.right * move.x + Vector3.up * move.y;
            Vector3 goal = Vector3.ClampMagnitude(heading, 1f) * speed;
            velocity = Vector3.Lerp(velocity, goal, 1f - Mathf.Exp(-11f * dt));
            transform.position += velocity * dt;
            UpdateAtmosphere();
        }
    }
}

