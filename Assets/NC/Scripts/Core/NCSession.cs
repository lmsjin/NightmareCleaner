using System.Collections.Generic;
using Fusion;
using UnityEngine;

/// <summary>경기 단계.</summary>
public enum NCPhase
{
    Lobby,
    Countdown,
    Playing,
    Result,
}

/// <summary>점령 구역 상태.</summary>
public enum NCZoneState
{
    Empty,
    TeamA,
    TeamB,
    Contested,
}

/// <summary>유령 이벤트 단계.</summary>
public enum NCEventPhase
{
    None,    // 첫 예고 전
    Warning, // 다음 등장 위치 예고 중
    Active,  // 무리가 나와 있음(다음 예고가 끝나면 사라짐)
}

/// <summary>종료 사유.</summary>
public enum NCEndCause
{
    None,
    Dominance,
    TimeUp,
    Draw,
    OpponentLeft,
    Overtime, // 연장전 끝에 지배율 우세
}

/// <summary>
/// 1:1·2:2 점령전 한 경기를 확정하는 호스트 관리자(씬 배치 NetworkObject).
///  대기실 → 카운트다운 → 진행 → 결과 → 대기실
/// 한 Tick 순서(기획서 12장): 피해·사망 → 캠프 보상 → 점령 인원 → 지배율 → 100%·시간 → 결과 1회.
/// 2026-12-08 재설계: 지배율은 구역 주인 팀만 오르고(NCZone), 시간이 끝나도 지고 있는 팀이 구역에 있으면 연장전.
/// 플레이어 이동·사격 뒤에 돌도록 실행 순서를 늦춘다.
/// </summary>
[DefaultExecutionOrder(1000)]
[RequireComponent(typeof(NetworkObject))]
public class NCSession : NetworkBehaviour
{
    public const float WinDominance = 100f;

    public static NCSession Instance { get; private set; }

    [Tooltip("중앙 점령 구역의 중심")]
    [SerializeField] private Transform startZone;

    [Networked] public NCPhase Phase { get; set; }
    [Networked] public NCEndCause Cause { get; set; }
    [Networked] public NCZoneState Zone { get; set; }
    [Networked] private TickTimer PhaseTimer { get; set; }

    /// <summary>Networked 개인 통계 배열 크기(최대 인원 2:2 = 4). 실제 인원은 NCBalance.MaxPlayers.</summary>
    public const int MaxPlayerSlots = 4;

    /// <summary>승리 팀(0·1). 무승부면 -1.</summary>
    [Networked] public int WinnerTeam { get; set; }

    /// <summary>팀별 지배율(0~100, 내부 소수). 1:1이면 팀 = 슬롯.</summary>
    [Networked, Capacity(2)] public NetworkArray<float> Dominance => default;

    // 결과 화면 통계(슬롯=개인별, 판정에는 쓰지 않는다). 플레이어가 나가도 남도록 여기에 둔다.
    [Networked, Capacity(MaxPlayerSlots)] public NetworkArray<int> Kills => default;
    [Networked, Capacity(MaxPlayerSlots)] public NetworkArray<int> Deaths => default;
    [Networked, Capacity(MaxPlayerSlots)] public NetworkArray<int> GhostClears => default; // 유령 소탕: 한 무리(캠프)를 다 잡은 횟수(마지막 한 마리를 처치한 사람)
    [Networked, Capacity(MaxPlayerSlots)] public NetworkArray<int> Shots => default;
    [Networked, Capacity(MaxPlayerSlots)] public NetworkArray<int> Hits => default;
    [Networked, Capacity(MaxPlayerSlots)] public NetworkArray<float> ZoneSeconds => default;

    // 유령 이벤트(ghostEventMode). 캠프는 NCGhostCamp.Sorted() 번호로 가리킨다(모든 PC에서 같은 순서).
    [Networked] public NCEventPhase EventPhase { get; set; }
    [Networked] public int EventCamp { get; set; }           // 예고·진행 중인 캠프 번호, 없으면 -1
    [Networked] private TickTimer EventTimer { get; set; }
    [Networked] private int EventCount { get; set; }          // 지금까지 등장시킨 횟수(위치 순서용)
    [Networked] private int EventFirstSide { get; set; }      // 0 = 서쪽 먼저, 1 = 동쪽 먼저

    public NCGhostCamp EventCampObject => NCGhostCamp.FindBySortedIndex(EventCamp);

