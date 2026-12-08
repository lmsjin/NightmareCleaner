# Mansion Clash — 프로젝트 설계 문서

> **이어서 작업할 때는 [`진행상황.md`](./진행상황.md)를 먼저 읽는다.** (완료·미확인·남은 일)

> 설계·계약의 **단일 출처**. 최종 갱신: 2026-12-08(재설계: 빼앗기→쌓기·연장전·빙의·정전·역할 3종, 브랜치 `redesign/haunt-control`). 이전: 2026-12-07(2:2 1단계), 2026-11-29 (새 맵 구조, 밸런스 설계서 일부 적용: 수치·유령 무리·보상 3종·유령 방 3곳).
> 규칙 원본은 `Mansion_Clash_기획서.pdf`. 아래 "기획서와 다른 결정"이 기획서보다 우선한다.

## 개요
- PC 1:1 실시간 거점전 슈팅, 쿼터뷰(**2026-12-08부터 1:1 기준 개발**, 제출 빌드도 1:1. 2:2는 `teamSize` 2로 시험 중). Unity 6000.3.12f1, URP, Input System, Photon Fusion 2(Host 모드, 4인).
- 한 줄 정체성(2026-12-08): "유령과 어둠을 써서 가운데를 뺏어 오는 게임". 참고한 규칙 구조: 오버워치 쟁탈(빼앗기→쌓기·연장전), 롤 바론(중립 목표 → 팀 강화), 브롤스타즈(짧은 판·역할).
- 중앙홀을 **빼앗은 팀(구역 주인)만** 지배율이 초당 1%p 오른다(주인은 구역을 비워도·대치 중에도·상대가 빼앗는 중에도 오름, 2026-12-08 사용자 요청). 100% 즉시 승리(단, **추가 시간**: 상대가 구역 위에 있으면 99%에서 멈추고 상대가 비우면 100%, `dominanceHoldCap`, 2026-12-08 사용자 요청). 4분이 끝날 때 지고 있는 팀이 구역에 있으면 **연장전**, 비운 채 2초 지나면 앞선 팀 승. 무승부는 연장전 60초 끝까지 같고 주인도 없을 때만.
- **실제 게임은 `Assets/NC`다.** 옛 싱글 게임(코드·씬·리소스)은 2026-11-26에 삭제했다. 나중에 쓸 캐릭터·유령 모델과 BGM은 `Assets/Art_Reserve`, `Assets/UnityChan`에 보관한다(빌드에 들어가지 않도록 `Resources` 밖에 둔다).
- 씬: `NC_Title` → `NC_Game`(접속·대기실·경기·결과가 모두 이 씬)

