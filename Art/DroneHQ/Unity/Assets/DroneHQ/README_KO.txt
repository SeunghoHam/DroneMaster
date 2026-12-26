# Drone HQ · Unity 6

이 패키지는 4인 드론 본부의 3D 모델과 Unity 조립 도구를 담고 있습니다. 방 안쪽 기준 크기는 10 × 7.6 m이며, 원점은 바닥 중앙입니다. 화면은 비어 있고 영상과 UI를 직접 연결할 수 있습니다. CCTV에는 물리 조이스틱이 없습니다.

## 처음 설치할 때

1. Unity 6 프로젝트에서 **Assets → Import Package → Custom Package**를 열어 `DroneHQ-Unity6.unitypackage`를 선택하고 전부 가져오세요. 패키지의 기본 경로는 `Assets/DroneHQ`입니다. 처음 프리팹을 생성하기 전까지 이 경로를 유지해 주세요.
2. 컴파일이 끝나면 재생을 멈춘 상태에서 **Tools → Drone HQ → Build Prefabs**를 실행하세요. 현재 프로젝트의 파이프라인에 맞춰 재질을 준비하고 편집 가능한 메시, 재질, 프리팹을 만듭니다.
3. Project 창에서 자동 선택된 `Assets/DroneHQ/Generated/Prefabs/DroneHQ.prefab`을 씬으로 드래그하세요. 위치와 회전을 (0, 0, 0), 스케일을 (1, 1, 1)로 놓으면 전면 스크린이 +Z 방향에 있습니다. 처음 확인할 때는 방 안쪽 (0, 1.65, -0.7)에서 +Z를 바라보세요.

이 조립 작업은 에디터에서 한 번만 하면 됩니다. 재실행 시 기존 생성물을 보존하고 Generated_2 같은 새 폴더를 사용합니다. 스크립트를 별도 어셈블리에서 호출할 경우 해당 asmdef에 DroneHQ.Runtime을 참조로 추가하세요. Unity 패키지와 FBX를 동시에 임포트할 필요는 없습니다.

## 게임 화면 연결

화면과 조작부는 각각 한 장의 독립된 메시입니다. 사용자가 바라보는 면의 왼쪽 아래가 UV (0,0), 오른쪽 위가 (1,1)입니다. 각 화면의 HQDisplay 컴포넌트에서 **Feed**에 Texture 또는 RenderTexture를 넣고 재생하세요. 카메라 영상은 해당 카메라의 Target Texture와 같은 RenderTexture를 할당합니다. 영상 소스, UI 그래픽, 카메라 및 화면 갱신 로직은 게임에서 관리합니다.

| 루트에서 찾을 경로 | 용도 | 화면 비율 | 예시 해상도 |
| --- | --- | --- | --- |
| CCTV_01/CCTV_Screen ~ CCTV_04/CCTV_Screen | 감시 영상 4개 | 16:9 | 1280 × 720 |
| CCTV_01/CCTV_Touch ~ CCTV_04/CCTV_Touch | 감시대 터치 조작부 4개 | 7:2 | 896 × 256 |
| OperatorPanel/Operator_Screen | 오퍼레이터 | 4:3 | 1024 × 768 |
| RadarPanel/Radar_Screen | 레이더 | 16:9 | 1280 × 720 |
| SoundSensePanel/SoundSense_Screen | 음향 감지 | 4:3 | 1024 × 768 |
| OperatorPanel/Operator_Touch, SoundSensePanel/SoundSense_Touch | 좌우 패널 조작부 | 약 4.79:1 | 766 × 160 |
| RadarPanel/Radar_Touch | 중앙 조작부 | 7:1 | 1120 × 160 |
| Research/ResearchTable/Table_Touch | 연구대 상판 | 약 2.22:1 | 1024 × 462 |
| Fabrication/FabricationTable/Table_Touch | 제작대 상판 | 약 2.22:1 | 1024 × 462 |

CCTV는 단일 프리팹을 네 번 회전 배치했습니다. 각 인스턴스의 Feed를 따로 지정하면 다른 CCTV에 영향을 주지 않습니다. 공용 재질의 텍스처를 직접 수정하면 공용 재질 사용처가 함께 바뀔 수 있습니다. 조립 장치의 팔과 드론, 투영된 홀로그램이 상판 중앙을 가리므로 중요한 버튼은 가장자리나 플레이어 쪽에 두세요.

## 홀로그램과 영상 전환