    private const float CenterLineTolerance = 1f;                  // |x|가 이보다 작으면 가운데 줄 캠프
    private readonly List<int> _eventQueue = new List<int>();      // Host 전용: 이번 바퀴에 남은 캠프 번호
    public float EventRemaining => EventTimer.RemainingTime(Runner) ?? 0f;

    /// <summary>결과에 남길 남은 시간.</summary>
    [Networked] private float FinalRemaining { get; set; }

    /// <summary>준비·카운트다운 중 상대가 나간 횟수(대기실 안내용).</summary>
    [Networked] public int PartnerLeftCount { get; set; }

    public bool IsPlaying => Phase == NCPhase.Playing;
    public bool IsFinished => Phase == NCPhase.Result;
    public Vector3 ZonePosition => startZone != null ? startZone.position : Vector3.zero;

    public float RemainingSeconds
    {
        get
        {
            switch (Phase)
            {
                case NCPhase.Playing: return Mathf.Max(0f, PhaseTimer.RemainingTime(Runner) ?? 0f);
                case NCPhase.Result: return FinalRemaining;
                default: return NCBalance.Get.matchSeconds;
            }
        }
    }

    public float CountdownSeconds => Phase == NCPhase.Countdown ? Mathf.Max(0f, PhaseTimer.RemainingTime(Runner) ?? 0f) : 0f;

    /// <summary>화면 표시용 정수 지배율. 내림이라 100% 전에는 100이 나오지 않는다.</summary>
    public int DominancePercent(int slot) => Mathf.FloorToInt(Dominance[slot]);

    /// <summary>상대가 구역 위에 있을 때 지배율이 멈추는 값(추가 시간, 100 이하).</summary>
    public static float HoldCap => Mathf.Min(WinDominance, NCBalance.Get.dominanceHoldCap);

    /// <summary>이 팀이 추가 시간에 막혀 있는지(화면 표시용): 상한에 닿았고 상대가 구역 위에 있다.</summary>
    public bool IsOnHold(int team)
    {
        if (team < 0 || team > 1 || Dominance[team] < HoldCap - 0.001f) return false;
        return Zone == NCZoneState.Contested || Zone == (team == 0 ? NCZoneState.TeamB : NCZoneState.TeamA);
    }

    private bool _retryRequested;
    private bool _startRequested;
    private bool _lobbyRequested; // ServerReturnToLobby: 다음 Tick에 경기를 버리고 대기실로
    private int _lastPlayerCount;
    private Renderer[] _zoneRenderers;
    private int _shownZone = -1;

