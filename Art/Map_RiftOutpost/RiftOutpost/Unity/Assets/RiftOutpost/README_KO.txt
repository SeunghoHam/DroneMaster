RIFT OUTPOST   /   협곡 전초기지   •   Unity 6용 3D 환경 모듈

처음 사용하실 때
1. 패키지를 임포트하고 스크립트 컴파일이 끝날 때까지 기다려 주세요. Assets/RiftOutpost의 위치를 유지해 주세요.
2. Tools > Rift Outpost > Build Prefabs를 한 번 실행해 주세요.
3. 바로 선택되는 RiftValley 프리팹을 원점에 놓으면 전체 예시 맵이 배치됩니다.
   모듈 40종은 Assets/RiftOutpost/Generated/Prefabs 아래의 분류별 폴더에 있습니다.
4. 조명과 안개까지 확인하려면 RiftValley가 선택된 상태에서 Tools > Rift Outpost > Create Example Scene을 실행하세요.
   선택된 RiftShowcase 씬을 더블클릭해 열고 Game 뷰로 보세요. 기존 씬에는 조명이나 안개를 추가하지 않습니다.

작업 팁
• 다시 생성할 때는 Generated_2처럼 새 폴더를 만들어 기존 수정 사항을 보존합니다.
• 1 유닛은 1m입니다. Y가 높이이고 북쪽 적 기지가 +Z 쪽입니다. 기지 앞에서 협곡 중앙은 X=0입니다.
• LaunchBase의 Alpha와 Bravo가 이착륙장입니다. 기존 드론을 사용하실 때는 배치된 ScoutDrone과 Patrol을 꺼 주세요.
• 전체 맵은 10개 구역으로 구성했습니다. 조립된 맵에서 개별 프리팹의 위치, 회전, 활성 상태를 바꿀 수 있습니다.
• 가스는 SulfurMist, 흰 증기는 Steam입니다. 각 인스턴스의 활성 상태를 전환하거나 머티리얼의 Wind, Speed를 조정하세요.
• 지형과 비행 통로는 정적 MeshCollider를 사용합니다. 드론에는 BoxCollider만 있습니다. 본인 게임에 맞춰 Rigidbody와 조작을 연결하세요.
• 윤곽이 보이는 바깥 산맥 FarRidge는 배경이고, 손상을 주는 로직이나 경계 콜라이더는 포함하지 않았습니다.
• Built-in과 URP를 기준으로 구성했습니다. HDRP에서는 안개, 하늘, 투명 셰이더를 프로젝트에 맞게 조정해 주세요.
• 에디터에서 생성하는 구조입니다. 드론 조작, 사격, AI, 자원 채취, 기체 손상, 기지 내부는 포함하지 않았습니다.
• 프리뷰는 Blender 렌더입니다. 실제 색감은 프로젝트의 조명과 노출, 렌더 파이프라인에 따라 달라집니다.
