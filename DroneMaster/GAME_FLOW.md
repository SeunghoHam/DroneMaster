# DroneMaster 동작 개요

Unity 6000.7.1f1 · URP 17.7 · Input System · 시작 씬 `Assets/Scenes/DroneWorks.unity`

## 관제 화면 흐름

```text
DroneWorks → CCTVobj의 카메라 4대 → CCTVMapCanvas 대시보드
                                      ├─ 영상 더블클릭 → CCTV 전체 화면
                                      ├─ M 또는 지도 더블클릭 → 전체 지도
                                      └─ 보조 패널 더블클릭 → 해당 패널 확대
전체 화면 → Esc → 대시보드
```

- 대시보드에서 패널의 제목줄이나 본문을 마우스 왼쪽 버튼으로 더블클릭하면 확대된다. 확대된 CCTV 영상은 더블클릭으로도 닫을 수 있다.
- CCTV 영상을 드래그하면 해당 카메라가 회전하고 지도에 표시되는 시야 범위도 바뀐다.
- 전체 지도에서 휠로 포인터 위치를 중심으로 확대·축소하고 드래그로 이동한다. M을 다시 누르면 지도를 닫는다.
- 보조 패널은 레이더, 소리 감지, 오퍼레이터, 상태 표시로 구성된다.

## 코드 연결

| 영역 | 담당 코드와 역할 |
| --- | --- |
| 입력 | `DefenceInputHandler`가 액션을 활성화하고 `TestPlayer`가 매 프레임 지도와 취소 입력을 확인한다. |
| 화면 | `CCTVMonitor`가 카메라 영상을 연결하고 `CCTVPanelLayoutController`가 화면 배치를 전환한다. |
| 지도 | `MapBaker`로 만든 지도 데이터를 `MapView`가 표시하고 `CCTVRangeInMap`이 카메라 시야를 그린다. |
| 레이더 | `RadarController`가 등록된 `RadarTrackable`의 위치를 레이더 좌표로 변환해 점으로 표시한다. |

씬·프리팹·코드 기준으로 현재 확인되는 플레이 흐름은 관제와 화면 조작까지다. 시작 씬에 배치된 레이더 추적 대상이나 드론 이동·교전·승패 판정 코드는 확인되지 않았다.
