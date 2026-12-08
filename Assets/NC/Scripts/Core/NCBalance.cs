using UnityEngine;
using UnityEngine.Serialization;

/// <summary>캐릭터 역할(대기실에서 고른다). 수치는 NCBalance의 역할별 배율.</summary>
public enum NCRole
{
    Vanguard, // 돌격: 산탄총, 체력 높음 — 구역 안에서 버틴다
    Marksman, // 사수: 사거리 길고 한 발이 셈, 체력 낮음 — 엄폐물 뒤에서 견제
    Hunter,   // 사냥꾼: 유령에게 주는 피해 큼, 빠름 — 유령 무리를 맡는다
}

/// <summary>솔로 테스트 허수아비의 행동.</summary>
public enum NCDummyMode
{
    Stand,     // 2P 스폰에 가만히 서 있는다
    Zone,      // 점령지로 걸어가 그 안에서 좌우로 왕복한다
    ZoneShoot, // Zone + 1P가 보이고 사거리 안이면 쏜다
}

/// <summary>
/// Mansion Clash 수치(통합 기획서 1.0의 5·6장). 거리 단위는 1유닛.
/// 에셋: Assets/NC/Resources/NCBalance.asset
/// </summary>
[CreateAssetMenu(fileName = "NCBalance", menuName = "NightmareCleaner/NC Balance")]
public class NCBalance : ScriptableObject
{
    [Header("테스트")]
    [Tooltip("켜면 2P 자리에 허수아비 상대가 생겨 혼자 PvP를 시험할 수 있다. 대기실에 사람이 들어오면 허수아비가 자리를 넘긴다")]
    public bool soloTest = false;
    [Tooltip("허수아비 행동: 가만히 / 점령지 왕복 / 점령지 왕복 + 사격")]
    public NCDummyMode soloDummy = NCDummyMode.ZoneShoot;
    [Tooltip("허수아비 조준 오차(유닛). 0이면 정확히 맞힌다")]
    public float dummyAimJitter = 0.6f;
    [Tooltip("허수아비가 점령지에서 한쪽으로 움직이는 시간(초)")]
    public float dummyStrafeSeconds = 1.2f;

    [Header("팀 (시험 중)")]
    [Tooltip("한 팀 인원. 1 = 1:1(기본), 2 = 2:2(시험 중, 2026-12-08 제출 빌드는 1:1). 팀 = 슬롯 % 2(슬롯 0·2 = 1팀, 1·3 = 2팀)")]
    [Range(1, 2)] public int teamSize = 1;
    [Tooltip("같은 팀 두 번째 사람(슬롯 2·3)이 팀 스폰 지점에서 옆으로 떨어져 서는 거리")]
    public float teamSpawnSpacing = 1.5f;

    [Header("경기")]
    public float countdownSeconds = 3f;
    public float matchSeconds = 240f;
    public float dominancePerSecond = 1f;
    [Tooltip("중앙 점령 구역 반경")]
    public float captureRadius = 4f;
    public float messageSeconds = 2f;
    [Tooltip("알림이 겹칠 때 앞 알림을 최소 이만큼(초) 보여 준 뒤 다음 알림으로 넘긴다")]
    public float messageMinSeconds = 1.2f;

    [Header("점령 — 빼앗기 → 쌓기 (2026-12-08 재설계)")]
    [Tooltip("중립 구역을 한 팀만 서서 처음 차지하는 데 걸리는 시간(초)")]
    public float zoneNeutralCaptureSeconds = 3f;
    [Tooltip("상대 팀 구역을 빼앗는 데 걸리는 시간(초). 구역 주인 팀은 구역을 비워도·대치 중에도 지배율이 오른다")]
    public float zoneCaptureSeconds = 5f;
    [Tooltip("빼앗던 팀이 구역을 비우면 진행도가 줄어드는 속도(1 = 1초에 가득 → 0)")]
    public float zoneCaptureDecayPerSecond = 0.35f;
    [Tooltip("연장전: 지고 있는 팀이 구역을 이 시간 동안 비우면 끝난다(초)")]
    public float overtimeGraceSeconds = 2f;
    [Tooltip("연장전 최대 길이(초). 넘으면 앞선 팀 승리, 같으면 구역 주인 승리")]
    public float overtimeMaxSeconds = 60f;
    [Tooltip("추가 시간: 상대가 구역 위에 있으면 오르는 팀의 지배율이 여기서 멈춘다(100% 승리 보류). 상대가 비우면 다시 올라 100%")]
    public float dominanceHoldCap = 99f;

