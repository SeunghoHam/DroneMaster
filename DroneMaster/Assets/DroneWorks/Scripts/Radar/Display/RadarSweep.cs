using UnityEngine;

namespace WarSim.Radar
{
    /// <summary>
    /// 스윕 이미지를 일정 속도로 회전시키고, 현재 스윕 각도를 다른 스크립트에 제공한다.
    /// 각도 기준: 0° = 북쪽(화면 위), 시계 방향으로 증가.
    /// </summary>
    public class RadarSweep : MonoBehaviour
    {
        [SerializeField] RectTransform sweepImage;                 // Radar_SweepWedge 이미지
        [SerializeField, Min(0.1f)] float secondsPerRevolution = 4f;

        public float SecondsPerRevolution
        {
            get => secondsPerRevolution;
            internal set => secondsPerRevolution = Mathf.Max(0.1f, value);
        }
        public float AngleDeg { get; private set; }
        public float PrevAngleDeg { get; private set; }

        public void Initialize(RectTransform image, float revolutionSeconds = 4f)
        {
            sweepImage = image;
            SecondsPerRevolution = revolutionSeconds;
        }

        public void SetAngle(float angle)
        {
            PrevAngleDeg = AngleDeg;
            AngleDeg = Mathf.Repeat(angle, 360f);
            if (sweepImage) sweepImage.localEulerAngles = new Vector3(0f, 0f, -AngleDeg); // UI의 +Z 회전은 반시계라서 부호 반전
        }

        void Update() => SetAngle(AngleDeg + 360f / secondsPerRevolution * Time.deltaTime);

        /// <summary>이번 프레임에 스윕선이 bearingDeg 방향을 지나갔는지 (360°→0° 경계 포함).</summary>
        public bool Crossed(float bearingDeg)
        {
            if (AngleDeg >= PrevAngleDeg) return bearingDeg > PrevAngleDeg && bearingDeg <= AngleDeg;
            return bearingDeg > PrevAngleDeg || bearingDeg <= AngleDeg;
        }
    }
}
