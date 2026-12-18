# TechTest 레이더 적용

`CCTVMapCanvas`의 `RadarView` RawImage에 `WarSim.Radar.RadarViewSetup`을 연결했습니다. Play 시 `Assets/Radar/Resources`의 파트를 읽어 지름 최대 320px의 레이더 UI를 구성하고, 4초마다 스윕을 한 바퀴 회전시킵니다. 레이더 패널이 다른 크기로 배치되면 원형 화면도 그 영역 안에 맞춰집니다.

## 씬에서 연결할 것

1. 씬의 `UIManager Canvas > UIManager > Radar Origin`에 기준 Transform을 지정합니다. SampleScene에서는 BaseCamp를 사용합니다. 비워 두면 레이더 탐지가 중단됩니다.
2. 적 드론 프리팹에 `WarSim.Radar.RadarTrackable`을 추가하고 `Cross Section`에 레이더 반사면적(㎡)을 넣습니다. 현재 프로젝트에는 적 드론 오브젝트가 없어서 추적 컴포넌트는 드론 프리팹에 연결해야 합니다.
3. 기본 표시 거리는 1000m, 반사면적 1㎡ 기준 탐지 거리는 800m입니다. 실제 맵 단위와 장비 성능에 맞춰 `RadarViewSetup`과 `RadarController` 값을 조정합니다.

## 게임 플레이에서 제어

`RadarViewSetup`은 기존 `RadarController`를 사용하거나 생성하고 `Controller` 프로퍼티로 제공합니다. EMP 시스템에서는 다음처럼 재밍 수치를 반영할 수 있습니다.

```csharp
radarViewSetup.SetJamming(18f);
```

재밍은 탐지거리를 `10^(-dB/40)`배로 줄이고 Noise 타일의 투명도와 스크롤 속도를 함께 높입니다. 방향 경보는 북/동/남/서 순서로 0/1/2/3을 사용합니다.

```csharp
radarViewSetup.SetSectorAlert(0, new Color(1f, 0.75f, 0.25f), 0.6f);
radarViewSetup.Controller.ClearSectorAlert(0);
```

## 탐지 흐름

`RadarTrackable`이 드론의 월드 위치 변화로 속도를 계산하고, `RadarController`가 레이더 원점에서 거리·방위를 구합니다. 탐지거리 안에 있는 대상은 스윕이 해당 방위를 지날 때 화면 좌표로 변환되어 Blip으로 표시됩니다. 접근은 빨강, 이탈은 파랑, 거의 정지한 대상은 초록으로 나타나고, 점과 파문은 한 바퀴 시간 동안 잔광으로 사라집니다.

레이더 반사면적이 16배면 탐지거리는 2배가 됩니다. 재밍이나 경보 효과는 게임 시스템에서 `RadarViewSetup` 공개 메서드로 연결할 수 있습니다.