    [Header("플레이어")]
    public int playerMaxHp = 100;
    public float playerMoveSpeed = 5f;
    [Tooltip("탄환 판정용 몸 반경")]
    public float playerRadius = 0.35f;

    [Header("회복·부활")]
    public float regenDelaySeconds = 7f;
    public float regenPerSecond = 10f;
    public float respawnSeconds = 4f;
    public float protectSeconds = 2f;
    [Tooltip("쓰러진 뒤 카메라가 상대를 따라가기(관전) 시작할 때까지(초)")]
    public float spectateDelaySeconds = 1f;

    [Header("사격 (투사체)")]
    public int shotDamage = 20;
    public float fireInterval = 0.28f;
    public int magazineSize = 12;
    public float reloadSeconds = 1.8f;
    public float shotRange = 12f;
    public float bulletSpeed = 14f;
    public float bulletRadius = 0.15f;
    [Tooltip("시험용: 탄환이 벽·가구에 닿으면 튕기는 횟수. 0이면 튕기지 않고 사라진다")]
    public int bulletBounces = 0;
    [Tooltip("튕길 때마다 곱하는 피해 배율(0.5면 20 → 10). 튕겨도 사거리는 늘지 않는다(남은 거리만큼만)")]
    public float bounceDamageMultiplier = 0.5f;

    [Header("과충전 (Q) — 탄약 무제한 + 발사 간격 감소")]
    public float overchargeSeconds = 5f;
    public float overchargeFireInterval = 0.168f;

    [Header("대쉬 (마우스 우클릭) — 무적 없음, 대쉬 중 사격 불가")]
    public float dashDistance = 3.5f;
    public float dashSeconds = 0.2f;
    [Tooltip("사용한 순간부터 다시 쓸 수 있을 때까지")]
    public float dashCooldownSeconds = 4.5f;

    [System.Serializable]
    public class GhostStats
    {
        public int count;
        public float hp;
        public float speed;
        public int damage;
        [Tooltip("몸이 닿아 있는 동안 다시 피해를 주는 간격(초). 처음 닿으면 바로 피해")]
        [FormerlySerializedAs("recovery")]
        public float contactInterval;
        [Tooltip("이 유령을 처치한 생존 플레이어가 회복하는 체력")]
        public int killHeal;
        [Tooltip("탄환 판정용 몸 반경")]
        public float radius;
        public float bodyScale;
    }

    [Header("빙의 — 유령 무리를 전멸시킨 팀에게 같은 편 유령 하나 (2026-12-08)")]
    [Tooltip("빙의 유령이 머무는 시간(초)")]
    public float possessSeconds = 30f;
    public float possessHp = 220f;
    public float possessSpeed = 3.6f;
    public int possessDamage = 14;
    [Tooltip("접촉 피해 간격(초)")]
    public float possessContactInterval = 0.9f;
    [Tooltip("적을 알아채는 거리. 적이 없으면 중앙 점령지로 가서 구역 인원으로 센다")]
    public float possessDetectRange = 8f;
    [Tooltip("전멸시킨 팀이 이 무리에 준 피해 비율이 이보다 낮으면 \"가로챔\" 알림")]
    [Range(0f, 1f)] public float stealDamageShare = 0.5f;

    [Header("정전 — 유령 무리가 나온 방은 불이 꺼지고 우리 팀 손전등 안만 보인다 (2026-12-08)")]
    public bool blackoutEnabled = true;
    [Tooltip("어둠의 짙기(0~1)")]
    [Range(0f, 1f)] public float blackoutDarkness = 0.93f;
    [Tooltip("손전등 거리(유닛)")]
    public float flashlightRange = 8f;
    [Tooltip("손전등 반각(도)")]
    public float flashlightHalfAngle = 30f;
    [Tooltip("몸 둘레로 늘 보이는 반경(유닛)")]
    public float flashlightAuraRadius = 1.4f;
    [Tooltip("총을 쏘면 총구 불빛으로 드러나는 반경(유닛)과 시간(초)")]
    public float muzzleRevealRadius = 2.2f;
    public float muzzleRevealSeconds = 0.7f;

