RIFT REACH  /  RECAST     |     Unity 6 · URP
────────────────────────────────────────────

DroneMaster에서 실행하기
• Assets/Scenes/RiftOutpost_Test.unity가 실제 플레이 씬입니다. PC 품질에서 Play를 누르세요.
  뒤쪽 제작대에서 E로 드론을 제작한 뒤 Tab → + → 저장 기체를 선택하면 본부 위에서 바로 조종합니다.
  Esc는 기체 목록, Tab은 보행으로 복귀합니다. 데모용 숫자키와 F8은 별도 데모 씬에서 사용하세요.
• 이 씬에는 이미 원점의 Rift Reach Recast 인스턴스가 있습니다. 기존 RiftOutpost 루트는 꺼 둡니다.
  앵커는 (−33, 52, −103)이며 HQ object 내부, CCTV 장착점과 발진점은 이 기준에 맞췄습니다.
  기존 배치로 복구할 때는 씬, 지도 베이크 4개, PC 렌더러 목록과 카메라 코드를 함께 복원하세요.
• RiftReach.rrmap의 기본값은 Balanced, Static Headquarters 켜짐, Display Drones 꺼짐입니다.
  맵을 변경하면 해당 씬의 MapBaker로 지도를 다시 구워야 합니다. 편집용 프리팹을 겹쳐 놓지 마세요.
• RecastMapImporter는 RecastSurfaceFinish와 RecastAtmosphere.BakeSurfaces를 호출해
  재임포트할 때 풍화·파손면·퇴적물·광물 두께와 수면 정보를 다시 만듭니다. Rift.bytes는 사용하지 않습니다.
  재생성한 .rrmap으로 교체할 때는 .meta와 모듈 키, 피벗, 물리 메시의 대응을 유지하세요.
  기존 패키지를 통째로 다시 임포트하면 프로젝트 전용 수정이 사라질 수 있습니다.
• PC_RPAsset의 기본 렌더러는 슬롯 0입니다. 비행과 보조 카메라에만 슬롯 1과 2를 사용합니다.
  URP 17.7의 비행 SSAO는 Gameplay/Exterior.asset에서 설정합니다. 다른 맵의 기본 Volume은 유지합니다.
  모션 블러는 Recast environment에서, 평면 반사는 High일 때 맵의 Recast Atmosphere에서 켤 수 있습니다.
  기본값은 둘 다 꺼짐입니다.

아래는 배포된 원본 패키지의 별도 설치 및 데모 안내입니다. 이 프로젝트에는 이미 적용되어 있습니다.
────────────────────────────────────────────

빠른 시작
1. Project Settings의 Graphics 및 사용 중인 Quality 항목에서 활성 렌더 파이프라인을 확인하세요.
   URP용과 Built-in용은 같은 경로와 GUID를 사용하므로 한 종류만 임포트하세요. HDRP는 지원하지 않습니다.
   원본 RiftReach나 별도 BastionHQ 패키지 없이 설치할 수 있습니다.
2. Assets → Import Package → Custom Package에서 패키지의 모든 파일을 선택하세요.
   컴파일과 임포트가 끝나면 Tools → Rift Reach Recast → Create Demo Scene을 실행하세요.
3. Project 창에 선택된 Generated/RiftReachDemo.unity를 더블클릭하고 Play를 누르세요.
   현재 편집 중인 씬은 자동으로 교체되지 않습니다. 재실행하면 고유 이름의 새 데모를 만듭니다.
   메뉴가 보이지 않으면 프로젝트의 C# 오류부터 확인하세요. 첫 임포트에 리소스 순서 오류가 나면
   모든 스크립트와 셰이더 임포트가 끝난 뒤 RiftReach.rrmap을 우클릭해 Reimport하세요.

게임 씬에 넣을 때
• Assets/RiftReachRecast/RiftReach.rrmap을 Hierarchy로 끌어오세요. 원점, 회전 0, 스케일 1이 기준입니다.
  맵 데이터는 에디터에서 메시·재질·충돌체가 연결된 모델로 변환됩니다. 플레이 중 파일을 다시 읽지 않습니다.
  데모와 달리 모델에는 카메라, 태양, 전역 안개가 포함되지 않습니다. 기존 씬의 조명은 그대로 유지됩니다.
• 기존 외부 맵과 겹쳐 켜지 마세요. 프로젝트에 수정한 좌표나 스크립트가 있으면 복제 씬에서 비교하세요.
  기존 배치에 연결한 참조와 네트워크 ID를 자동으로 이전하는 도구는 아닙니다.
• 맵 파일을 클릭해 Inspector에서 Detail을 선택하고 Apply하세요. 처음은 Balanced입니다.
  Low는 LOD를 앞당기고 작은 시설의 원경 그림자를 줄입니다. High는 근거리 모델을 더 멀리 유지합니다.
  이 설정은 에디터 임포트 옵션입니다. 모든 인스턴스에 적용되며 전역 QualitySettings는 건드리지 않습니다.
• Static Headquarters는 착륙 완료 상태의 고정 본부와 상자 충돌체 43개입니다. 배치용 본부에 전개 애니메이션은 없습니다.
  기존 가동식 본부가 있으면 끄고 LaunchBase/BastionAnchor에 그 프리팹을 연결하세요. 위치는 (-33, 52, -103)입니다.
  Display Drones를 끄면 전시 기체 13개와 해당 상자 충돌체가 제외됩니다. 실제 기체를 스폰할 때 끄세요.
