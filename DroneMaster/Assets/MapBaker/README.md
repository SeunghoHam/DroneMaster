# 월드 미니맵 만들기 (Unity 6 / URP)

이 구성은 정사영 카메라로 월드의 컬러와 카메라 깊이를 캡처합니다. URP의 `MapHeightCaptureFeature`가 깊이 텍스처를 월드 좌표로 복원해 높이(m)를 기록합니다. 높이 캡처는 콜라이더를 사용하지 않으므로 Terrain, 건물, 알파 클리핑된 나무와 장식물도 카메라에서 보이는 표면을 기준으로 반영할 수 있습니다. 지도는 최초 베이크 후 고정 스냅샷으로 사용합니다.

## 1. 씬 자동 구성

Terrain과 지형지물을 씬에 배치한 뒤 Unity 메뉴에서 **Tools → Map → Create Map Scene Setup**을 실행합니다. 이 메뉴가 다음 항목을 만듭니다.

- 씬 bounds를 기준으로 영역, `topY`, `bottomY`를 맞춘 MapBaker
- 지도 Canvas, MapPanel, Content RawImage, MapView
- MapDisplay 머티리얼과 EventSystem
- PC/Mobile 포함 프로젝트 내 URP Renderer Data에 높이 캡처 Renderer Feature

씬을 저장합니다. 기존 MapBaker를 이미 사용 중이면 컴포넌트의 **Install / Repair URP Height Capture Feature** 버튼으로 렌더러 기능만 설치하거나 복구할 수 있습니다. 지도 영역을 다시 계산할 때는 **Fit Map Area to Scene Geometry**를 누릅니다.

`originXZ`는 지도 좌하단의 월드 X/Z이고, `mapSize`는 정사각형 한 변입니다. `topY`와 `bottomY`도 월드 Y입니다. 자동 계산 뒤에도 가장 높은 구조물이 `topY` 아래에 있고, 가장 낮은 지형보다 `bottomY`가 낮은지 확인하세요.

## 2. 맵 마커 지정

산, 건물, 자연물 등 지도에 표시할 오브젝트에 `MapMarker`를 추가합니다. `Display Name`과 원하는 `Icon` 스프라이트를 지정하고, 표고 표시 여부와 확대 배율 범위를 설정합니다. 라벨 스타일에서 TMP 폰트 에셋, 텍스트 색상, 굵기/기울임, 자간, 외곽선 색과 두께를 마커마다 지정할 수 있습니다. 한글을 표시하려면 한글 글리프가 포함된 TMP 폰트 에셋을 `Font Asset`에 지정하세요. `Override Default Font Style`을 끄면 지역명은 굵게, 랜드마크명은 보통 굵기로 표시됩니다. 지역명만 표시하려면 `Kind = Region`으로 선택합니다. 표고는 베이크된 높이 텍스처에서 읽어 `해발 00m`로 붙습니다. `Priority`가 높을수록 겹치는 라벨 중 먼저 남습니다. 지도 범위 밖의 마커는 자동으로 제외됩니다.

랜드마크 오브젝트가 렌더되는 위치에 marker를 붙이세요. 높이값은 카메라에서 가장 먼저 보이는 표면의 월드 Y입니다. 나무 꼭대기나 건물 지붕도 카메라에 보이면 해당 높이로 기록됩니다.

## 3. 지도 베이크

1. Play 모드로 들어갑니다.
2. MapBaker 컴포넌트 메뉴에서 **Bake Map**을 실행합니다.
3. 완료 로그와 `Assets/Maps/Baked/`의 세 에셋을 확인합니다.
4. Play 모드를 종료합니다.

결과 에셋:

- `MapColor.png`: 씬의 실제 머티리얼과 지형 색을 캡처한 색상 맵
- `MapHeight.asset`: 픽셀별 월드 Y를 미터로 기록한 RFloat 텍스처
- `MapInfo.asset`: 지도 좌표, 표고 범위, 두 텍스처를 묶는 설정 에셋

카메라는 월드의 컬러 캡처와 높이 캡처를 한 번씩 렌더링합니다. 매 프레임 다시 촬영하지 않습니다. 지형이나 건물 위치/모양을 변경하면 Bake Map을 다시 실행하세요.

## 4. MapView 연결 및 확인

자동 생성된 MapPanel의 `MapView`에서 `Map Info`에 `Assets/Maps/Baked/MapInfo.asset`을 연결합니다. `Map Image`는 Content의 RawImage로 자동 연결되어 있어야 하며, RawImage에는 `MapDisplay.mat`이 지정되어 있어야 합니다. 머티리얼의 Texture 슬롯은 비워 둡니다. 실행 시 MapView가 MapInfo로부터 색상 텍스처와 높이 텍스처를 연결합니다.

Play 모드에서 스크롤로 확대/축소하고 드래그로 이동합니다. MapPanel은 1080×1080으로 고정된 뷰포트이며 화면 위치도 그대로 유지됩니다. 휠 위치 아래의 지도 좌표를 고정한 채 Content만 확대/축소하고, 드래그도 Content에만 적용합니다. RawImage의 MapDisplay 셰이더가 RectMask2D 클립 사각형을 지원하므로 확대된 지도가 패널 밖의 게임 화면 여백을 덮지 않습니다. 지도와 라벨 위치는 함께 이동하고, 아이콘과 글자는 줌을 바꿔도 화면에서 일정한 크기를 유지합니다.

## 해상도와 성능

`Resolution`은 한 변의 픽셀 수입니다. 1024는 베이크가 빠르고 메모리를 적게 쓰며, 2048은 선명도와 비용의 균형이 좋습니다. 4096은 훨씬 큰 텍스처 메모리를 사용하므로 필요할 때만 선택하세요. 베이크는 수동으로 한 번 수행하며, 런타임 지도 표시에는 캡처 렌더링 비용이 없습니다.

## 참고 사항

- 색상 맵에는 카메라 시점에서 보이는 렌더러가 들어갑니다. UI와 카메라에 포함되지 않은 레이어는 캡처되지 않습니다.
- 높이맵은 카메라 깊이를 기반으로 하므로 콜라이더 설정에 좌우되지 않습니다. 투명 렌더러는 일반적으로 깊이에 기록되지 않기 때문에, 지도 표면으로 표시할 오브젝트는 Opaque 또는 Alpha Clipping 머티리얼을 사용하세요.
- 빌드에서도 런타임 베이크 기능이 필요한 구조는 아닙니다. 이 도구는 에디터에서 Map 에셋을 제작하는 워크플로를 대상으로 합니다.