## 기획서와 다른 결정
| 항목 | 기획서 | 현재 |
|---|---|---|
| **점령 규칙**(2026-12-08 재설계) | 혼자 서 있으면 오름 | `Core/NCZone`(Session 오브젝트): 주인 없는 구역은 한 팀만 `zoneNeutralCaptureSeconds` 3초, 상대 구역은 `zoneCaptureSeconds` 5초 서 있어야 빼앗음(상대 진행분은 먼저 깎음, 비우면 초당 0.35 감소). **지배율은 주인 팀만** 오름(구역을 비워도·대치 중에도·상대가 빼앗는 중에도 오름). **추가 시간**: 상대(빙의 유령 포함)가 구역 위에 있으면 주인 지배율이 `dominanceHoldCap` 99%에서 멈춤(이미 넘었으면 그대로), 상태 줄에 "추가 시간 · …" 깜빡임(`NCSession.IsOnHold`). 빙의 유령도 구역 인원으로 셈. 원 색 = 주인 팀 색 |
| **연장전**(2026-12-08) | 무승부 | 시간 종료 때 지고 있는 팀이 구역에 있으면(동점이면 늘) 계속, 비운 채 `overtimeGraceSeconds` 2초 지나면 앞선 팀 승(`NCEndCause.Overtime`). `overtimeMaxSeconds` 60초면 앞선 팀, 동점이면 구역 주인 승. 둘 다 없을 때만 무승부 |
| **빙의**(2026-12-08, 바론 방식) | 마리당 지배율 | 유령 무리를 전멸시킨(막타) 팀에게 **같은 편 유령 하나**(`possess*`: 30초·체력 220·속도 3.6·접촉 14). 감지 8 안의 보이는 적을 쫓고, 없으면 점령지로 가서 팀 인원으로 선다. 아군 탄에 안 맞고 아군을 안 때림. 팀마다 하나(새로 얻으면 교체). 그 팀이 무리에 준 피해가 `stealDamageShare` 50% 미만이면 "가로챔!" 알림(`NCGhostCamp.ClearCount/ClearTeam/ClearStolen`). `NCGhost.Team`(-1 중립) |
| **정전**(2026-12-08) | 없음 | 무리가 남아 있는 방은 어둡게(`Fx/NCBlackout` + 셰이더 `NC/Darkness`, 재질 `Resources/Fx/NC_Darkness`, 내 화면만, 판정 아님). **깊이 기반 어둠 상자**: 방 상자를 그리고 깊이 텍스처로 실제 보이는 표면 위치를 되살려, 그 방 바닥 메시 모양 마스크(캠프 영역 ±2.5m로 자름, 처음 정전 때 한 번 만듦) 안의 표면만 어둡게(벽 안쪽 면 포함, 높이 6.0까지라 벽 윗면은 밝음). URP Depth Texture 필요. 예전 "방 위 2.3m 판"은 비스듬한 카메라에서 어긋나 보여 바꿈(커밋 `21d8fce`에 있음). **우리 팀** 손전등(조준 방향 8m·반각 30°)·몸 둘레 1.4m·누구든 쏜 자리(총구 불빛 0.7초)만 뚫림. 어둠 속 적은 머리 위 표시도 숨김(`NCBlackout.IsConcealed`). 전멸하면 불이 켜짐 |
| **역할 3종**(2026-12-08) | 없음 | `NCPlayer.Role`, 대기실에서 준비 전 1·2·3 키(`RpcSetRole`). CSV 기본값에 곱하는 배율(`NCBalance.vanguard/marksman/hunter`): 돌격(체력 1.25·산탄 5발 26°·사거리 0.6), 사수(체력 0.8·피해 1.7·사거리 1.45·탄속 1.5), 사냥꾼(체력 0.9·속도 1.12·유령 피해 2.2). 허수아비는 슬롯 % 3 |
| 캠프 | 3곳 | 6곳(스폰 방 제외): 가운데 줄 `Camp_북쪽`·`Camp_연회장`(남쪽 복도)(기본 고정), 좌우 짝 `Camp_북서`/`Camp_북동`·`Camp_남서`/`Camp_남동`(짝끼리 빠른·탱커를 무작위로 나눔. 짝이 살아 있으면 반대 종류). 화면 이름은 캠프의 `label` 필드 |
| 유령 | 캠프마다 고정 종류 | 기본 5·빠른 3·탱커 1(체력 40/60/200, 피해 8/10/20, 속도 2.5/4/2). **공격은 몸이 닿으면 즉시 피해**(유령 반경 + 플레이어 반경 = 0.8/0.75/1.0, 준비 동작 없음), 닿아 있는 동안 `contactInterval` 1/0.8/1.4초마다 다시 피해, 때린 뒤에도 멈추지 않고 계속 쫓음(2026-12-01, 예전 "준비 후 한 대·공격 후 멈춤"은 커밋 `497004d`에 있음). 대기 중에 닿아도 그 플레이어를 쫓음. 개별 처치 시 막타 생존자 회복 5/8/20. 감지 6. 추적 중에는 방 경계 밖 3m(`ghostChaseMargin`)까지 따라가고, 목표를 놓치면 1.5초 그 자리에서 다시 찾은 뒤 복귀. **복귀 중에도 맞으며** 초당 최대 체력의 25%씩 차고 도착하면 가득 참(무적 아님) |
| **유령 이벤트**(2026-11-30, `ghostEventMode` 켬) | 없음 | 평소엔 유령이 없다. 경기 25초에 첫 무리, 이후 50초마다 방 하나에 무리가 나오고 12초 전 예고(2026-12-08, 전엔 30/60/15)(알림·상태 줄·미니맵 깜빡임). 방 6곳(스폰 방 제외): 가운데 줄 `Camp_북쪽`·`Camp_연회장`, 좌우 짝 `Camp_북서`/`Camp_북동`·`Camp_남서`/`Camp_남동`. 한 바퀴에 6곳을 한 번씩 무작위 순서로 내되 좌우 짝은 연달아(짝 안 먼저 나오는 쪽은 번갈아), 바퀴가 바뀔 때 직전 방이 다시 먼저 나오지 않음. 새 무리가 나오면 이전 무리는 사라진다. ~~처치(막타)한 마리마다 지배율~~(2026-12-01, **2026-12-08 삭제 → 아래 "빙의"**, 코드는 커밋 `5e49fcd`): 무리 점수 `eventBonus`(기본 15, 빠른·탱커 18)를 마릿수로 똑같이 나눠 막타 친 사람이 받음 → 기본 3·빠른 6·탱커 18(`NCGhostCamp.PointsPerKill`). 깎기만 하면 점수 없음, 막타 순간 중앙 점령지 안이면 그 마리 점수 없음(예전 "준 피해만큼" 방식은 커밋 `497004d`에 있음). 아이템 보상은 주지 않고 막타 회복만 유지. **유령 소탕**(결과창, 2026-12-07): 한 무리(한 캠프)를 다 잡으면 1, 그 무리의 마지막 한 마리를 처치한 사람에게(`NCGhostCamp.ServerNotifyDeath` → `NCSession.GhostClears`). 다음 무리에 밀려 사라진 경우는 세지 않음. 측정(Room_v06에서 재고 180도 회전에 맞춰 방향만 바꿈): 점령지 경계 → 남서·남동 23.5, 북서·북동 21.4, 연회장(남쪽 복도) 16.1, 북쪽 15.0, 반대편 스폰 → 반대편 방 최대 52.6(10.5초, 예고 15초 안에 도착) |
| **팀**(2026-12-07, 시험 중) | 1:1 | 에셋 `teamSize` 1/2(**기본 1**: 2026-12-08 하루 2였다가 2:2가 아직 부족해 1:1로 되돌림, `MaxPlayers` = ×2). 팀 = `Slot % 2`(슬롯 0·2 = 1팀 서쪽, 1·3 = 2팀 동쪽, `NCPlayer.Team`·`TeamOf`). 지배율·점령·승패(`WinnerTeam`)·유령 막타 점수는 팀, 처치·명중·소탕 통계는 개인 슬롯. 아군 사격 없음. 같은 팀 두 번째는 팀 스폰에서 `teamSpawnSpacing` 1.5m 북쪽(`NCLauncher.GetSpawnPose`). 한 팀이 모두 나가야 "상대가 나감" 승. 화면 이름 `NCStyle.TeamName`(1:1 "1P", 2:2 "1팀"). 대기실 3P·4P는 임시 한 줄, 4인 카드 아트는 2단계. **편 구분**: 탄·발밑 원 모두 팀 색(1팀 파랑 `58B8EA`·2팀 노랑 `F2C34E`, 점령지·지배율 바·캐릭터 틴트와 같고 모든 화면에서 같음, 2026-12-07 사용자 요청 "적 탄 = 적 점령 색"). 나와 아군은 같은 색이라 내 원만 2배 굵고 불투명(`NCSideRing`, `NCPlayer.SideOf`). 과충전 탄도 같은 색(모양으로 구분), 탄 몸체 발광색까지 칠함. 1:1에도 적용 |
| 탄환 튕김(시험용, 2026-11-30) | 없음 | **2026-12-08부터 0(끔)**: 위에서 보는 시점에서 누구 탄인지 읽기 어려움. 켜면 벽·가구에 닿으면 `bulletBounces`번 반사, 튕길 때마다 피해 ×`bounceDamageMultiplier`(0.5 → 20이 10), 남은 사거리만큼만 날아감, 쏜 사람은 맞지 않음. 0으로 두면 예전처럼 사라짐. Host가 수평 법선으로 반사하고 `RpcBounce`로 화면 탄을 다시 띄운다 |
| 보상 | 3종 교체 | (`ghostEventMode` 끈 경우만) 기본=과충전 1회, 빠른=12초 이동 속도 ×1.2, 탱커=15초 최대·현재 체력 +20. 한 종류만 보유(새 보상이 교체), 같은 보상은 시간만 갱신, 사망·경기 초기화 시 해제(`NCPlayer.Reward`) |
| 과충전 | 발사 간격만 감소 | Q 사용 시 탄창을 채우고 재장전 취소, 5초간 탄약 무제한 + 간격 0.168초(64Hz라 실제 0.172) |
| 대쉬 | 없음 | 마우스 우클릭(기획서는 Space지만 팀 결정으로 우클릭), 3.5유닛/0.2초, 대기 4.5초. 무적 없음, 대쉬 중 사격 불가, 부활 보호 유지, 벽·가구 통과 불가 |
| 스폰 | 미정 | 1P 서쪽 응접실 (-27, 1.55), 2P 동쪽 갤러리 (27, 1.55). 점령지까지 경로 27.00 / 27.00 (2026-11-30) |
| 점령 구역 | 미정 | 중앙홀 `StartZone` 원, 반경 4.0(`captureRadius`). 바닥 원 색으로 점령자 표시(`NCSession.Render`), 중립이면 원판·테두리 모두 숨김(카펫만 보임, 2026-12-07: 흰색이 카펫을 덮어 흰 막처럼 보였음). 미니맵에는 점령 상태·범위를 표시하지 않음(2026-12-01) |
| 엄폐물 | 없음 | 점령지 밖에만 소파 4개(`Furniture_All_02`의 `SM_Couch_B`, (±5, 6)·(±5, -3), 2026-12-08). 점령지 안은 노출. 탄환을 막으려면 콜라이더 상단 1.2 이상 |
| 유령 출현 | 미정 | 캠프마다 `SpawnPoint_1~3` 주변(모두 NavMesh 위). 거리는 위 "유령 이벤트" 측정(Room_v06) 참고 |

