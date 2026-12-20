
using UnityEngine;

/// <summary>
/// MapBaker가 만들어 주는 결과 데이터.
/// 목적: 지도 영역(원점/크기)과 높이 범위를 한 곳에 모아서, MapView와 MapMarker가
///       "월드 좌표 ↔ 지도 좌표" 변환에 같은 값을 쓰게 한다.
/// </summary>
[CreateAssetMenu(menuName = "Map/Map Info")]
public class MapInfo : ScriptableObject
{
    public Vector2 originXZ;     // 지도 좌하단(최소 X, 최소 Z)의 월드 좌표
    public float mapSize;        // 지도 한 변의 실제 길이(m)
    public float minHeight;      // 베이크된 최저 높이(m)
    public float maxHeight;      // 베이크된 최고 높이(m)
    public Texture2D colorMap;   // 위에서 찍은 월드 색상
    public Texture2D heightMap;  // 픽셀마다 월드 Y(m)를 저장한 RFloat 텍스처
    [Tooltip("CCTV 1~4의 360도 지형 가시성 (RGBA 순서)")]
    public Texture2D visibilityMap;
    public Vector3[] visibilityOrigins;

    /// <summary>월드 좌표 → 지도 UV (0~1). u = X 방향, v = Z 방향(북쪽이 위).</summary>
    public Vector2 WorldToUV(Vector3 worldPos)
    {
        return new Vector2((worldPos.x - originXZ.x) / mapSize,
                           (worldPos.z - originXZ.y) / mapSize);
    }
}
