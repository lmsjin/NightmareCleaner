using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.AI;

public enum NCGhostType
{
    Basic,
    Fast,
    Tank,
}

public enum NCGhostState
{
    Idle,
    Chase,
    Attack,
    Return,
}

/// <summary>
/// 중립 유령 FSM: 대기 → 추적 → 공격(준비) → 복귀. 판단은 Host만(NCSession이 순서대로 호출).
/// 맞으면 쏜 플레이어를 추적한다. 추적 중에는 활동 영역 밖 `ghostChaseMargin`까지 따라가고, 목표를 놓치면
/// `ghostLostSeconds` 동안 그 자리에서 다시 찾은 뒤 복귀한다. 공격 판정 뒤에는 `recovery` 동안 멈춘다.
/// 복귀 중에는 공격하지 않지만 맞을 수 있고, 체력이 서서히 차며 도착하면 가득 찬다.
/// 위치는 NetworkTransform이 복제한다.
/// </summary>
public class NCGhost : NetworkBehaviour
{
    public static readonly List<NCGhost> All = new List<NCGhost>();

    private const float ReturnTimeout = 8f;

    [SerializeField] private Renderer bodyRenderer;

    [Networked] public NCGhostType Type { get; set; }
    [Networked] public NCGhostState State { get; set; }
    [Networked] public float Hp { get; set; }
    [Networked] private TickTimer TelegraphTimer { get; set; }
    [Networked] private TickTimer RecoverTimer { get; set; } // 공격 판정 뒤 멈춰 있는 시간
    [Networked] private TickTimer ReturnTimer { get; set; }
    [Networked] private TickTimer LostTimer { get; set; } // 목표를 놓친 뒤 다시 찾는 시간

    // Host 전용
    private NavMeshAgent _agent;
    private NCGhostCamp _camp;
    private Vector3 _home;
    private NCPlayer _target;
    private float _lowestHp; // 지금까지 내려간 최저 체력. 이보다 더 깎일 때만 지배율을 준다(회복 뒤 다시 깎아 점수 뽑기 방지)

    /// <summary>이 유령이 속한 캠프(Host에서만 설정).</summary>
    public NCGhostCamp Camp => _camp;

    // 연출
    private Color _shownColor = new Color(-1f, -1f, -1f, -1f);
    private float _seenHp;
    private float _flashTimer;
    private Vector3 _bodyScale = Vector3.one;

    public float HpRatio => Mathf.Clamp01(Hp / Stats.hp);

    /// <summary>체력바를 띄울 높이(발에서부터, 몸의 흔들림은 무시).</summary>
    public float TopHeight => 0.9f * Mathf.Max(1f, Stats.bodyScale) + 0.9f * Stats.bodyScale + 0.35f;

    private NCBalance.GhostStats Stats => NCBalance.Get.GetGhost(Type);

    public void ServerInit(NCGhostCamp camp, Vector3 home)
    {
        _camp = camp;
        _home = home;
    }

    public static void ServerTickAll()
    {
        foreach (NCGhost ghost in All)
        {
            ghost.ServerTick();
        }
    }

    public static void ServerStopAll()
    {
        foreach (NCGhost ghost in All)
        {
            ghost.Stop();
            ghost.State = NCGhostState.Idle;
            ghost._target = null;
        }
    }

    public static void ServerDespawnAll(NetworkRunner runner)
    {
        foreach (NCGhost ghost in All.ToArray())
        {
            if (ghost.Object != null && ghost.Object.IsValid)
            {
                runner.Despawn(ghost.Object);
            }
        }
    }

    public override void Spawned()
    {
        All.Add(this);

        if (bodyRenderer != null)
        {
            _bodyScale = bodyRenderer.transform.localScale * Stats.bodyScale;
            bodyRenderer.transform.localScale = _bodyScale;
        }

        if (Object.HasStateAuthority)
        {
            Hp = Stats.hp;
            _lowestHp = Hp;
            SetupAgent();
        }

        _seenHp = Hp;
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        All.Remove(this);
        NCFx.GhostPop(transform.position + Vector3.up * 0.9f, hasState ? BodyColor() : NCStyle.GhostBasic);
    }