방 구조가 바뀌면 `NC_Game` 씬에서 다음을 옮긴다: `EntrySpawn_1P/2P`, `StartZone`, `Camp_*` 6곳(자식 `Area`=활동 영역, `SpawnPoint_*`=출현 위치), `Map/Carpet_중앙홀`(카펫), 가구·엄폐물 `Map/Furniture_All_02`, 조명 `Map/Lights_Room_v06`. 맵 모델이나 가구 루트를 바꾸면 `Map`의 `NCMapRefs`(벽 루트·가구 루트·바닥 이름 표시)도 새 것으로 연결한다(코드는 오브젝트 이름으로 맵을 찾지 않는다).

**맵(2026-11-30): 프리팹 `Assets/Map/Room_v07_w04/Prefab/Room_v07_w04.prefab`**(텍스처 재질 적용판) → 씬 `Map/Room_v07_w04`, 위치 (0, -2.6, 0)·**회전 y 180**(모델이 x=0 중심·바닥 y 2.6, x=0 완전 대칭). 모델이 위아래 반대로 만들어져 있어서 2026-11-30에 맵·가구·조명·점령지·스폰·소파·카펫·캠프 전체를 원점 기준 180도 돌렸다. 1P는 서쪽 그대로 두려고 스폰 둘을 맞바꿨고, 방향이 들어간 캠프 이름을 바꿨다(북서↔남동, 북동↔남서, 남쪽→북쪽). 프리팹은 fbx와 연결되지 않은 일반 프리팹이라 가져오기 설정의 Generate Colliders가 듣지 않는다 → **프리팹 자체에 부품마다 MeshCollider**(373개)를 넣었다. 모델 Read/Write 켬. 배치는 Room_v06과 같고(부품 361개 동일) 바깥벽 한 곳(돌리기 전 기준 북쪽, 지금은 남쪽 가운데)만 좌우 대칭으로 다시 나뉘었다. 그래서 아래 Room_v06 측정값은 그대로 유효하다. 옛 `Room_v06.fbx`는 지웠다(커밋 `e65090d`에 있음). 벽 높이 6.3. **중앙홀 바닥 높이 y 0.044** → 바닥에 까는 표시는 그보다 위에 둔다(`StartZone` y 0.07, `Carpet_중앙홀` 0.06). 방(바닥 메시 이름): 중앙홀+남쪽 복도 `EF_01`, 남동·남서 `D_02`/`D_01`, 동·서 스폰 방 `C_02`/`C_01`, 북동·북서 `B_02`/`B_01`, 북쪽 `A_01`. 점령지 중심 (0, 1.55)(홀 안쪽 기둥 위·아래 끝의 가운데). 꺼 두었던 옛 맵(`Map/NewWalls`·`Map/ArtMap`·`CandleLight` 31개)은 2026-11-30에 씬에서 지웠다(필요하면 커밋 `e65090d`의 씬에서 꺼낸다).

방 컨셉과 가구(2026-12-08 팀원 배치로 교체: `Map/Furniture_All_02` = 프리팹 `NC/Prefabs/Furniture/Furniture_All_02`(안에 `NC_Layout_LivedIn_Furniture 1` + 중앙 소파·선반 낱개), 위치·회전 0으로 지금 맵에 맞음, 충돌체는 BoxCollider. 예전 `Furniture_Room_v06`·`Cover_중앙홀`은 커밋 `e33cf1e`에 있음):
| 방 | 컨셉 |
|---|---|
| 서 가운데(1P 스폰, C_01) | 집무실 |
| 동 가운데(2P 스폰, C_02) | 응접실 |
| 북서(B_01) | 서재 |
| 북동(B_02) | 주방 |
| 남서(D_01) | 갤러리 |
| 남동(D_02) | 창고 |
| 북쪽(A_01) | 연회장 |
| 남쪽 복도 | 현관(화분 6) |
| 중앙홀 | 거실·로비(화분 8) + 엄폐 소파 4 |
(가구 프리팹 이름의 West·East는 처음 놓을 때 방향이라 지금 위치와 반대다. 캠프 화면 이름(`label`)은 방향 이름이라 그대로다.)
프리팹 주의: Hall 화분·Kitchen 통·자루·냄비는 크기가 0.01이라 ×100으로 놓는다. Hall 안락의자·장식장·커피 테이블은 기준점이 (36.7, -11)로 어긋나 있다. Kitchen 조리대·접시는 충돌체가 바닥 아래에 있다.

씬 확인·수정은 Unity CLI로 열린 에디터를 직접 조작한다(`unity status`, `unity command script eval --file <cs>`). 프로젝트에 `com.unity.pipeline`이 있어 MCP 연결은 필요 없다.