• 계층을 직접 편집하려면 설정 적용 후 Tools → Rift Reach Recast → Export Editable Prefab을 실행하세요.
  Generated의 새 프리팹은 당시의 계층과 LOD 설정을 복사하며 공유 메시·재질은 계속 .rrmap을 참조합니다.
  설정 변경 시 필요하면 새로 내보내세요. 원본과 편집형을 동시에 배치하지 마세요.
• 동봉된 Data/POI.txt, FlightRoutes.txt는 원본 월드 좌표이며 Textures/RiftReachTerrain.png는 기존 지형도입니다.
  폴더 전체와 .meta를 유지하세요. 예제 메뉴는 기본 설치 경로를 기준으로 합니다.

데모 조작과 성능 확인
• WASD 이동, Q/E 하강·상승, 우클릭 드래그 회전, Shift 가속, Ctrl 감속. 1~8번은 시점 이동입니다.
  1 본부, 2 붕괴교, 3 하역장, 4 관측소, 5 냉각탑, 6 북부 요새, 7 예비 기지, 8 전체 지도.
• Z/X/C/V는 각각 Alpha/Bravo/Charlie/Delta 자동 비행입니다. 기본 20 m/s, Shift 40 m/s, Ctrl 5 m/s.
  Esc 또는 직접 조작으로 중단합니다. 데모 카메라는 물리 충돌을 무시합니다.
• 에디터에서 데모 씬 하나만 연 상태로 Play 전에 Tools → Rift Reach Recast → Check Flight Clearance를 누르세요.
  활성 씬 최상단의 맵을 찾아 37구간을 반경 1 m 구체로 검사합니다. 다른 물체도 감지하며 트리거는 무시합니다.
  실제 기체의 크기와 회전 여유는 게임에서 따로 확인하세요.
• Game 창에 포커스를 둔 뒤 F8을 누르면 카메라가 네 경로를 각각 3회 측정합니다. 경로마다 기본 3초를 예열합니다.
  Alpha/Charlie 20 m/s, Bravo/Delta 40 m/s입니다. 다시 F8을 누르거나 포커스를 잃으면 취소됩니다.
  완료 시 Application.persistentDataPath 아래에 RiftReach-날짜Z.csv를 저장하고 경로를 로그에 표시합니다.
  UTC 기준 파일명입니다. frame_p95_ms 등은 프레임 간격이며 CPU 처리 시간과 구분하세요.
  GPU 측정 미지원 또는 Frame Timing Stats가 꺼진 경우 gpu_n이 0이고 GPU 시간은 공란입니다.
  enabled_cameras는 활성 카메라 수입니다. 수동 Render 호출은 Frame Debugger로 따로 확인하세요.
  벤치마크와 고도별 전역 안개 조절은 예제 카메라 전용입니다. CCTV나 멀티플레이 카메라로 복사하지 마세요.

제작과 검증 범위
• 1,024 × 1,024 m, 지형 16타일, 46구역, 원본 1,128개 배치, 발진대 4곳, 거점 10곳을 유지했습니다.
  바위 3종 변형과 돌기둥 3종 변형, 층리와 침식 형상, 자갈, 도장 금속, 트러스, 파손부와 지지대를 제작했습니다.
  원본의 본부, 소형 소품 일부, 전시용 기체와 기존 발광·가스 이미지를 재사용합니다.
• 2K 재질 Rock/Grit/Alloy 각각 색상, _N 노멀, _M 선형 패킹을 사용합니다.
  _M의 RGBA는 금속도, AO, 높이, 매끄러움입니다. 기지 Surface의 B는 디테일 마스크입니다.
  암석 버텍스 RGB는 음영·색 변화, A는 퇴적물 비율입니다. 오염수의 R과 G는 가장자리와 깊이입니다.
  수면은 추가 카메라 없이 흐름과 하늘 반사를 근사합니다. 가스는 바람에 흔들리는 투명 메시입니다.
• 전체 배치를 같은 단계로 가정한 합계는 본부 제외 원본 1,126,135삼각형, 근거리 3,291,006,
  중간 단계 1,350,920, 최저 상세도 731,954입니다. 고정 기지는 별도로 42,700삼각형입니다.
  919개 배치에 LOD가 있습니다. 배치별 재질 슬롯 합은 2,934에서 1,188로 줄였습니다.
  실제 화면에는 가시성, 전환 거리, 그림자 패스, 배칭, 카메라 수에 따라 다르게 그려집니다.
• Data/Validation.txt는 오프라인 데이터 검사 결과입니다. 지형의 24개 공유 경계는 9가지 LOD 조합을 확인했습니다.
  제작 환경에는 Unity 에디터가 없어 컴파일, 기기별 FPS, 조종감과 실제 씬 연결은 검증하지 못했습니다.
  Blender에서 만든 참고 화면과 Unity의 하늘·안개·수면·노출은 다르게 보일 수 있습니다.
• 되돌릴 때는 작업 전 씬이나 원본 프리팹으로 복구하고 새 맵에 대한 참조가 남지 않았는지 확인하세요.
