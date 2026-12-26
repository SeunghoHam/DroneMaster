# DroneWorks 리소스 안내

`Assets/DroneWorks`는 리소스 종류 아래에 사용처를 구분합니다. 지도와 드론처럼 같은 기능이라도 배치할 오브젝트는 `Prefabs`에서, 동작을 바꾸려면 `Scripts`에서 찾으세요.

## 씬

| 용도 | 씬 |
| --- | --- |
| 드론 스테이션과 비행 · 기본 빌드 씬 | [DroneWorks](../Scenes/DroneWorks.unity) |
| CCTV와 지도, 레이더 점검 | [CCTVWorks](Scenes/CCTV/CCTVWorks.unity) |
| 1인칭 관제실 | [DroneHQ](Scenes/HQ/DroneHQ.unity) |
| 외부 맵과 기지 | [RiftOutpost](Scenes/RiftOutpost/RiftOutpost.unity) |

## 자주 찾는 작업

| 작업 | 경로 |
| --- | --- |
| 관제 화면 전환 | [TestPlayer](Scripts/Player/ControlRoom/TestPlayer.cs) · [입력 처리](Scripts/Input/Shared/DefenceInputHandler.cs) · [공용 액션](Input/Shared/InputSystem_Actions.inputactions) |
| CCTV | [영상](Scripts/CCTV/Feeds) · [관제 패널](Scripts/CCTV/Dashboard) · [편집 도구](Scripts/CCTV/Editor) · [프리팹](Prefabs/CCTV) · [렌더 텍스처](../CCTV/RenderTextures) |
| 지도 | [베이크](Scripts/Map/Baking) · [표시](Scripts/Map/Display) · [그리기](Scripts/Map/Drawing) · [결과 데이터](../Maps/Baked) · [설정 안내](Docs/Map/README.md) |
| 레이더 | [탐지](Scripts/Radar/Detection) · [표시](Scripts/Radar/Display) · [이미지](Textures/Radar/Resources) · [설정 안내](Docs/Radar/README.md) |
| 공용 UI | [UIManager](Scripts/UI/Shared/UIManager.cs) · [캔버스](Prefabs/UI/Shared) · [상단바](Prefabs/UI/StationTopBar) · [아이콘](Textures/UI/StationTopBar) · [폰트](Fonts/Shared/Resources/Font) |
| 공용 지형과 렌더링 | [지형](Data/Terrain/Shared) · [PC와 모바일 URP](Profiles/Rendering/URP) · [볼륨](Profiles/Rendering/Volumes) |
| 비행 물리와 조종권 | [DroneMotor.cs](Scripts/Drone/Flight/DroneMotor.cs) · [DronePilot.cs](Scripts/Drone/Flight/DronePilot.cs) · [조작 안내](Docs/Drone/Flight/README.md) |
| 드론 입력 | [DroneActions.inputactions](Input/Drone/Flight/Resources/DroneActions.inputactions) |
| 스테이션 | [홈](Scripts/Drone/Station/Home) · [기체 선택](Scripts/Drone/Station/Selection) · [미리보기](Scripts/Drone/Station/Preview) · [연결 안내](Docs/Drone/Station/README.md) |
| 스테이션 UI | [프리팹](Prefabs/Drone/Station) · [아이콘과 배경](Textures/Drone/Station) · [폰트](Fonts/Drone/Station) |
| 관제실 | [조립 프리팹](Prefabs/HQ/Interior/DroneHQ.prefab) · [장비](Prefabs/HQ/Interior/Consoles) · [정면 화면](Textures/HQ/Interior/FrontDisplays) · [조립 안내](Docs/HQ/Interior/README_KO.txt) |
| 1인칭 이동과 외부 맵 미리보기 | [FirstPersonWalk.cs](Scripts/Player/FirstPerson/FirstPersonWalk.cs) · [RiftMapPreview.cs](Scripts/Preview/RiftOutpost/RiftMapPreview.cs) |
| 아군·상대 본부 | [HiddenHQ.prefab](Prefabs/HQ/Exterior/HiddenHQ.prefab) · [RivalHQ.prefab](Prefabs/HQ/Exterior/RivalHQ.prefab) |
| 협곡 | [전체 맵](Prefabs/RiftOutpost/RiftOutpost.prefab) · [거점](Prefabs/RiftOutpost/Sites) · [개별 모듈](Prefabs/RiftOutpost/Modules) · [배치 안내](Docs/RiftOutpost/Layout_KO.txt) |
| 강물·가스 | [물살](Materials/RiftOutpost/River/Fissure.mat) · [파티클](Prefabs/RiftOutpost/Modules/Atmosphere) · [셰이더](Shaders/RiftOutpost) |

## 분류 기준

- `Scripts`는 동작과 편집 도구, `Prefabs`는 배치할 오브젝트, `Meshes`는 형태, `Materials`는 표면, `Textures`는 이미지, `Shaders`는 렌더링 코드입니다.
- `Input`은 조작 설정, `Fonts`는 글꼴, `Profiles`는 렌더링 설정, `Data`는 지형·지도 데이터와 조립 원본, `Docs`는 사용 안내입니다.
- `HQ/Interior`는 실내, `HQ/Exterior`는 외부 벙커입니다. `RiftOutpost/Sites`에는 일반 이착륙 시설, 북쪽 야영지, 산업 단지와 교량·아치를 구분했습니다.
- `Resources`는 사용처별로 두되 그 아래 상대 경로와 파일 이름은 유지합니다. 예를 들어 공용 폰트는 `Font/Paperlogy-7Bold SDF`로 읽습니다.
- 지도 베이크 결과는 씬 이름으로 찾습니다. 색상, 높이, 가시성 텍스처는 해당 `MapInfo.asset`과 함께 관리합니다.
- Unity 템플릿의 `TutorialInfo`, `Readme.asset`과 TextMesh Pro 기본 리소스는 기존 위치에서 관리합니다.
- HQ의 런타임 스크립트와 편집기 스크립트는 각각 `Scripts/HQ/Runtime`과 `Scripts/HQ/Editor`의 어셈블리 정의를 따릅니다. 조립 원본은 `Data/HQ/Editor`에 있어 플레이어 빌드에서 제외됩니다.