`captureRadius`를 바꾸면 `Carpet_중앙홀`과 `StartZone`의 `Glow`·`Ring` 크기도 직접 맞춘다(자동 연동 안 됨).

## 파일 (`Assets/NC/Scripts`)
| 파일 | 역할 |
|---|---|
| `Core/NCBalance` | 모든 수치. 에셋 `NC/Resources/NCBalance.asset`. `soloTest`를 켜면 빈 자리(1:1이면 2P, 2:2면 3명)에 허수아비가 생긴다(행동은 `soloDummy`). 테스트 빌드는 데이터 폴더의 표시 파일 `NC_SoloDefault`(또는 실행 인자 `-solo`)로 켠다(`SoloBuild`, 복사본만 바뀜, 에디터 영향 없음) |
| `World/NCMapRefs` | 씬 `Map`에 붙은 맵 구성 연결(벽 루트 `walls`, 바닥 이름 표시 `floorNameMarker`, 가구 루트 `furniture`). `NCWallFade`가 읽는다 |
| `DataTable/NCBalanceCsvLoader` | `NC/Resources/Data_Table.CSV`의 "Unity 필드명" 열(예: `basic.hp`)에 맞춰 "값"을 `NCBalance.Get`(에셋 복사본)에 덮어쓴다. CSV는 UTF-8로 저장 |
| `Player/NCDummyBrain` | 솔로 테스트 허수아비의 입력 계산(Host 전용, Tick 기반이라 Random 안 씀, 목표는 가장 가까운 상대 팀). 허수아비는 조종자 없는 진짜 `NC_Player`(`NCPlayer.IsDummy`), 입력은 `NCPlayer.TryGetInput`으로 받는다 |
| `Core/NCSession` | 경기 단계, 점령, 지배율(팀 2칸), 승패(`WinnerTeam`), 초기화, 결과 통계(개인 4칸, 판정에 쓰지 않음) |
| `Core/NCZone` | 점령지 주인·빼앗기 진행도·연장전(2026-12-08). Session 오브젝트에 NCSession과 함께 붙음. `NCSession.TickMatch` ④·⑤가 `ServerTick`·`ServerOvertime`을 부름 |
| `Fx/NCBlackout` | 정전 연출(내 화면만): 무리가 있는 방의 깊이 기반 어둠 상자(방 바닥 모양 마스크 `RoomMask`, 바닥은 캠프 가운데 아래 가장 낮은 메시 충돌체), 어둠 판단 `IsDark`도 같은 마스크, 우리 팀 손전등·총구 불빛 전역 값(`_NCLightPos` 등), 어둠 속 적 숨김 판단 `IsConcealed`. `NCHud.LateTick`이 부름, 총구 불빛은 `NCBulletSystem.RpcFire`가 알림 |
| `Core/NCLauncher` | 방 생성·참가, 플레이어 생성, 입력 수집 |
| `Player/NCPlayer` | 슬롯, 이동, 대쉬, 조준, 스폰 이동 |
| `Player/NCPlayerVisual` | 플레이어 외형 연출(모든 화면). 모델 `NC_Player/Body/Model`(FBX `NC/Resources/FBX/Character`, 키 1.6, 머티리얼 `FBX/Character/Materials/M_Character`(URP Lit). FBX 기본은 `M_Character_Unlit`), Animator `FBX/Character/Animators/Player.controller`의 상태(Idle·Walk·Shot·Reload·BeShot·Down·DownWait·Restart)를 코드가 CrossFade한다. 우선순위: 쓰러짐 → 일어남 → 재장전 → 사격(과충전 포함) → 피격 → 걷기/대기. FBX의 `clean` 클립은 쓰지 않는다. 발사는 `NCGun.ShotCount`, 피격은 `NCHealth.HitCount`로 안다. 색은 텍스처 위 틴트: 평소 `slot1Tint`/`slot2Tint`(NC_Player 인스펙터, UI 슬롯색과 별개), 피격 빨강, 쓰러짐 어둡게 |
| `Player/NCHealth` | 체력, 자연 회복, 사망·부활, 부활 보호 |
| `Player/NCGun` | 탄창, 자동 재장전, 과충전, 발사 요청 |
| `World/NCBulletSystem` | 탄환 이동·명중(Host), 탄환 연출 RPC(쏜 사람 슬롯을 보내 각 PC가 `NCStyle.ShotColor`로 색을 정함) |
| `World/NCGhostCamp` | 캠프 생성·전멸·보상·재등장 |
| `Ghost/NCGhost` | 유령 FSM: 대기·추적·복귀(공격은 상태가 아니라 매 Tick 접촉 판정 `TickContact`). 외형은 `NC_Ghost/Body/Model_Basic·Fast·Tank`(FBX `NC/Resources/FBX/Ghost`, Basic·Tank는 모델 정면이 -X라 Y 90° 회전) 중 `Type`에 맞는 하나만 켠다. Animator(`FBX/Ghost/Animators/Ghost_*.controller`, bool `Moving`: 대기 `move`/`idle` ↔ 이동 `run`)는 각 PC에서 위치 변화로 켜고 끈다. 복귀·피격 색은 텍스처 위에 틴트(MaterialPropertyBlock)로만 섞는다 |
| `UI/NCUi` | 화면 전환. HUD `NCHud`, 머리 위 체력·탄창·대쉬 `NCOverhead`(체력바·탄창은 아트 프리팹 `UI_PlayerOverlayHud`+`NCOverlayHudView`를 `NCUiKit.InstantiateWidget`으로 머리 위에 만들고, 재장전 바는 코드. 대쉬는 체력바 왼쪽 아이콘 `NCDashIcon`: 이동 속도 아이콘, 내 캐릭터만 항상 표시, 대기 중 원형 덮개·남은 초, 준비되면 잠깐 커짐), 유령 체력바 `NCGhostBar`(아트 프리팹 `UI_GhostOve0rlayHud`+`NCGhostOverlayHudView`, "현재 / 최대" 글자, 채움 색은 프리팹 색·복귀 중 초록 섞음), 결과 `NCResultScreen`, 사망(부활 대기)은 `UI_Entry` 안의 `DeathPanel`(`NCDeathPanelView`, 남은 초만 채움. 예전 코드 패널의 진행 바·"상대 관전 중" 글자는 없음), 코드 알림 줄은 위에서 -312(예고 패널 아래), 미니맵 `NCMinimap`(맵·캠프·내 위치만, 평소 숨김 · Tab 누르는 동안 화면 중앙에 크게(기준 크기 × 2.4, 불투명), 2026-12-07. 지도 사진(`World/NCMapSnapshot`)은 씬 시작 때 한 번 위에서 찍고 그 카메라만 그림자·후처리를 끈다). 오른쪽 아래 과충전 패널과 조작 안내의 "Q 과충전"은 2026-12-07 삭제(이벤트 모드에선 얻을 방법이 없음, 기능 코드는 유령 모드 결론까지 유지). 아트 프리팹 화면은 `Resources/UI/Scenes`의 Variant를 `NCUiKit.InstantiateView<View>`로 만들고 루트 View 컴포넌트로 연결한다: 인게임 Esc 설정창 `UI_Option`(`NCOptionView`, `NCMenuScreen`), 나가기 확인 `UI_Popup`(`NCPopupView`), 결과 `UI_Result`(`NCResultView`, `NCResultScreen`. 카드 캐릭터 그림은 진 쪽 `*_Loss`, 이긴 쪽·무승부 `*_Win`, 그림 칸은 비율 유지). 열림 연출은 각 프리팹의 Animator(`Resources/UI/Animations`)가 켜질 때 재생한다. 설정창 음량 슬라이더는 `Fx/NCAudioSettings`(PlayerPrefs): 배경음악=`NCUi.PlaySound`, 효과음=`NCSfx`. 대기실 나가기 확인은 아직 코드 팝업 `NCConfirmPopup`. 조작 안내 패널에 없는 "우클릭 대쉬"·"Tab 미니맵"은 `NCUiKit.AddControlGuides`가 코드로 덧붙인다(인게임 HUD와 타이틀 설정창 `UI_Option_M`이 같이 씀, 설정창은 `NCOptionView._controlsGuide` 연결) |
| `Fx/NCFx` | 풀링 연출. 유령 처치(체력 0으로 사라질 때)는 아트 파티클 `Resources/VFX/VFX_GhostDead`를 `Fx/NCFxOneShot`으로 풀링 재생(위치만 옮기고 가장 긴 파티클이 끝나면 꺼 둠), 다음 무리에 밀리거나 경기 끝으로 지워질 때는 예전 구름 터짐(`GhostPop`). 아트 탄(`Resources/Fx/NC_Bullet*`)은 `Fx/NCFxTint`가 꼬리·파티클·빛·메시 기본색·발광색을 "편 색 × 원래 밝기"로 칠한다(화면의 탄은 대부분 `M_bullet` 발광이라 발광까지 칠해야 보임) |
| `UI/NCMainScreen` | 타이틀(`NC_Title`의 `UI_Main` Variant 루트, 버튼 참조는 `NCMainView`). start → `NC_Game`, setting → 타이틀 전용 설정창 `UI_Option_M`(나가기 버튼 없는 Variant, 처음 누를 때 타이틀 캔버스 위에 만듦, 돌아가기로 닫음, 음량은 `NCMenuScreen.BindVolume`), quit → 에디터는 Play 종료·빌드는 `Application.Quit`. 2026-12-08 원본 `UI_Main` 교체로 Variant의 추가 컴포넌트·CanvasScaler 설정이 떨어져 나가 다시 붙임(Scale With Screen Size 1920×1080·0.5, 배경·BlackImage는 AspectRatioFitter Envelope 16:9) |
| `Player/NCSideRing` | 발밑 원(내 화면만): `NC_Player` 프리팹 루트에 붙음. 코드로 만든 고리 메시 + `Sprites/Default`, 경기(카운트다운 포함) 중·살아 있을 때만, 벽 뒤에선 가려짐. 크기·높이·알파는 인스펙터 |
| `Core/NCCameraRig` | 쿼터뷰 카메라. 씬 `Main Camera`의 offset (0, 11, -7.2)·lookHeight 0.8·FOV 50 → 각도 약 55°, 거리 13.1(2026-11-30에 15.5에서 가깝게). 시점은 쿼터뷰 유지로 결정(1·3인칭 검토 후). **아래쪽 살짝 이동**(2026-12-07, `leanToAim`): 비스듬한 시점이라 화면 위(북)는 약 12m, 아래(남)는 약 5.2m만 보여 북쪽 플레이어가 남쪽을 덜 본다. 평소엔 원래 위치, 내 캐릭터보다 아래쪽을 조준하면 그 거리에 비례해(`leanAimFullMeters` 6m에서 최대) 카메라를 남쪽으로 최대 약 2.2m(위·아래 시야가 같아지는 양 3.4m × `leanMaxScale` 0.65, FOV·offset에서 자동 계산) 0.25초에 걸쳐 옮긴다. 위·옆 조준이면 원위치. 경기 중(카운트다운 제외)이고 메뉴가 닫혀 있을 때만(대기실·결과 화면에선 마우스를 따라가지 않음). 상대 위치를 보지 않아 숨은 상대가 드러나지 않음. "보이는 아래쪽 상대" 방식도 시험했으나 상대가 거리 경계를 넘나들 때 카메라가 원위치↔이동을 왕복해 조준 방식으로 결정. 0.65보다 크면 머리 위 탄창이 유령 배너에 걸림. 따라가는 위치는 바로 붙이고 이동량만 부드럽게 바꿔 "툭" 끊김 없음 |
| `Fx/NCWallFade` | **원형 투시**(내 화면만): 화면에서 대상 둘레 원(반지름 화면 높이의 0.16, 가장자리 0.07) 안에 있고 대상보다 카메라 쪽(0.6 이상)인 벽·키 큰 가구(높이 1.8 이상)를 디더로 비친다(가운데 85%). 벽 모양·방향 무관. 대상: 내 캐릭터(관전 중이면 따라가는 캐릭터), 화면 안에 있고 바닥 기준으로 벽에 가리지 않은 상대(벽 너머 상대는 계속 숨김). 시작 시 `NCMapRefs`에 연결된 벽(`_Plan` 바닥 제외)·가구 중 키 큰 것의 재질을 같은 색·텍스처의 `NC/SeeThrough` 재질로 바꿔 끼움(실행 중에만, 노멀맵은 빠짐). 셰이더 `NC/Shaders/NC_SeeThrough.shader`(+`.hlsl`)는 URP Lit 패스 파일을 그대로 포함하고 프래그먼트 앞에서만 자른다(그림자 패스는 안 자름, URP 17.3 기준). 빌드에서 빠지지 않게 `Resources/Fx/NC_SeeThrough.mat`을 복제해 쓴다. `NCCameraRig.LateUpdate`가 부름 |
| `UI/NCLobbyPreview` | 대기실 카드의 캐릭터 미리보기. `NC_Player/Body`만 복제해 머티리얼을 `M_Character_Unlit`로 바꿔 끼우고 지하(y -200)에 세우고 전용 카메라·조명으로 찍어 카드에 띄운다. 참가 대기=실루엣, 준비 중=회전, 준비 완료=정면·점프·발밑 녹색 빛(카드 녹색 테두리는 `NCLobbyScreen`). 대기실이 보일 때만 켜진다 |
| `UI/NCCaptureBar` | 점령 진행 게이지(내 화면만, 2026-12-08): 시간 칸 아래 가로 바(600×52, 시간 칸 기준 단위). 빼앗는 중(`NCZone.CaptureTeam`·`Capture`)일 때만 보이고 빼앗는 팀 색으로 왼쪽부터 참, 배경은 주인 팀 색을 어둡게, 대치 중엔 채움이 깜빡임. 점령 상태 글자(퍼센트 없음, 검은 테두리)는 `NCHud`가 바 위에 겹쳐 쓰고, 빙의 줄은 바 오른쪽. `NCHud`가 Tick을 부름 |
| `UI/NCGhostEventAlert` | 유령 이벤트 알림(내 화면만). 패널은 `UI_Entry` 안의 아트 패널(원본 `Resources/UI/Source_file/Panel`): 예고 중 `GhostWarningPanel`(`NCGhostWarningPanelView`: 방·남은 초·종류·마리·처치당 지배율), 무리가 남아 있는 동안 `GhostSpawnPanel`(`NCGhostSpawnPanelView`: "북서 방에 유령 무리 등장 · 남은 3마리"). 켜질 때·테두리 깜빡임은 프리팹 Animator(`Resources/UI/Animations/Entry/UI_GhostWarningPanel`). 이벤트 모드에선 코드 알림 "…방에 유령 무리 등장"을 띄우지 않는다(패널과 겹침). 방향 표식: 내 캐릭터 둘레(가로 300·세로 230 타원)에서 이벤트 방 쪽을 가리키는 화살표와 방 이름·거리(화면 가장자리에 붙이면 HUD와 겹쳐서), 방이 화면에 충분히 보이면 방 위에 ▼, **그 방 안에 들어가면 숨김**(나오면 다시 뜸, 관전 중이면 따라가는 캐릭터 기준). 미니맵은 `NCMinimap`이 이벤트 방을 빨간 면으로 채우고 방 이름·남은 초/종류·마리를 쓴다. `NCHud`가 Tick·LateTick을 부른다 |
| `UI/NCAimLine` | 조준선(내 화면만): 총구 앞에서 조준점까지 탄이 날아갈 길을 월드 LineRenderer로 그린다. 탄과 같은 경로(몸 중심·총구 높이에서 조준점 쪽 수평, `NCBulletSystem.ServerFire`)이고 끝은 조준점·사거리·벽(`WallDistance`) 중 가까운 곳. 끝 높이는 조준점 평면(발 + 1m)이라 선 끝이 조준점 원에 닿는다. 평소 흰색 반투명, 과충전 청록, 재장전 중·탄 없음은 옅게. 상대 조준선은 그리지 않는다. `NCHud`가 조준점과 같은 조건으로 부른다 |
| `UI/NCHitFeedback` | 명중 표시·피해 숫자·피격 번쩍임과 방향(내 화면만). `NCBulletSystem.RpcHit`이 호출. 조준이 흔들리므로 카메라는 흔들지 않는다 |
| `Fx/NCSfx` | 사격(역할별: 돌격 `shot_vanguard_*` 낮고 묵직·사수 `shot_marksman_*` 날카롭고 울림·사냥꾼 `shot_hunter_*` 높고 짧게, 과충전탄은 공통 소리에 음 높이 0.9/1.0/1.1, `NCBulletSystem.RpcFire`가 쏜 사람 슬롯의 `Role`로 고름)·명중·처치·피격·사망음, 알림음 5개(점령지 진입 `zone_enter`·중앙 차지 `zone_take`·빼앗김 `zone_lose`·유령 예고 `ghost_warn`·등장 `ghost_spawn`, 2026-12-08 직접 합성, 음 높이 흔들림 없음)(`NC/Resources/Audio`). 대기실·결과 소리 4개(`bgm_*`)는 `NCUi`가 루트 `Assets/Resources/Audio`에서 읽는다. 음량·거리 상수는 파일 상단 |
| `UI/NCUiClick` | 모든 UI 버튼 클릭음(`bgm_uiclick`, 효과음 음량). 버튼마다 연결하지 않고 마우스 왼쪽을 누른 순간 커서 아래 맨 위 UI가 누를 수 있는 `Button`이면 재생. 씬이 바뀌어도 유지(`RuntimeInitializeOnLoadMethod`) |
| `Fx/NCMusic` | 배경음악(내 PC만, 2026-12-08). 씬에 붙이지 않고 스스로 생겨 씬이 바뀌어도 남음(`RuntimeInitializeOnLoadMethod`·`DontDestroyOnLoad`). 타이틀·접속·대기실 = `NC/Resources/Audio/Music/bgm_title`, 카운트다운·경기 = `bgm_ingame`, 결과 = 끔(승리·패배 소리만). 곡이 바뀔 때 1초 크로스페이드, 같은 곡이면 이어 틂. 음량 = 0.5 × 설정창 배경음악(`NCAudioSettings.Bgm`, 매 프레임 반영). 곡을 바꾸려면 같은 이름으로 덮어쓴다(가져오기: Vorbis 0.7·Streaming) |
| `Editor/NCBuildTool` | 팀 배포 빌드: Windows 64비트 빌드 → `Builds/MansionClash_v{버전}_{날짜}/` + 같은 이름 zip(BurstDebug 폴더 제외, 압축 풀면 바로 exe). **테스트 빌드**(권장, 이름에 `_test`): `MansionClash_Data/NC_SoloDefault` 표시 파일을 넣어 exe를 켜면 허수아비 모드(친구가 들어오면 자리를 넘겨 2인도 됨). **정식 빌드**: 표시 파일 없음, soloTest가 켜져 있으면 거부. 메뉴 `NC/빌드 → zip 만들기`(버전 마지막 자리 올릴지 묻고, soloTest 켜져 있으면 거부). 스크립트에서는 `NCBuildTool.Build(bumpVersion, out error)` |