    private void SetupAgent()
    {
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas) == false)
        {
            Debug.LogWarning($"[NCGhost] {transform.position} 근처에 NavMesh가 없습니다.");
            return;
        }

        _agent = gameObject.AddComponent<NavMeshAgent>();
        _agent.Warp(hit.position);
        _agent.speed = Stats.speed;
        _agent.radius = 0.35f;
        _agent.height = 1.6f;
        _agent.updateRotation = false;

        // 길만 찾게 하고 이동은 Tick에서 직접 한다. 에이전트가 프레임마다 옮긴 위치는
        // NetworkTransform이 Tick 시작에 되돌려, 호스트 FPS에 따라 속도가 달라진다.
        _agent.updatePosition = false;
    }

    // ───────── Host AI ─────────

    private void ServerTick()
    {
        NCBalance balance = NCBalance.Get;

        if (State == NCGhostState.Return)
        {
            TickReturn();
            return;
        }

        if (_camp != null && _camp.Contains(transform.position, balance.ghostChaseMargin) == false)
        {
            BeginReturn();
            return;
        }

        if (State == NCGhostState.Attack)
        {
            Stop();

            if (TelegraphTimer.Expired(Runner))
            {
                State = NCGhostState.Chase;
                ResolveAttack(balance);
                RecoverTimer = TickTimer.CreateFromSeconds(Runner, Stats.recovery);
            }

            return;
        }

        // 공격 후 멈춤: 쫓지도 공격하지도 않는다.
        if (RecoverTimer.IsRunning && RecoverTimer.Expired(Runner) == false)
        {
            Stop();
            return;
        }

        if (IsTargetValid(_target) == false)
        {
            _target = FindTarget(balance);
        }

        if (_target == null)
        {
            if (State == NCGhostState.Chase)
            {
                // 바로 돌아가지 않고 잠시 그 자리에서 다시 찾는다.
                Stop();
                if (LostTimer.IsRunning == false)
                {
                    LostTimer = TickTimer.CreateFromSeconds(Runner, balance.ghostLostSeconds);
                }
                else if (LostTimer.Expired(Runner))
                {
                    BeginReturn();
                }
            }

            return;
        }

        LostTimer = TickTimer.None;

        State = NCGhostState.Chase;
        Vector3 to = NCMath.Flat(_target.transform.position - transform.position);

        if (to.magnitude > balance.ghostAttackRange)
        {
            MoveTo(_target.transform.position, balance.ghostAttackRange * 0.7f);
            return;
        }

        Stop();
        Face(to);

        State = NCGhostState.Attack;
        TelegraphTimer = TickTimer.CreateFromSeconds(Runner, Stats.telegraph);
    }

    private void ResolveAttack(NCBalance balance)
    {
        if (_target == null || _target.Health.IsDown || NCBulletSystem.Instance == null)
        {
            return;
        }

        Vector3 position = _target.transform.position;
        if (NCMath.FlatDistance(position, transform.position) <= balance.ghostAttackRange
            && NCBulletSystem.HasSight(transform.position, position))
        {
            NCBulletSystem.Instance.ServerQueueGhostAttack(_target.Health, Stats.damage, transform.position);
        }
    }

    /// <summary>쫓고 있는 목표는 영역 밖 여유(ghostChaseMargin)까지, 새 목표는 영역 안에서만 인정한다.</summary>
    private bool IsTargetValid(NCPlayer player)
    {
        if (player == null || player.Object == null || player.Object.IsValid == false || player.Health.IsDown)
        {
            return false;
        }

        float margin = player == _target ? NCBalance.Get.ghostChaseMargin : 0f;
        return _camp == null || _camp.Contains(player.transform.position, margin);
    }

    /// <summary>감지 거리·활동 영역·시야를 만족하는 가장 가까운 생존자(같으면 1P 우선). 보호 중이면 제외.</summary>
    private NCPlayer FindTarget(NCBalance balance)
    {
        NCPlayer best = null;
        float bestDistance = balance.ghostDetectRange;

        for (int slot = 0; slot < 2; slot++)
        {
            NCPlayer player = NCPlayer.FindBySlot(slot);
            if (IsTargetValid(player) == false || player.Health.IsProtected)
            {
                continue;
            }

            float distance = NCMath.FlatDistance(player.transform.position, transform.position);
            bool closer = best == null ? distance <= bestDistance : distance < bestDistance;
            if (closer && NCBulletSystem.HasSight(transform.position, player.transform.position))
            {
                best = player;
                bestDistance = distance;
            }
        }

        return best;
    }

    private void BeginReturn()
    {
        _target = null;
        LostTimer = TickTimer.None;
        State = NCGhostState.Return;
        ReturnTimer = TickTimer.CreateFromSeconds(Runner, ReturnTimeout);
    }

    private void TickReturn()
    {
        MoveTo(_home, 0.1f);
        Hp = Mathf.Min(Stats.hp, Hp + Stats.hp * NCBalance.Get.ghostReturnHealPerSecond * Runner.DeltaTime);
        bool arrived = NCMath.FlatDistance(transform.position, _home) <= 0.5f;

        // 길이 막혀 돌아가지 못하면 원위치로 옮긴다.
        if (arrived == false && ReturnTimer.Expired(Runner))
        {
            if (_agent != null)
            {
                _agent.Warp(_home);
                transform.position = _home;
            }

            arrived = true;
        }

        if (arrived)
        {
            Stop();
            Hp = Stats.hp;
            State = NCGhostState.Idle;
        }
    }

    /// <summary>탄환 피해(복귀 중에도 맞는다). 사망은 캠프에 한 번만 통보한다. 실제로 들어간 피해량을 돌려준다. Host 전용.</summary>
    public float ServerTakeDamage(float amount, int attackerSlot)
    {
        if (Object == null || Object.IsValid == false || Hp <= 0f)
        {
            return 0f;
        }

        float dealt = Mathf.Min(Hp, amount);
        Hp -= amount;

        // 유령 이벤트 점수: 최저 체력보다 더 내려간 부분만(복귀 회복분은 다시 점수가 되지 않음)
        float after = Mathf.Max(0f, Hp);
        if (after < _lowestHp)
        {
            float scored = _lowestHp - after;
            _lowestHp = after;

            if (_camp != null)
            {
                _camp.ServerAward(attackerSlot, scored);
            }
        }

        if (Hp <= 0f)
        {
            if (_camp != null)
            {
                _camp.ServerNotifyDeath(attackerSlot);
            }

            // 개별 처치 회복: 막타를 친 생존 플레이어(자연 회복 대기는 그대로)
            NCPlayer killer = NCPlayer.FindBySlot(attackerSlot);
            if (killer != null && killer.Health.IsDown == false)
            {
                killer.Health.ServerHeal(Stats.killHeal);
            }

            Runner.Despawn(Object);
            return dealt;
        }

        Provoke(attackerSlot);
        return dealt;
    }

    /// <summary>쏜 플레이어를 목표로 삼는다. 이미 유효한 다른 목표가 있으면 바꾸지 않는다.</summary>
    private void Provoke(int attackerSlot)
    {
        NCPlayer attacker = NCPlayer.FindBySlot(attackerSlot);
        if (attacker == null || attacker.Health.IsDown || (attacker != _target && IsTargetValid(_target)))
        {
            return;
        }

        // 복귀 중에는 쏜 사람이 추적 범위 안에 있을 때만 돌아선다(멀리서 쏘면 회복하며 계속 돌아간다).
        if (State == NCGhostState.Return)
        {
            if (_camp != null && _camp.Contains(attacker.transform.position, NCBalance.Get.ghostChaseMargin) == false)
            {
                return;
            }

            State = NCGhostState.Chase;
        }

        _target = attacker;
        LostTimer = TickTimer.None;
    }

    private void MoveTo(Vector3 destination, float stopping)
    {
        if (_agent == null || _agent.isOnNavMesh == false)
        {
            return;
        }

        Vector3 position = transform.position;
        _agent.nextPosition = position;
        _agent.velocity = Vector3.zero;
        _agent.SetDestination(destination);

        if (_agent.hasPath == false || NCMath.FlatDistance(position, destination) <= stopping)
        {
            Face(destination - position);
            return;
        }

        Vector3 to = NCMath.Flat(_agent.steeringTarget - position);
        Vector3 next = position + Vector3.ClampMagnitude(to, Stats.speed * Runner.DeltaTime);

        // 걸을 수 있는 곳을 벗어나지 않게 가장 가까운 NavMesh 위로 붙인다(모서리에서는 미끄러진다).
        if (NavMesh.SamplePosition(next, out NavMeshHit hit, 0.5f, NavMesh.AllAreas))
        {
            next = hit.position;
        }

        transform.position = next;
        _agent.nextPosition = next;
        Face(to);
    }

    private void Stop()
    {
        if (_agent != null && _agent.isOnNavMesh)
        {
            _agent.nextPosition = transform.position;
            _agent.velocity = Vector3.zero;
            if (_agent.hasPath)
            {
                _agent.ResetPath();
            }
        }
    }

    private void Face(Vector3 direction)
    {
        direction = NCMath.Flat(direction);
        if (direction.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }
    }

    // ───────── 연출 ─────────

    public Color BodyColor()
    {
        switch (Type)
        {
            case NCGhostType.Fast: return NCStyle.GhostFast;
            case NCGhostType.Tank: return NCStyle.GhostTank;
            default: return NCStyle.GhostBasic;
        }
    }

    public override void Render()
    {
        if (Hp < _seenHp)
        {
            _flashTimer = 0.1f;
        }

        _seenHp = Hp;
        _flashTimer -= Time.deltaTime;

        Color color = BodyColor();
        float pulse = 1f;

        if (State == NCGhostState.Attack)
        {
            float t = Mathf.PingPong(Time.time * 8f, 1f);
            color = Color.Lerp(NCStyle.GhostTelegraph, Color.white, t * 0.25f);
            pulse = 1f + 0.12f * t;
        }
        else if (State == NCGhostState.Return)
        {
            color = Color.Lerp(color, NCStyle.Success, 0.35f); // 복귀 중(회복)
        }

        if (_flashTimer > 0f)
        {
            color = Color.white;
        }

        if (bodyRenderer == null)
        {
            return;
        }

        if (color != _shownColor)
        {
            _shownColor = color;
            bodyRenderer.material.color = color;
        }

        Transform body = bodyRenderer.transform;
        float height = 0.9f * Mathf.Max(1f, Stats.bodyScale);
        body.localPosition = new Vector3(0f, height + Mathf.Sin(Time.time * 3f + GetInstanceID()) * 0.08f, 0f);
        body.localScale = _bodyScale * pulse;
    }
}
