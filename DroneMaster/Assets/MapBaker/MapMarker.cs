
using System.Collections.Generic;
using System.Runtime.InteropServices;
using TMPro;
using UnityEngine;

/// <summary>
/// 산, 건물, 자연물 같은 기준점(랜드마크)이나 지역명 위치에 붙이는 컴포넌트.
/// 목적: "무엇을, 어디에, 어떤 배율에서" 보여줄지를 데이터로만 가진다.
///       실제 UI 생성과 크기 유지는 MapView가 담당한다(역할 분리).
/// 월드 좌표는 이 오브젝트의 transform.position(X, Z)을 그대로 쓴다.
/// 
/// MapView에서 생성되어있는 MapMarker들을 종합해서 그림
/// </summary>
/// 


// Unity에서 Domain Reload를 비활성화하면 플레이 모드를 종료하고 다시 실행해도 정적 데이터가 남을 수 있습니다.
// 이를 방지하기 위해 Unity 분석기가 정적 데이터의 정리 방식을 명시하도록 요구하면서 발생한 경고입니다.
// AutoStaticsCleanup속성 추가
// partial 클래스 추가
[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public partial class MapMarker : MonoBehaviour
{
    public enum Kind
    {
        Landmark, // 아이콘 + 이름 + 표고
        Region    // 큰 지역명 텍스트만 (아이콘 없음)
    }

    // MapView가 시작할 때 이 목록을 읽어 UI를 만든다
    public static readonly List<MapMarker> All = new List<MapMarker>();

    [Header("표시 내용")]
    public Kind kind = Kind.Landmark;

    public Sprite icon;                  // 원하는 스프라이트 (Landmark만 사용)
    public string displayName = "";

    public bool showAltitude = true;     // 이름 아래에 "해발 00m" 표시 (Landmark만)

    [Header("라벨 스타일")]
    [Tooltip("비워 두면 TextMeshPro의 기본 폰트를 사용합니다. 한글 표시는 한글 글리프가 포함된 TMP 폰트를 지정하세요.")]
    public TMP_FontAsset fontAsset;
    public Color textColor = Color.white;
    [Tooltip("켜면 아래 Font Style을 사용합니다. 끄면 지역명은 굵게, 랜드마크명은 보통 굵기로 표시합니다.")]
    public bool overrideDefaultFontStyle;
    public FontStyles fontStyle = FontStyles.Normal;
    [Tooltip("글자 사이 간격 (TMP 단위)")]
    public float characterSpacing = 0f;
    public Color outlineColor = Color.black;
    [Range(0f, 1f)] public float outlineWidth = 0.25f;

    [Header("지도 표시 규칙")]
    [Tooltip("지도 배율이 이 값 이상일 때 표시")]
    public float minZoom = 1f;           // 지도 배율이 이 값 이상일 때 표시

    [Tooltip("지도 배율이 이 값 이하일 때 표시")]

    public float maxZoom = 99f;          // 지도 배율이 이 값 이하일 때 표시


    [Tooltip("라벨이 겹치면 숫자가 큰 쪽을 남김")]
    public int priority = 0;             // 라벨이 겹치면 숫자가 큰 쪽을 남김

    public Vector2 iconSize = new Vector2(40f, 40f);
    public float fontSize = 22f;

    void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }
    void OnDisable() { All.Remove(this); }
}
