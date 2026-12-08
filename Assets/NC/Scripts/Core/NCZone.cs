using Fusion;
using UnityEngine;

/// <summary>
/// 중앙 점령지의 주인·빼앗기 진행도·연장전(2026-12-08 재설계). 씬 Session 오브젝트에 NCSession과 함께 붙는다.
///  - 주인이 없을 때 한 팀만 서 있으면 zoneNeutralCaptureSeconds 뒤 그 팀 구역이 된다.
///  - 상대 팀 구역은 한 팀만 zoneCaptureSeconds 동안 서 있어야 빼앗는다. 다른 팀이 진행해 둔 것이 있으면 먼저 깎는다.
///  - 지배율은 구역 주인 팀만 오른다. 주인은 구역을 비워도(유령 사냥을 갈 수 있다), 대치 중에도 오르고, 상대만 구역에 있어 빼앗기 게이지가 차는 동안만 멈춘다.
///  - 연장전: 시간이 끝났을 때 지고 있는 팀이 구역 안에 있으면(같으면 늘) 계속된다. 비운 채 overtimeGraceSeconds가 지나면 끝.
/// 판정은 Host만(NCSession.TickMatch ③~⑤가 부른다), 화면은 [Networked] 값을 읽는다.
/// </summary>
[RequireComponent(typeof(NCSession))]
public class NCZone : NetworkBehaviour
{
    public static NCZone Instance { get; private set; }

    /// <summary>구역 주인 팀(0·1), 없으면 -1.</summary>
    [Networked] public int Owner { get; set; }
    /// <summary>빼앗는 중인 팀, 없으면 -1.</summary>
    [Networked] public int CaptureTeam { get; set; }
    /// <summary>빼앗기 진행도 0~1.</summary>
    [Networked] public float Capture { get; set; }
    /// <summary>주인이 바뀐 횟수(화면 알림용).</summary>
    [Networked] public int FlipCount { get; set; }

    [Networked] public NetworkBool Overtime { get; set; }
    [Networked] private float OvertimeGrace { get; set; }
    [Networked] private float OvertimeElapsed { get; set; }

    /// <summary>연장전이 끝나기까지 남은 유예(0~1, 화면 표시용).</summary>
    public float OvertimeGraceRatio => Overtime ? Mathf.Clamp01(OvertimeGrace / Mathf.Max(0.01f, NCBalance.Get.overtimeGraceSeconds)) : 0f;

    public override void Spawned()
    {
        Instance = this;
        if (Object.HasStateAuthority)
        {
            ServerReset();
        }
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void ServerReset()
    {
        Owner = -1;
        CaptureTeam = -1;
        Capture = 0f;
        Overtime = false;
        OvertimeGrace = 0f;
        OvertimeElapsed = 0f;
    }

    /// <summary>
    /// 구역 인원(a = 1팀이 있음, b = 2팀이 있음)으로 주인·진행도를 갱신하고, 이번 Tick 지배율이 오를 팀을 돌려준다(없으면 -1).
    /// </summary>
    public int ServerTick(bool a, bool b, float dt)
    {
        NCBalance balance = NCBalance.Get;
        bool contested = a && b;

        if (a != b)
        {
            int team = a ? 0 : 1;
            if (Owner == team)
            {
                Decay(balance, dt);
            }
            else if (CaptureTeam >= 0 && CaptureTeam != team && Capture > 0f)
            {
                // 다른 팀이 진행해 둔 만큼 먼저 깎는다(빼앗기와 같은 속도).
                Capture = Mathf.Max(0f, Capture - dt / CaptureSeconds(balance));
                if (Capture <= 0f)
                {
                    CaptureTeam = -1;
                }
            }
            else
            {
                CaptureTeam = team;
                Capture += dt / CaptureSeconds(balance);
                if (Capture >= 1f)
                {
                    Owner = team;
                    Capture = 0f;
                    CaptureTeam = -1;
                    FlipCount++;
                }
            }
        }
        else if (contested == false)
        {
            Decay(balance, dt);
        }

        // 2026-12-08 사용자 요청: 대치 중에도 주인 점수는 오르고, 상대만 구역에 있어 게이지가 차는 동안만 멈춘다.
        bool enemyAlone = a != b && Owner >= 0 && (a ? 0 : 1) != Owner;
        return enemyAlone ? -1 : Owner;
    }

    private float CaptureSeconds(NCBalance balance) => Mathf.Max(0.1f, Owner < 0 ? balance.zoneNeutralCaptureSeconds : balance.zoneCaptureSeconds);

    private void Decay(NCBalance balance, float dt)
    {
        if (Capture <= 0f)
        {
            return;
        }

        Capture = Mathf.Max(0f, Capture - balance.zoneCaptureDecayPerSecond * dt);
        if (Capture <= 0f)
        {
            CaptureTeam = -1;
        }
    }

    /// <summary>
    /// 시간이 끝난 뒤 매 Tick 부른다. 경기를 계속하면 true(연장전), 끝내야 하면 false.
    /// leader: 앞선 팀(같으면 -1). a·b: 구역 인원.
    /// </summary>
    public bool ServerOvertime(int leader, bool a, bool b, float dt)
    {
        NCBalance balance = NCBalance.Get;
        bool trailingPresent = leader < 0 || (leader == 0 ? b : a);

        if (Overtime == false)
        {
            if (trailingPresent == false)
            {
                return false;
            }

            Overtime = true;
            OvertimeElapsed = 0f;
            OvertimeGrace = balance.overtimeGraceSeconds;
            return true;
        }

        OvertimeElapsed += dt;
        if (OvertimeElapsed >= balance.overtimeMaxSeconds)
        {
            return false;
        }

        OvertimeGrace = trailingPresent ? balance.overtimeGraceSeconds : OvertimeGrace - dt;
        return OvertimeGrace > 0f;
    }
}
