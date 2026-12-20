# DroneMaster 개체별 레이더

## Inspector

관측할 GameObject에 Radar Sensor 하나를 추가합니다. 별도 표적 컴포넌트는 필요하지 않습니다.
상대가 이 물체를 찾을 수 있도록 루트 오브젝트에 해당 태그를 지정합니다.

| 개체 | Tag | Detection Range (m) | Seconds Per Revolution (초) | Target Tags |
|---|---|---:|---:|---|
| CCTVWorks 및 DroneWorks의 BaseCamp | BaseCamp | 100 | 4 | Drone |
| CCTVWorks의 TestDrone | Drone | 80 | 2 | Drone, BaseCamp |

- 회전 주기가 짧을수록 회전선이 빠릅니다. 각 센서의 탐지 거리 하나가 해당 센서의 모든 대상 태그에 적용됩니다.
- Target Tags에는 Tags and Layers에 등록한 태그 이름을 대소문자까지 일치시켜 입력합니다. 관측자 자신과 중복 태그는 제외됩니다.
- 수평 XZ 거리를 사용합니다. 고도와 지형 차폐는 반영하지 않습니다.
- UIManager Canvas의 Radar Network 하나가 활성 센서 목록과 태그 검색 결과를 공유합니다. 센서는 활성화 시 자동 등록됩니다.
  태그 목록은 기본 0.25초마다, 위치는 매 프레임 갱신됩니다. 전역 재밍은 유효 거리에 10^(-dB/40)을 곱합니다.

## 화면과 게임 코드

Radar Controller의 Observer Override가 비어 있으면 UIManager의 Radar Origin을 표시합니다.
드론 시점을 보려면 드론의 Radar Sensor가 붙은 Transform을 지정하거나 controller.Observer에 대입합니다.
센서의 거리 설정이 바깥 링에 대응합니다. +Z는 위, +X는 오른쪽입니다.
회전선이 대상을 지날 때의 상대 좌표에 붉은 점을 표시합니다. 마지막 관측 기록은 해당 센서의 한 회전 동안 유지됩니다.
세 패널은 프리팹에 배치한 RadarEchoLayer를 사용합니다. RadarViewSetup의 개별 회전 시간과 표시 거리는 독립형 레이더용입니다.

게임 코드에서는 개별 RadarSensor.Detected 또는 전체 RadarNetwork.Detected 이벤트를 구독합니다.
RadarNetwork.Contact에는 Observer, Target, WorldPosition, OffsetXZ, Distance, RangeMeters, TimeSeen이 포함됩니다.

~~~csharp
if (sensor.TryGetContact(otherDrone, out var hit))
{
    Vector2 mapPoint = mapView.WorldToContentPosition(hit.WorldPosition);
}
~~~

전체 네트워크에서는 network.TryGetContact(myDrone, otherDrone, out var hit)로 같은 기록을 조회합니다.