## 네트워크 규칙
- 피해·사망·회복·유령·보상·점령·승패는 **Host만** 확정한다. 화면은 `[Networked]` 값을 읽어 그린다.
- **판정의 편은 `Team`, 개인 기록은 `Slot`.** 슬롯을 0·1로 가정하는 반복문(`slot < 2`)을 새로 쓰지 않는다: 플레이어는 `NCBalance.Get.MaxPlayers`, 팀은 2, Networked 개인 배열 크기는 `NCSession.MaxPlayerSlots`(4). 아군·적 구분은 `NCPlayer.IsAllyOf`.
- 한 Tick 순서는 `NCSession.TickMatch`가 정한다: 탄환·유령 공격 수집 → 피해·사망(유령 이벤트 점수도 여기서 지배율에 더함) → 부활·회복 → 캠프 보상·유령 이벤트 예고·등장(`TickEvents`) → 점령 인원 → 지배율 → 100% → 시간 종료. 이 순서를 바꾸지 않는다.
- 유령 이벤트의 캠프는 `NCGhostCamp.Sorted()`(x, 같으면 z 순서) 번호로 주고받는다. 순서는 Host만 만든다(`NCSession.BuildEventQueue`). 캠프를 추가할 때는 기존 캠프를 복제하고 씬을 저장하면 Fusion이 `SortKey`를 새로 준다(저장 뒤 겹치지 않는지 확인).
- 이름이 `Server`로 시작하는 메서드는 Host에서만 호출한다. 예측 실행되는 코드에서 부르면 내부에서 권한을 확인해야 한다.
- 유령 이동은 `NCGhost.MoveTo`가 Tick마다 직접 한다. `NavMeshAgent`는 길 찾기에만 쓴다(`updatePosition`을 켜면 호스트 FPS에 따라 속도가 달라진다).
- 플레이어는 레이어 10을 쓴다(서로 이동을 막지 않음). 이 레이어를 다른 용도로 쓰지 않는다.
- 미니맵에 상대 위치를 표시하지 않는다. 상대 머리 위 체력바도 벽에 가리면 숨긴다. 예외: 내가 쓰러져 있는 동안에는 `spectateDelaySeconds` 뒤부터 카메라가 상대를 따라간다(관전, `NCCameraRig`).
- 메뉴를 열어도 시간은 멈추지 않는다.