    public override void Spawned()
    {
        Instance = this;

        // 두 플레이어는 서로의 이동을 막지 않는다.
        Physics.IgnoreLayerCollision(NCPlayer.Layer, NCPlayer.Layer, true);

        if (startZone != null)
        {
            _zoneRenderers = startZone.GetComponentsInChildren<Renderer>();
        }

        if (Object.HasStateAuthority)
        {
            Phase = NCPhase.Lobby;
            WinnerTeam = -1;
            EventCamp = -1;
        }
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>결과 화면의 [대기실로]. 호스트만.</summary>
    public void RequestRetry()
    {
        if (Object != null && Object.HasStateAuthority && IsFinished)
        {
            _retryRequested = true;
        }
    }

    /// <summary>
    /// 허수아비와 경기 중이거나 결과 화면일 때 사람이 참가하면(NCLauncher) 경기를 버리고 대기실로 돌린다. Host 전용.
    /// 다음 Tick의 FixedUpdateNetwork에서 처리하므로, 허수아비가 빠지며 생기는 "상대가 나감" 처리보다 나중에 적용된다.
    /// </summary>
    public void ServerReturnToLobby()
    {
        if (Object != null && Object.HasStateAuthority && Phase != NCPhase.Lobby)
        {
            _lobbyRequested = true;
        }
    }

    /// <summary>대기실의 [게임 시작]. 호스트만.</summary>
    public void RequestStart()
    {
        if (Object != null && Object.HasStateAuthority && Phase == NCPhase.Lobby)
        {
            _startRequested = true;
        }
    }

    public bool CanStart
    {
        get
        {
            int ready = 0;
            foreach (NCPlayer player in NCPlayer.All)
            {
                ready += player.Ready ? 1 : 0;
            }

            int count = NCPlayer.All.Count;
            return Phase == NCPhase.Lobby && count >= NCBalance.Get.RequiredPlayers && ready == count;
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (Object.HasStateAuthority == false)
        {
            return;
        }

        int count = NCPlayer.All.Count;
        bool someoneLeft = count < _lastPlayerCount;
        _lastPlayerCount = count;

        if (someoneLeft)
        {
            HandleLeave();
        }

        // 사람이 허수아비 자리를 넘겨받았다: 경기·결과를 버리고 대기실로(위 "상대가 나감" 결과도 덮어쓴다).
        if (_lobbyRequested)
        {
            _lobbyRequested = false;
            ResetMatch();
            Phase = NCPhase.Lobby;
            _retryRequested = false;
            return;
        }

        switch (Phase)
        {
            case NCPhase.Lobby:
                if (_startRequested)
                {
                    _startRequested = false;

                    if (CanStart)
                    {
                        StartCountdown();
                    }
                }
                break;

            case NCPhase.Countdown:
                if (PhaseTimer.Expired(Runner))
                {
                    Phase = NCPhase.Playing;
                    PhaseTimer = TickTimer.CreateFromSeconds(Runner, NCBalance.Get.matchSeconds);
                    Debug.Log("[NCSession] 경기 시작");
                }
                break;

            case NCPhase.Playing:
                TickMatch();
                break;

            case NCPhase.Result:
                if (_retryRequested)
                {
                    ResetMatch();
                    Phase = NCPhase.Lobby;
                }
                break;
        }

        _retryRequested = false;
    }

    private void HandleLeave()
    {
        switch (Phase)
        {
            case NCPhase.Lobby:
                PartnerLeftCount++;
                break;

            case NCPhase.Countdown:
                PartnerLeftCount++;
                ResetMatch();
                Phase = NCPhase.Lobby;
                break;

            case NCPhase.Playing:
                // 한 팀이 모두 나가면 남은 팀의 승리. 2:2에서 한 명만 나가 양 팀이 남아 있으면 계속한다.
                bool teamA = false;
                bool teamB = false;
                foreach (NCPlayer player in NCPlayer.All)
                {
                    teamA |= player.Team == 0;
                    teamB |= player.Team == 1;
                }

                if (teamA == false || teamB == false)
                {
                    Finish(teamA ? 0 : 1, NCEndCause.OpponentLeft);
                }
                break;
        }
    }

    private void StartCountdown()
    {
        ResetMatch();
        Phase = NCPhase.Countdown;
        PhaseTimer = TickTimer.CreateFromSeconds(Runner, NCBalance.Get.countdownSeconds);

        // 유령 이벤트 모드에선 경기 중 정해진 시간에만 나온다(TickEvents).
        if (NCBalance.Get.ghostEventMode)
        {
            EventFirstSide = Random.Range(0, 2);
            return;
        }

        foreach (NCGhostCamp camp in NCGhostCamp.All)
        {
            camp.ServerStart();
        }
    }

    private void TickMatch()
    {
        // ① 피해를 모두 모은 뒤 한꺼번에 확정 → 사망·부활·회복
        NCBulletSystem bullets = NCBulletSystem.Instance;
        if (bullets != null)
        {
            bullets.ServerStep();
        }

        NCGhost.ServerTickAll();

        if (bullets != null)
        {
            bullets.ServerApplyHits();
        }

        foreach (NCPlayer player in NCPlayer.All)
        {
            player.Health.ServerTick();
        }

        // ② 캠프 전멸·보상(이벤트 모드에선 보상 없음) → 유령 이벤트 예고·등장
        foreach (NCGhostCamp camp in NCGhostCamp.All)
        {
            camp.ServerTick();
        }

        if (NCBalance.Get.ghostEventMode)
        {
            TickEvents();
        }

        // ③ 점령 인원(빙의 유령도 자기 팀 인원으로 센다)
        bool a = false;
        bool b = false;

        foreach (NCPlayer player in NCPlayer.All)
        {
            if (player.Health.IsDown || IsInZone(player.transform.position) == false)
            {
                continue;
            }

            player.Health.ServerEndProtection();
            ZoneSeconds.Set(player.Slot, ZoneSeconds[player.Slot] + Runner.DeltaTime);
            a |= player.Team == 0;
            b |= player.Team == 1;
        }

        foreach (NCGhost ghost in NCGhost.All)
        {
            if (ghost.IsPossessed && IsInZone(ghost.transform.position))
            {
                a |= ghost.Team == 0;
                b |= ghost.Team == 1;
            }
        }

        Zone = a && b ? NCZoneState.Contested : (a ? NCZoneState.TeamA : (b ? NCZoneState.TeamB : NCZoneState.Empty));

        // ④ 지배율: 구역 주인 팀만 오른다(빼앗기 → 쌓기, NCZone)
        NCZone zone = NCZone.Instance;
        int gainTeam = zone != null ? zone.ServerTick(a, b, Runner.DeltaTime) : (a != b ? (a ? 0 : 1) : -1);
        if (gainTeam >= 0)
        {
            float next = Dominance[gainTeam] + NCBalance.Get.dominancePerSecond * Runner.DeltaTime;
            // 추가 시간(2026-12-08 사용자 요청): 상대(빙의 유령 포함)가 구역 위에 있으면 99%에서 멈춘다. 이미 넘었으면 깎지 않는다.
            bool enemyOnZone = gainTeam == 0 ? b : a;
            float cap = enemyOnZone ? Mathf.Max(Dominance[gainTeam], HoldCap) : WinDominance;
            Dominance.Set(gainTeam, Mathf.Min(cap, next));
        }

        // ⑤ 100% → 시간 종료(연장전) 순서로 검사
        if (Dominance[0] >= WinDominance)
        {
            Finish(0, NCEndCause.Dominance);
        }
        else if (Dominance[1] >= WinDominance)
        {
            Finish(1, NCEndCause.Dominance);
        }
        else if (PhaseTimer.Expired(Runner))
        {
            float diff = Dominance[0] - Dominance[1];
            int leader = diff > 0f ? 0 : (diff < 0f ? 1 : -1);

            if (zone != null && zone.ServerOvertime(leader, a, b, Runner.DeltaTime))
            {
                return; // 연장전 계속
            }

            bool overtime = zone != null && zone.Overtime;
            if (leader < 0 && zone != null)
            {
                leader = zone.Owner; // 연장전 최대 시간까지 같으면 구역 주인 승리
            }

            if (leader < 0)
            {
                Finish(-1, NCEndCause.Draw);
            }
            else
            {
                Finish(leader, overtime ? NCEndCause.Overtime : NCEndCause.TimeUp);
            }
        }
    }

    // ───────── 유령 이벤트 (Host 전용) ─────────

    /// <summary>
    /// 첫 등장(ghostEventFirstSeconds)부터 ghostEventIntervalSeconds마다 방 하나에 유령 무리를 낸다.
    /// 등장 ghostEventWarningSeconds 전에 위치를 예고하고, 새 무리가 나오면 이전 무리는 사라진다.
    /// 위치 순서: 먼저 정한 쪽 → 반대쪽 → 가운데(연회장) 반복. 좌우는 점령지에서 같은 거리(맵 대칭).
    /// </summary>
    private void TickEvents()
    {
        NCBalance balance = NCBalance.Get;

        if (EventTimer.IsRunning == false)
        {
            EventPhase = NCEventPhase.None;
            EventTimer = TickTimer.CreateFromSeconds(Runner, Mathf.Max(0.1f, balance.ghostEventFirstSeconds - balance.ghostEventWarningSeconds));
            return;
        }

        if (EventTimer.Expired(Runner) == false)
        {
            return;
        }

        if (EventPhase == NCEventPhase.Warning)
        {
            // 예고 끝: 이전 무리를 없애고 예고한 방에 새 무리를 낸다.
            foreach (NCGhostCamp camp in NCGhostCamp.All)
            {
                camp.ServerClear();
            }

            NCGhostCamp next = EventCampObject;
            if (next != null)
            {
                next.ServerStart();
            }

            EventCount++;
            EventPhase = NCEventPhase.Active;
            EventTimer = TickTimer.CreateFromSeconds(Runner, Mathf.Max(0.1f, balance.ghostEventIntervalSeconds - balance.ghostEventWarningSeconds));
            return;
        }

        // 첫 예고 또는 진행 중 → 다음 위치 예고(지금 무리는 등장 때까지 남는다)
        EventCamp = PickEventCamp(EventCount);
        NCGhostCamp upcoming = EventCampObject;
        if (upcoming != null && upcoming.IsActive == false)
        {
            upcoming.ServerPrepare(); // 나올 종류를 미리 정해 예고에 보여 준다
        }

        EventPhase = NCEventPhase.Warning;
        EventTimer = TickTimer.CreateFromSeconds(Runner, balance.ghostEventWarningSeconds);
    }

    /// <summary>다음에 나올 캠프 번호. 한 바퀴(모든 캠프 한 번씩)를 섞어 두고 앞에서부터 꺼낸다. Host 전용.</summary>
    private int PickEventCamp(int order)
    {
        if (_eventQueue.Count == 0)
        {
            BuildEventQueue();
        }

        if (_eventQueue.Count == 0)
        {
            return -1;
        }

        int next = _eventQueue[0];
        _eventQueue.RemoveAt(0);
        return next;
    }

    /// <summary>
    /// 한 바퀴 순서를 만든다. 가운데 줄(x≈0) 캠프는 하나씩, 좌우 대칭 캠프는 짝으로 묶어 연달아 낸다
    /// (짝 안에서 서·동 중 먼저 나오는 쪽은 번갈아 바꾼다). 묶음 순서는 무작위.
    /// 좌우 짝은 점령지에서 거리가 같아(맵 대칭) 어느 쪽이 먼저 나와도 공정하다.
    /// </summary>
    private void BuildEventQueue()
    {
        List<NCGhostCamp> sorted = NCGhostCamp.Sorted();
        int count = sorted.Count;
        bool[] used = new bool[count];
        List<int[]> units = new List<int[]>();

        for (int i = 0; i < count; i++)
        {
            if (used[i])
            {
                continue;
            }

            used[i] = true;
            Vector3 p = sorted[i].transform.position;
            if (Mathf.Abs(p.x) < CenterLineTolerance)
            {
                units.Add(new[] { i });
                continue;
            }

            // 거울 위치(-x, z)에 가장 가까운 짝
            Vector3 mirror = new Vector3(-p.x, p.y, p.z);
            int pair = -1;
            float best = float.MaxValue;
            for (int j = 0; j < count; j++)
            {
                if (used[j])
                {
                    continue;
                }

                float d = NCMath.FlatDistance(sorted[j].transform.position, mirror);
                if (d < best)
                {
                    best = d;
                    pair = j;
                }
            }

            if (pair >= 0)
            {
                used[pair] = true;
                units.Add(new[] { i, pair });
            }
            else
            {
                units.Add(new[] { i });
            }
        }

        // 묶음 순서 섞기
        for (int i = units.Count - 1; i > 0; i--)
        {
            int k = Random.Range(0, i + 1);
            (units[i], units[k]) = (units[k], units[i]);
        }

        // 바퀴가 바뀔 때 방금 나온 방이 다시 첫 번째가 되지 않게
        if (units.Count > 1 && System.Array.IndexOf(units[0], EventCamp) >= 0)
        {
            int[] first = units[0];
            units.RemoveAt(0);
            units.Add(first);
        }

        foreach (int[] unit in units)
        {
            if (unit.Length == 1)
            {
                _eventQueue.Add(unit[0]);
                continue;
            }

            // unit[0]이 서쪽(x 순서). 먼저 나오는 쪽을 번갈아 바꾼다.
            bool westFirst = EventFirstSide == 0;
            _eventQueue.Add(westFirst ? unit[0] : unit[1]);
            _eventQueue.Add(westFirst ? unit[1] : unit[0]);
            EventFirstSide = 1 - EventFirstSide;
        }
    }

    // ───────── 통계 (Host 전용) ─────────

    public void ServerCountShot(int slot) => Shots.Set(slot, Shots[slot] + 1);
    public void ServerCountHit(int slot) => Hits.Set(slot, Hits[slot] + 1);
    public void ServerCountGhostClear(int slot) => GhostClears.Set(slot, GhostClears[slot] + 1);

    /// <summary>killerSlot이 -1이면 유령에게 죽은 것.</summary>
    public void ServerCountKill(int killerSlot, int victimSlot)
    {
        Deaths.Set(victimSlot, Deaths[victimSlot] + 1);

        if (killerSlot >= 0)
        {
            Kills.Set(killerSlot, Kills[killerSlot] + 1);
        }
    }

    public bool IsInZone(Vector3 position)
    {
        return startZone != null && NCMath.FlatDistance(position, startZone.position) <= NCBalance.Get.captureRadius;
    }

    private void Finish(int winner, NCEndCause cause)
    {
        FinalRemaining = RemainingSeconds;
        WinnerTeam = winner;
        Cause = cause;
        Phase = NCPhase.Result;
        PhaseTimer = TickTimer.None;

        if (NCBulletSystem.Instance != null)
        {
            NCBulletSystem.Instance.ServerClear();
        }

        NCGhost.ServerStopAll();

        foreach (NCPlayer player in NCPlayer.All)
        {
            player.ServerClearReward();
            player.Ready = false;
        }

        Debug.Log($"[NCSession] 결과: 승자 {winner} {cause} A {Dominance[0]:0.00} B {Dominance[1]:0.00}");
    }

    /// <summary>경기 시작·대기실 복귀의 공통 초기화.</summary>
    private void ResetMatch()
    {
        if (NCBulletSystem.Instance != null)
        {
            NCBulletSystem.Instance.ServerClear();
        }

        foreach (NCGhostCamp camp in NCGhostCamp.All)
        {
            camp.ServerReset();
        }

        NCGhost.ServerDespawnAll(Runner);

        foreach (NCPlayer player in NCPlayer.All)
        {
            player.Ready = false;
            player.ServerClearReward();
            player.Health.ServerResetFull();
            player.Gun.ServerResetAll();
            player.ServerMoveToSpawn();
        }

        EventPhase = NCEventPhase.None;
        EventCamp = -1;
        EventTimer = TickTimer.None;
        EventCount = 0;
        _eventQueue.Clear();

        for (int team = 0; team < 2; team++)
        {
            Dominance.Set(team, 0f);
        }

        if (NCZone.Instance != null)
        {
            NCZone.Instance.ServerReset();
        }

        for (int slot = 0; slot < MaxPlayerSlots; slot++)
        {
            Kills.Set(slot, 0);
            Deaths.Set(slot, 0);
            GhostClears.Set(slot, 0);
            Shots.Set(slot, 0);
            Hits.Set(slot, 0);
            ZoneSeconds.Set(slot, 0f);
        }

        Zone = NCZoneState.Empty;
        Cause = NCEndCause.None;
        WinnerTeam = -1;
        FinalRemaining = 0f;
        PhaseTimer = TickTimer.None;
        _startRequested = false;
    }

    public static Color ZoneColor(NCZoneState zone)
    {
        switch (zone)
        {
            case NCZoneState.TeamA: return NCStyle.P1;
            case NCZoneState.TeamB: return NCStyle.P2;
            case NCZoneState.Contested: return NCStyle.Danger;
            default: return NCStyle.Text;
        }
    }

    // 점령지 표시 연출(판정 아님). 원판·테두리는 카펫 위를 덮어서, 중립(흰색)일 땐 카펫이 흰 막처럼 보였다
    // → 중립이면 둘 다 숨기고(점령 범위는 카펫 자체로 보임) 점령·대치일 때만 색을 깐다(2026-12-07).
    private const float RingAlpha = 0.85f; // 2026-12-08: 빨간 카펫 위에서 0.3은 거의 안 보여 올렸다(원 색이 곧 구역 주인 표시)
    private const float GlowAlpha = 0.22f;

    // 2026-12-08: 원 색은 구역 주인 팀 색(빼앗기 → 쌓기). 대치 중이면 흰 테두리만(빨간 카펫 위에서 빨강은 안 보임), 주인 없이 아무도 없으면 숨김.
    public override void Render()
    {
        NCZone zone = NCZone.Instance;
        int owner = zone != null && zone.Object != null && zone.Object.IsValid ? zone.Owner : -1;
        int key = (int)Zone * 4 + owner + 1;
        if (_zoneRenderers == null || _shownZone == key)
        {
            return;
        }

        _shownZone = key;
        bool contested = Zone == NCZoneState.Contested;
        Color color = contested ? NCStyle.Text : (owner >= 0 ? NCStyle.TeamColor(owner) : ZoneColor(Zone));
        bool neutral = contested == false && owner < 0 && Zone == NCZoneState.Empty;

        foreach (Renderer r in _zoneRenderers)
        {
            bool ring = r.name == "Ring";
            color.a = neutral || (contested && ring == false) ? 0f : (ring ? RingAlpha : GlowAlpha);
            NCFx.SetColor(r, color);
        }
    }
}