연구대의 `Research/Hologram` 게임 오브젝트를 비활성화하면 투영선과 분해도만 사라집니다. 연구대와 터치 입력면은 남습니다. 연구대 루트의 HQResearch 컴포넌트에 UnityEvent를 연결해 `ToggleHologram()` 또는 `SetHologram(bool)`을 호출할 수 있습니다. 게임 코드에서는 아래처럼 사용하세요. 예시 스크립트에는 화면과 연구대 컴포넌트를 각각 연결합니다.

```csharp
using DroneHQ;
using UnityEngine;

public sealed class HQBindingExample : MonoBehaviour
{
    [SerializeField] HQDisplay firstCameraScreen;
    [SerializeField] HQResearch research;

    public void Connect(Texture feed) => firstCameraScreen.SetFeed(feed);
    public void Disconnect() => firstCameraScreen.SetFeed(null);
    public void ShowProjection(bool visible) => research.SetHologram(visible);
}
```

패키지에는 별도 예제 오브젝트가 없습니다. HQDisplay는 재생 시작 시 Feed를 연결하고 이후에는 SetFeed를 호출할 때만 바꿉니다. 화면을 가리기만 할 경우 연결된 카메라의 렌더링은 계속될 수 있으니 갱신 비용은 카메라 쪽에서 조절하세요.

## 모델 구성

- `Floor` 한 개와 `Wall_Long`, `Wall_Side`, `Wall_Bevel` 세 종류의 벽을 사용합니다. 벽 앞면과 기기 전면은 로컬 -Z를 향합니다. 벽의 축은 바닥과 만나는 내측 중심입니다.
- `CCTV`의 크기는 약 1.73 × 0.90 × 2.11 m입니다. 영상 화면과 터치 화면의 위치는 조작대에 맞게 들어 있습니다.
- 연구와 제작은 같은 `Workstation` 모델을 씁니다. 작업대 크기는 2.44 × 1.16 × 0.94 m입니다. 드론, 홀로그램, 팔은 별개의 프리팹입니다.
- `Arm`의 관절은 ArmBase → ArmLower → ArmUpper → ArmTool 순입니다. 받침은 로컬 Y축, 나머지 관절은 로컬 Z축 회전을 기준으로 잡았습니다. 제작대 좌우에 같은 팔 모델을 사용했습니다.
- 작업대 위 드론은 정적 전시·제작용입니다. 비행 물리, 프로펠러 애니메이션 및 제작 연출은 포함하지 않았습니다.
- 본체의 UV0는 반복 재질용 투영 좌표입니다. Unity 조립 단계에서 바닥, 벽, 기기 본체에 보조 UV 생성을 요청합니다. 최종 라이트맵 해상도, 베이크, 씬 조명은 프로젝트에 맞춰 설정하세요.
- 화면의 전용 셰이더는 무조명 재질입니다. 어두운 화면은 영상이 연결되지 않은 초기 상태입니다. 일반 재질은 기본 렌더러와 URP Lit을 우선 고려했습니다. HDRP와 사용자 정의 파이프라인에서는 셰이더 조정이 필요할 수 있습니다.
- 바닥과 벽, 기기에는 단순 BoxCollider를 설정합니다. 터치 지점 판정, 플레이어 상호작용, 멀티플레이 동기화, 출입문, 천장, 카메라, 플레이어, 광원은 포함하지 않았습니다. 화면 터치 좌표가 필요하면 해당 화면에 전용 레이어를 지정하고 2개 삼각형으로 된 표시 메시를 MeshCollider에 할당해 화면 레이어만 레이캐스트하세요.
- 프리뷰는 Blender에서 전체 모델을 렌더링한 결과입니다. 조감도에서는 방 안이 보이도록 뒤쪽 벽과 붙어 있는 뒤 모서리 벽 2개를 숨겼습니다. 실제 조립본의 벽은 모두 포함합니다. 두 후면 CCTV는 플레이어가 있는 방 중앙을 향합니다.

## 검증 범위

- 조립 데이터는 프리팹 15종, 고유 메시 24개, 전체 배치 66,636 삼각형, 화면 16개, BoxCollider 25개로 구성됩니다. 홀로그램을 끄면 5,936개 삼각형이 표시 대상에서 빠집니다.
- Blender의 FBX·GLB 재임포트, 메시와 UV, Unity용 데이터 참조 및 개수는 확인했습니다. Unity 에디터에서 임포트, 셰이더 컴파일, 플레이 모드 실행은 확인하지 못했습니다.