## 조작
WASD 이동 · 마우스 우클릭 대쉬(이동 키 방향, 없으면 마우스 방향) · 마우스 조준(커서 자리에 빨간 동그라미 조준점, 총구에서 조준점까지 조준선, 경기 중 OS 커서는 숨김) · 좌클릭 연사 · R 재장전 · Q 과충전(안내에서는 뺌, 이벤트 모드에선 얻을 방법 없음) · Tab 미니맵(누르는 동안, 조작 안내 아랫줄 오른쪽에 표시) · H 조작키 표시(경기 중 켜기·끄기, 카운트다운에는 늘 보임) · Esc 메뉴 · F3 성능 표시

## 코드 구조 규칙 (2026-11-30)
스파게티 코드와 관리 문제를 막기 위한 규칙. 새 코드부터 지키고, 지금 어긋난 곳은 "현재 예외"에 적어 두었다가 그 파일을 크게 손볼 때 맞춘다.
- **한 기능 = 한 컴포넌트.** 새 기능은 기존 큰 파일에 덧붙이지 않고, 같은 오브젝트에 붙는 별도 컴포넌트(네트워크 값이 필요하면 NetworkBehaviour)로 만든다. 파일이 약 500줄을 넘거나 성격이 다른 일을 맡게 되면 나누는 것을 먼저 검토한다.
- **판정과 연출을 섞지 않는다.** Host 코드(`FixedUpdateNetwork`, `Server*`)는 `[Networked]` 값만 바꾸고, 색·움직임·소리는 `Render`/`Update`/UI가 그 값을 읽어서 한다. UI는 게임 상태를 직접 바꾸지 않고 `Request*`·`Rpc*`만 부른다.
- **씬 오브젝트를 이름으로 찾지 않는다.** `GameObject.Find`, `transform.Find("…")` 대신 Inspector 연결을 쓴다(맵은 `NCMapRefs`, 캠프 화면 이름은 `label`). 프리팹 안의 고정 자식(`Body`, `Nozzle`)은 예외. 새 `Resources.Load` 경로는 파일 위쪽 상수 한 곳에 둔다.
- **전역 접근은 지금 것만.** `Instance`·`All`·`Local` 등록은 `Awake`/`Spawned`, 해제는 `OnDestroy`/`Despawned`에서 짝으로 한다. 새 전역(static) 상태를 만들기 전에 Inspector 연결이나 기존 매니저로 될지 먼저 본다.
- **꺼 두지 말고 지운다.** 바꾼 맵·오브젝트·코드는 지우고 되살릴 커밋 해시를 문서에 적는다(git에 남는다). 시험 기능(스위치로 끄고 켜는 것: `bulletBounces`, `ghostEventMode` 등)은 진행상황.md "아직 확인하지 않은 것"에 언제 결론 낼지 적고, 결론이 나면 쓰지 않게 된 쪽 코드를 지운다.
- **인코딩은 UTF-8**(`.editorconfig`). 소스·문서·CSV 모두. CP949로 저장된 파일을 받으면 UTF-8로 바꾼다.
- 현재 예외: `NCSession`(약 730줄: 유령 이벤트 분리 후보), `NCHud`(약 660줄: 점령·빙의 알림 분리 후보), `NCGhost`(약 640줄, 2026-12-08 빙의 추가: 빙의 AI 분리 후보), UI 프리팹 경로 `Resources.Load("UI/Scenes/…")`가 여러 파일에 흩어져 있음, 유령 방식 두 개 공존(`ghostEventMode`, 2인 테스트 뒤 결정), 1:1·2:2 공존(`teamSize`, 2:2 결론 뒤 정리).

