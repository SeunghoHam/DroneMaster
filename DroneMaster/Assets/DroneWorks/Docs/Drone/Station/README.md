# 드론 스테이션

`Assets/Scenes/DroneWorks.unity`에서 플레이하면 `UIManager.DroneContent` 아래에 `Assets/DroneWorks/Prefabs/Drone/Station/Selection/Resources/DroneStationScreen.prefab`을 한 번 생성합니다. 씬에 직접 배치할 필요가 없습니다. `TestPlayer`가 Tab과 Esc를 처리하고, 스테이션과 상단바는 `UIManager.DroneModeChanged`를 함께 받습니다. 즐겨찾기 수와 분할 크기는 상단바의 `SetSelection`에 전달합니다.

홈 화면 프리팹은 `Assets/DroneWorks/Prefabs/Drone/Station/Home/Resources/DroneStationHome.prefab`입니다.

## 화면 사용

- 하단에서 휠, 드래그, 좌우 화살표로 드론 목록을 이동합니다. 거리는 `UIManager.RadarOrigin`(현재 BaseCamp)에서 기체까지의 3차원 직선거리입니다.
- 번호에 마우스를 올리면 커서 옆에 영상 미리보기가 표시됩니다. 클릭하면 그 드론을 선택합니다.
- 별을 눌러 즐겨찾기를 켜고 끕니다. 처음에는 번호순으로 최대 4대를 등록합니다. 0~4대는 2×2, 5~9대는 3×3, 10대 이상은 4×4로 표시합니다. 16대를 넘으면 상단 화살표나 번호로 다른 페이지의 드론을 선택할 수 있습니다.
- 상단 화살표로 즐겨찾기 드론을 순환합니다. 선택과 즐겨찾기는 관제 화면에 다녀와도 유지되고 씬을 다시 로드하면 초기화됩니다.

## 실제 기체 연결

1. 새 드론 프리팹에 `DroneMaster.Station.DroneStationSource`를 붙이고 기체마다 고유한 양의 정수 `Number`를 지정합니다. 런타임 생성 시에는 활성화하기 전에 번호를 설정합니다.
2. 드론이 이미 영상을 출력하면 `FeedTexture`나 `FeedCamera`를 연결합니다. 스테이션은 명시한 텍스처, 카메라의 `targetTexture` 순으로 읽습니다. 외부 카메라의 활성 상태나 렌더 대상을 변경하지 않습니다. CCTV 영상을 공유하면 `CCTVMonitor`가 화면에 표시하거나 녹화 중인 카메라의 렌더링을 유지합니다.
3. 기존 영상이 없으면 `Viewpoint`, `FeedCamera.transform`, 기체의 Transform 순으로 시점을 결정해 스테이션 소유 카메라로 화면에 보이는 영상만 렌더링합니다. 이 카메라와 렌더 텍스처는 관제 복귀 시 렌더링을 멈추고 GPU 텍스처를 해제합니다.
4. 조종 가능 여부에 맞춰 소스 컴포넌트를 켜거나 끕니다. 향후 조종 시스템은 `DroneStationScreen.DroneSelected` 이벤트에서 번호와 소스를 받을 수 있습니다. 현재 클릭은 기체 선택까지 처리합니다.

실제 소스가 하나도 등록된 적이 없으면 DroneWorks 지형을 보는 임시 시점 16개로 UI를 확인할 수 있습니다. 이 경우 선택 이벤트의 소스는 null입니다. 처음 실제 소스가 등록되면 임시 목록을 교체하며, 그 뒤 등록 기체가 모두 사라지면 빈 목록을 표시합니다.