    [System.Serializable]
    public class RoleStats
    {
        public string displayName;
        [Tooltip("기본값(CSV) 대비 배율")]
        public float hp = 1f;
        public float moveSpeed = 1f;
        public float damage = 1f;
        public float fireInterval = 1f;
        public float magazine = 1f;
        public float reload = 1f;
        public float range = 1f;
        public float bulletSpeed = 1f;
        [Tooltip("한 번에 나가는 탄 수(산탄). 1이면 한 발")]
        public int pellets = 1;
        [Tooltip("산탄이 퍼지는 전체 각도(도)")]
        public float spreadDegrees = 0f;
        [Tooltip("유령에게 주는 피해 배율(빙의 유령 포함)")]
        public float ghostDamage = 1f;
    }

    [Header("역할 — 대기실에서 1·2·3으로 고른다. 값은 CSV 기본값에 곱하는 배율")]
    public RoleStats vanguard = new RoleStats { displayName = "돌격", hp = 1.25f, moveSpeed = 0.92f, damage = 0.45f, fireInterval = 2.7f, magazine = 0.5f, reload = 1.1f, range = 0.6f, pellets = 5, spreadDegrees = 26f };
    public RoleStats marksman = new RoleStats { displayName = "사수", hp = 0.8f, damage = 1.7f, fireInterval = 2f, magazine = 0.67f, reload = 1.05f, range = 1.45f, bulletSpeed = 1.5f };
    public RoleStats hunter = new RoleStats { displayName = "사냥꾼", hp = 0.9f, moveSpeed = 1.12f, damage = 0.85f, fireInterval = 0.85f, magazine = 1.17f, reload = 0.9f, range = 0.9f, bulletSpeed = 1.15f, ghostDamage = 2.2f };

    public RoleStats GetRole(NCRole role)
    {
        switch (role)
        {
            case NCRole.Marksman: return marksman;
            case NCRole.Hunter: return hunter;
            default: return vanguard;
        }
    }

    public int MaxHpOf(NCRole role) => Mathf.Max(1, Mathf.RoundToInt(playerMaxHp * GetRole(role).hp));
    public float MoveSpeedOf(NCRole role) => playerMoveSpeed * GetRole(role).moveSpeed;
    public int DamageOf(NCRole role) => Mathf.Max(1, Mathf.RoundToInt(shotDamage * GetRole(role).damage));
    public float FireIntervalOf(NCRole role) => fireInterval * GetRole(role).fireInterval;
    public int MagazineOf(NCRole role) => Mathf.Max(1, Mathf.RoundToInt(magazineSize * GetRole(role).magazine));
    public float ReloadOf(NCRole role) => reloadSeconds * GetRole(role).reload;
    public float RangeOf(NCRole role) => shotRange * GetRole(role).range;
    public float BulletSpeedOf(NCRole role) => bulletSpeed * GetRole(role).bulletSpeed;

    [Header("유령 보상 — 한 종류만 보유, 새 보상은 기존 보상을 교체, 사망 시 해제")]
    [Tooltip("빠른 유령 보상: 이동 속도 배율과 시간(대쉬에는 영향 없음)")]
    public float speedRewardMultiplier = 1.2f;
    public float speedRewardSeconds = 12f;
    [Tooltip("탱커 유령 보상: 최대·현재 체력 증가량과 시간")]
    public int healthRewardAmount = 20;
    public float healthRewardSeconds = 15f;