## 작업 지침
- **모든 대답은 한글로 쓴다.** 설명·질문·요약·최종 보고까지 전부 해당하고, 코드·파일명·식별자만 원문 그대로 둔다.
- 수치 하드코딩 금지. `NCBalance`에 필드를 추가한다. C# 기본값을 바꿔도 기존 에셋 값은 남으므로 에셋도 확인한다.
- **수치는 `Data_Table.CSV`에서 고친다**(팀 방식, 2026-11-30). CSV에 있는 항목은 에셋 값을 덮어쓰므로 에셋을 고쳐도 반영되지 않는다. CSV를 고친 뒤 플레이를 다시 시작해야 반영된다(플레이 중 즉시 반영 안 됨). CSV에 없는 항목(soloTest, 유령 이벤트, 탄환 튕김, 보상 등)은 에셋에서 고친다. 새 필드를 CSV에 넣을 때는 "Unity 필드명"을 정확히 쓴다(없는 이름은 콘솔에 `[Data_Table]` 오류가 나고 그 행은 무시된다).
  - CSV에 있는 항목: 플레이어 체력·이동, 사격(피해·간격·탄속·사거리·탄창·재장전), 과충전, 경기 시간·지배율 증가·카운트다운, 부활·보호·회복, 점령 반경, 캠프 재등장, 유령 감지·추적 여유, 유령 3종의 count·hp·speed·damage·contactInterval·radius·bodyScale, 판정 반경, 대쉬, 안내 메시지 시간
  - 에셋에만 있는 항목: `messageMinSeconds`(알림 줄 세우기), `dominanceHoldCap`(추가 시간 상한 99), `soloTest`·`soloDummy`·`dummy*`, `ghostEvent*`·유령 `eventBonus`·`killHeal`, `ghostLostSeconds`·`ghostReturnHealPerSecond`, `bulletBounces`·`bounceDamageMultiplier`, `spectateDelaySeconds`, 보상(`speedReward*`·`healthReward*`)
