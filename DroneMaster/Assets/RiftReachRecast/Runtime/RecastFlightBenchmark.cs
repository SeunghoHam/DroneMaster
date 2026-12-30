using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace RiftReachRecast
{
    /// <summary>예제 씬의 원점 기준 비행 계측기. F8로 시작하거나 취소합니다.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Constants for demo paths contain no scene objects.
    public sealed class RecastFlightBenchmark : MonoBehaviour
    {
        [Tooltip("측정하는 동안에만 중지할 예제 카메라 컨트롤러입니다.")]
        public Behaviour flightController;
        [Tooltip("원본과 비교할 때 각각 구별할 이름입니다.")]
        public string runLabel = "Recast";
        [Range(1, 10)] public int repeats = 3;
        [Range(1, 30)] public float warmupSeconds = 3f;
        public bool measureGpu = true;

        private static readonly string[] Names = { "Alpha", "Bravo", "Charlie", "Delta" };
        private static readonly float[] Speeds = { 20f, 40f, 20f, 40f };
        private static readonly CultureInfo Number = CultureInfo.InvariantCulture;
        private bool running;
        private Vector3 savedPosition;
        private Quaternion savedRotation;
        private Behaviour pausedController;
        private Coroutine job;
        private float yaw, pitch;
        private FrameTiming[] timing;
        private ulong lastStamp;
        private bool capture;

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

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null || !keyboard.f8Key.wasPressedThisFrame) return;
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (!Input.GetKeyDown(KeyCode.F8)) return;
#else
            return;
#endif
            if (running) CancelBenchmark();
            else RunBenchmark();
        }

        [ContextMenu("Run Flight Benchmark")]
        public void RunBenchmark()
        {
            if (running || !Application.isPlaying || !isActiveAndEnabled) return;
            Camera lens = GetComponent<Camera>();
            if (!lens.isActiveAndEnabled) { Debug.LogWarning("먼저 측정용 카메라를 켜 주세요.", this); return; }
            if (flightController == this || flightController == lens)
            {
                Debug.LogError("카메라 이동 스크립트를 Flight Controller로 지정해 주세요.", this);
                return;
            }
            savedPosition = transform.position;
            savedRotation = transform.rotation;
            pausedController = flightController && flightController.enabled ? flightController : null;
            running = true;
            if (pausedController) pausedController.enabled = false;
            Debug.Log("Rift Reach 비행 측정을 시작합니다. F8로 취소할 수 있습니다.", this);
            job = StartCoroutine(Measure(lens));
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus) { CancelBenchmark(); }
        }

        private void OnDisable() { CancelBenchmark(); }

        [ContextMenu("Cancel Flight Benchmark")]
        public void CancelBenchmark()
        {
            if (!running) return;
            if (job != null) StopCoroutine(job);
            Restore();
            Debug.Log("Rift Reach 측정을 중단했습니다. 미완료 결과는 저장하지 않습니다.", this);
        }

        private void Restore()
        {
            if (!running) return;
            running = false;
            job = null;
            timing = null;
            transform.SetPositionAndRotation(savedPosition, savedRotation);
            if (pausedController) pausedController.enabled = true;
            pausedController = null;
        }

        private void Fly(Route path, float distance, float dt)
        {
            Vector3 position = path.At(distance);
            Vector3 forward = path.At(distance + 22f) - position;
            float horizontal = Mathf.Sqrt(forward.x * forward.x + forward.z * forward.z);
            float blend = dt <= 0f ? 1f : 1f - Mathf.Exp(-9f * dt);
            if (horizontal > .001f)
                yaw += Mathf.DeltaAngle(yaw, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg) * blend;
            if (forward.sqrMagnitude > .00001f)
            {
                float tilt = -Mathf.Atan2(forward.y, horizontal) * Mathf.Rad2Deg;
                pitch = Mathf.Lerp(pitch, Mathf.Clamp(tilt, -76f, 76f), blend);
            }
            transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
        }

        private double ReadGpu()
        {
            if (!capture) return 0;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1u, timing) == 0) return 0;
            var frame = timing[0];
            if (frame.frameStartTimestamp == 0 || frame.frameStartTimestamp == lastStamp) return 0;
            lastStamp = frame.frameStartTimestamp;
            double ms = frame.gpuFrameTime;
            return ms > 0 && !double.IsInfinity(ms) ? ms : 0;
        }

        // Nearest-rank percentiles for this route and pass. Missing GPU samples use empty fields.
        private static string Stats(double[] values, int count)
        {
            if (count == 0) return "0,,,";
            Array.Sort(values, 0, count);
            return string.Format(Number, "{0},{1:F3},{2:F3},{3:F3}", count,
                values[(count * 50 + 99) / 100 - 1], values[(count * 95 + 99) / 100 - 1],
                values[(count * 99 + 99) / 100 - 1]);
        }

        private static string Quote(string value)
        {
            return "\"" + (value ?? "").Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
        }

        private IEnumerator Measure(Camera lens)
        {
            try
            {
                const int Capacity = 65536;
                double[] durations = new double[Capacity];
                double[] gpu = new double[Capacity];
                timing = new FrameTiming[1];
                capture = measureGpu && FrameTimingManager.IsFeatureEnabled();
                lastStamp = 0;
                int laps = Mathf.Clamp(repeats, 1, 10);
                float hold = Mathf.Clamp(warmupSeconds, 1f, 30f);
                var rows = new StringBuilder(8192);
                rows.AppendLine("label,pass,route,speed_mps,warmup_s,frame_n,frame_p50_ms,frame_p95_ms,frame_p99_ms,gpu_n,gpu_p50_ms,gpu_p95_ms,gpu_p99_ms,enabled_cameras_min,enabled_cameras_max,vsync,target_fps,width,height,fov,quality,device_gpu,device_cpu,api,unity,editor");
                for (int pass = 1; pass <= laps; ++pass)
                for (int id = 0; id < Routes.Length; ++id)
                {
                    Route route = Routes[id];
                    yaw = pitch = 0;
                    Fly(route, 0, 0);
                    double start = Time.realtimeSinceStartupAsDouble;
                    do
                    {
                        ReadGpu();
                        yield return null;
                    }
                    while (Time.realtimeSinceStartupAsDouble - start < hold);
                    int cameraMin = Camera.allCamerasCount, cameraMax = cameraMin;
                    int count = 0, gpuCount = 0;
                    float position = 0;
                    double prior = Time.realtimeSinceStartupAsDouble;
                    while (position < route.Length)
                    {
                        yield return null;
                        if (!lens || !lens.isActiveAndEnabled)
                        {
                            Debug.LogWarning("계측 카메라가 비활성화되어 측정을 중단했습니다.", this);
                            yield break;
                        }
                        double now = Time.realtimeSinceStartupAsDouble;
                        double dt = now - prior;
                        if (dt <= 0) continue;
                        prior = now;
                        if (count == Capacity)
                        {
                            Debug.LogWarning("경로별 표본 한도를 초과해 측정을 중단했습니다.", this);
                            yield break;
                        }
                        durations[count++] = dt * 1000.0;
                        int cams = Camera.allCamerasCount;
                        cameraMin = Mathf.Min(cameraMin, cams);
                        cameraMax = Mathf.Max(cameraMax, cams);
                        double gpuMs = ReadGpu();
                        // FrameTimingManager reports a delayed sample. Suppress first warm-up returns.
                        if (gpuMs > 0 && count > 5) gpu[gpuCount++] = gpuMs;
                        position = Mathf.Min(route.Length, position + (float)dt * Speeds[id]);
                        Fly(route, position, (float)dt);
                    }
                    yield return null;
                    rows.AppendFormat(Number,
                        "{0},{1},{2},{3},{4:F1},{5},{6},{7},{8},{9},{10},{11},{12},{13:F2},{14},{15},{16},{17},{18},{19}\n",
                        Quote(runLabel), pass, Names[id], Speeds[id], hold, Stats(durations, count),
                        Stats(gpu, gpuCount), cameraMin, cameraMax, QualitySettings.vSyncCount,
                        Application.targetFrameRate, lens.pixelWidth, lens.pixelHeight, lens.fieldOfView,
                        Quote(QualitySettings.names[QualitySettings.GetQualityLevel()]), Quote(SystemInfo.graphicsDeviceName),
                        Quote(SystemInfo.processorType), SystemInfo.graphicsDeviceType, Application.unityVersion,
                        Application.isEditor);
                }
                string file = "RiftReach-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", Number) + "Z.csv";
                string path = Path.Combine(Application.persistentDataPath, file);
                try
                {
                    File.WriteAllText(path, rows.ToString(), new UTF8Encoding(true));
                    Debug.Log("Rift Reach 비행 측정 완료. 결과 파일 " + path, this);
                }
                catch (Exception ex)
                {
                    Debug.LogError("비행 기록 저장 실패. " + ex.Message + "\n" + rows, this);
                }
            }
            finally { Restore(); }
        }
    }
}