    [Header("유령 (캠프마다 종류가 정해짐: 위 돌출부 기본, 좌우 방은 빠른·탱커를 무작위로 나눔)")]
    public GhostStats basic = new GhostStats { count = 5, hp = 40, speed = 2.5f, damage = 8, contactInterval = 1f, killHeal = 5, radius = 0.45f, bodyScale = 1f };
    public GhostStats fast = new GhostStats { count = 3, hp = 60, speed = 4f, damage = 10, contactInterval = 0.8f, killHeal = 8, radius = 0.4f, bodyScale = 0.8f };
    public GhostStats tank = new GhostStats { count = 1, hp = 200, speed = 2f, damage = 20, contactInterval = 1.4f, killHeal = 20, radius = 0.65f, bodyScale = 1.5f };
    public float ghostDetectRange = 6f;
    [Tooltip("추적 중인 유령이 활동 영역 밖으로 따라가는 거리. 목표도 이 범위 안에 있으면 계속 쫓는다(새로 알아채는 것은 영역 안에서만)")]
    public float ghostChaseMargin = 3f;
    [Tooltip("목표를 놓친 뒤 그 자리에서 다시 찾는 시간. 이 안에 목표가 돌아오면 추적을 이어 간다")]
    public float ghostLostSeconds = 1.5f;
    [Tooltip("복귀하는 동안 초당 회복하는 체력(최대 체력 대비 비율). 복귀 중에도 맞는다")]
    public float ghostReturnHealPerSecond = 0.25f;
    [Tooltip("캠프 전멸 후 재등장까지(유령 이벤트를 끈 경우만)")]
    public float campRespawnSeconds = 40f;

    [Header("유령 이벤트 — 정해진 시간에 방 하나에 유령 무리가 나오고(그 방은 정전), 전멸시킨 팀이 빙의 유령을 얻는다")]
    [Tooltip("켜면 평소엔 유령이 없고 이벤트 때만 나온다(아이템 보상 없음). 끄면 상시 캠프 + 막타 보상 방식")]
    public bool ghostEventMode = true;
    [Tooltip("경기 시작 후 첫 유령 등장까지(초). 예고는 그보다 ghostEventWarningSeconds 먼저")]
    public float ghostEventFirstSeconds = 25f;
    [Tooltip("유령 등장 간격(초). 다음 무리가 나오면 이전 무리는 사라진다")]
    public float ghostEventIntervalSeconds = 50f;
    [Tooltip("등장 전에 위치를 예고하는 시간(초)")]
    public float ghostEventWarningSeconds = 12f;

    private static NCBalance _cached;

    public static NCBalance Get
    {
        get
        {
            if (_cached == null)
            {
                NCBalance asset = Resources.Load<NCBalance>("NCBalance");

                if (asset == null)
                {
                    Debug.LogWarning("[NCBalance] Resources/NCBalance.asset 이 없어 기본값을 사용합니다.");
                    _cached = CreateInstance<NCBalance>();
                }
                else
                {
                    _cached = Instantiate(asset);
                }
                NCBalanceCsvLoader.Apply(_cached);

                if (SoloBuild)
                {
                    _cached.soloTest = true; // 복사본만 바꾼다(에셋은 그대로)
                }
            }

            return _cached;
        }
    }

    /// <summary>테스트 빌드 표시 파일(빌드 데이터 폴더 MansionClash_Data 안). NCBuildTool이 테스트 빌드에만 넣는다.</summary>
    public const string SoloMarkerFile = "NC_SoloDefault";

    /// <summary>
    /// 빌드를 혼자 테스트(허수아비) 모드로 켤지: 테스트 빌드 표시 파일이 있거나 실행 인자 "-solo".
    /// 팀 배포 빌드는 에셋 soloTest 0으로 만들고 허수아비는 이것으로만 켠다.
    /// 에디터에서는 데이터 폴더가 Assets라 표시 파일이 없고 인자도 없어 영향이 없다.
    /// </summary>
    public static bool SoloBuild { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ReadSoloBuild()
    {
        bool argument = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-solo") >= 0;
        bool marker = Application.isEditor == false && System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, SoloMarkerFile));
        SoloBuild = argument || marker;
        if (SoloBuild)
        {
            Debug.Log($"[NCBalance] 혼자 테스트(허수아비) 모드: {(marker ? "테스트 빌드" : "실행 인자 -solo")}");
        }
    }

    /// <summary>한 경기 최대 인원(teamSize × 2). 슬롯은 0 ~ MaxPlayers-1.</summary>
    public int MaxPlayers => Mathf.Clamp(teamSize, 1, 2) * 2;

    public int RequiredPlayers => soloTest ? 1 : MaxPlayers;

    public GhostStats GetGhost(NCGhostType type)
    {
        switch (type)
        {
            case NCGhostType.Fast: return fast;
            case NCGhostType.Tank: return tank;
            default: return basic;
        }
    }
}