- 씬을 통째로 다시 만드는 도구는 제거했다(수작업 가구 배치 보호). 씬은 에디터에서 직접 고친다.
- 맵·가구 모델은 Read/Write가 켜져 있어야 한다(실행 중 NavMesh 굽기). `Assets/Map`, `NC/Resources/Asset/Meshes`는 `NCMapMeshImporter`가 자동으로 켠다. 다른 폴더에 두면 직접 켠다.
- UI에 새 글자를 쓰면 `NCUi.Glyphs`에 추가한다.
- 2인 테스트: Multiplayer Play Mode로 Host와 Client를 띄운다. MPPM은 `Library/VP` 아래 복제본을 만들어 경로가 길어지므로 프로젝트를 짧은 영문 경로에 둔다(길면 `TestNewCustomAssembly.asmdef`를 못 읽는다며 멈춘다).
- 혼자 테스트: `NCBalance.soloTest`를 켜고 방을 만들면 허수아비가 2P로 들어와 준비 완료 상태가 된다. 사람이 들어오면 허수아비가 자리를 넘긴다 — 대기실뿐 아니라 허수아비와 경기 중·결과 화면이어도 넘기고 둘 다 대기실로 돌아간다(`NCSession.ServerReturnToLobby`, 2026-12-07. 전엔 대기실에서만 넘겨 한 판 끝난 방에 친구가 들어오면 "참가할 수 없음"으로 끊겼다). 대기실에서 사람이 나가면 다시 선다.
- 플레이어 입력은 `GetInput` 대신 `NCPlayer.TryGetInput`으로 받는다(허수아비 입력 포함).
- **맵·에셋은 패키지(.unitypackage)를 통째로 가져오지 않는다.** 가져오기 창에서 필요한 폴더만 체크한다. 2026-11-30 `Room_v03_w02` 패키지에 URP 템플릿(`Settings`·`InputSystem_Actions`·`Readme`·`TutorialInfo`·`SampleScene`)이 들어 있어 이 프로젝트의 URP 설정을 옛 버전으로 덮어썼다(git으로 복구함). 새 모델은 `Assets/Map` 아래에 둔다(Read/Write 자동).
- **씬은 한 번에 한 사람만 고친다.** `NC_Game.unity`는 병합이 거의 불가능하다. 고치기 전에 팀에 알리고, 끝나면 바로 커밋·푸시한다.
- **팀 배포 빌드는 `NC → 빌드 → zip 만들기` 메뉴로만 만들고 GitHub Releases에 올린다**(저장소에 커밋하지 않음, 2026-12-01). 출력은 항상 프로젝트 안 `Builds/`(gitignore). 정식 빌드만 soloTest가 켜져 있으면 거부한다. 올리는 순서는 `README.md`
- **커밋 전 확인**: `NCBalance.asset`의 `soloTest`가 0인지 본다. Unity가 자동으로 바꾼 폰트(`*SDF.asset`)는 빼고 커밋한다. 빌드하면 폰트 3개와 `Assets/Settings` 2개·`ProjectSettings` 2개(Graphics·ProjectSettings)가 바뀌는데 내용 변화가 없거나 폰트 캐시라 되돌린다(`git checkout --`). 이 문서의 파일 표·결정 표와 진행상황.md도 같이 갱신한다.
- **에디터에서 글자가 빈칸으로 보이면**(자리만 있고 안 보임) 동적 폰트 캐시가 깨진 것이다(글자표만 남고 아틀라스 그림이 빔, "Importer generated inconsistent result" 경고와 같은 원인). 그 폰트 에셋(주로 `Assets/Fonts/MalgunGothic SDF`)을 Inspector에서 Clear Dynamic Data 하고 그 에셋만 커밋한다. 빌드는 빌드 때 동적 데이터를 지우므로 영향 없음(2026-12-08 대기실 나가기 팝업 "방에서" 빠짐: 남·서·방·북·동·쪽 6자)
- **큰 기능이 끝날 때마다 가벼운 점검**: 쓰지 않는 파일, 이름으로 찾는 코드, 500줄 넘는 파일을 확인하고 결과를 진행상황.md에 한 줄 남긴다.

## 남은 작업
- 타이틀 설정 화면, 타이틀 이미지의 제목 교체, 정식 아트·이펙트.
- 보상 3종은 2026-11-29에 구현됨. 2인 체감 확인과 밸런스 조정이 남음.
