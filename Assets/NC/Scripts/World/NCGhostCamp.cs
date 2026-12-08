using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 중립 유령 캠프. 종류는 고정(fixedType)이거나, 짝 캠프(pairWith)가 있으면 빠른·탱커를 서로 다르게 무작위로 나눈다.
/// 마지막 유령을 처치한 생존자에게 종류별 보상을 주고 40초 뒤 다시 등장한다.
/// 부분 처치는 유지된다(죽은 개체는 전멸 전까지 다시 나오지 않음).
/// 씬 배치 NetworkObject — 영역·출현 지점은 씬에서 옮길 수 있다.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class NCGhostCamp : NetworkBehaviour
{
    public static readonly List<NCGhostCamp> All = new List<NCGhostCamp>();

    [SerializeField] private NetworkObject ghostPrefab;
    [Tooltip("활동 영역(트리거 박스). 벗어나면 복귀한다")]
    [SerializeField] private BoxCollider area;
    [SerializeField] private Transform[] spawnPoints;
    [Tooltip("짝 캠프가 없을 때 나오는 유령 종류")]
    [SerializeField] private NCGhostType fixedType = NCGhostType.Basic;
    [Tooltip("좌우 짝 캠프. 지정하면 둘이 빠른·탱커를 서로 다르게 나눈다(짝이 살아 있으면 반대 종류, 둘 다 비면 무작위)")]
    [SerializeField] private NCGhostCamp pairWith;
    [Tooltip("화면에 보이는 방 이름(예: 북서). 비우면 오브젝트 이름 \"Camp_북서\"에서 만든다")]
    [SerializeField] private string label;

    [Networked] public NCGhostType Type { get; set; }
    [Networked] public int AliveCount { get; set; }
    [Networked] private TickTimer RespawnTimer { get; set; }

    /// <summary>보상 지급 횟수와 받은 슬롯(HUD 알림용).</summary>
    [Networked] public int RewardCount { get; set; }
    [Networked] public int RewardSlot { get; set; }

    public bool IsActive => AliveCount > 0;
    public Bounds AreaBounds => area != null ? area.bounds : new Bounds(transform.position, Vector3.one * 4f);

    /// <summary>화면용 방 이름. Inspector의 label, 비어 있으면 오브젝트 이름 "Camp_북서" → "북서".</summary>
    public string Label => string.IsNullOrEmpty(label) == false ? label : name.StartsWith("Camp_") ? name.Substring(5) : name;

    /// <summary>유령 이벤트: 무리를 전멸시킨 횟수·팀·가로챘는지(빙의 알림용, 2026-12-08).</summary>
    [Networked] public int ClearCount { get; set; }
    [Networked] public int ClearTeam { get; set; }
    [Networked] public NetworkBool ClearStolen { get; set; }

    private bool _wiped;
    private int _lastHitSlot = -1;
    private bool _prepared; // 예고 때 종류를 정했는지(ServerPrepare)
    private readonly float[] _teamDamage = new float[2]; // Host: 이번 무리에 팀별로 준 피해(가로챔 판정)

    private static readonly List<NCGhostCamp> SortedCache = new List<NCGhostCamp>();

    /// <summary>
    /// x(서→동), 같으면 z 순서로 정렬한 캠프 목록. 씬 배치라 모든 PC에서 같은 순서 → 번호를 네트워크로 주고받는다.
    /// 캠프 셋이면 0 = 서쪽, 1 = 가운데, 2 = 동쪽.
    /// </summary>
    public static List<NCGhostCamp> Sorted()
    {
        SortedCache.Clear();
        SortedCache.AddRange(All);
        SortedCache.Sort((a, b) =>
        {
            Vector3 pa = a.transform.position;
            Vector3 pb = b.transform.position;
            int byX = pa.x.CompareTo(pb.x);
            return byX != 0 ? byX : pa.z.CompareTo(pb.z);
        });
        return SortedCache;
    }

    public static NCGhostCamp FindBySortedIndex(int index)
    {
        List<NCGhostCamp> sorted = Sorted();
        return index >= 0 && index < sorted.Count ? sorted[index] : null;
    }

    private void Awake()
    {
        All.Add(this);
    }

    private void OnDestroy()
    {
        All.Remove(this);
    }

    /// <summary>활동 영역(margin만큼 넓힌) 안인지.</summary>
    public bool Contains(Vector3 position, float margin = 0f)
    {
        Bounds b = AreaBounds;
        b.Expand(new Vector3(margin * 2f, 0f, margin * 2f));
        return b.Contains(new Vector3(position.x, b.center.y, position.z));
    }

    // ───────── Host 전용 ─────────

    public void ServerReset()
    {
        AliveCount = 0;
        RespawnTimer = TickTimer.None;
        _wiped = false;
        _lastHitSlot = -1;
        _teamDamage[0] = 0f;
        _teamDamage[1] = 0f;
    }

    /// <summary>유령 이벤트 예고: 나올 종류를 미리 정한다(예고 알림·미니맵에 보여 주기 위해). Host 전용.</summary>
    public void ServerPrepare()
    {
        Type = PickType();
        _prepared = true;
    }

    /// <summary>새 세대를 생성한다. 예고(ServerPrepare)로 정한 종류가 있으면 그대로 쓴다.</summary>
    public void ServerStart()
    {
        NCGhostType type = _prepared ? Type : PickType();
        _prepared = false;
        ServerReset();
        Type = type;
        int count = NCBalance.Get.GetGhost(type).count;
        NetworkObject prefab = ghostPrefab != null ? ghostPrefab : Resources.Load<NetworkObject>("NC_Ghost");

        for (int i = 0; i < count; i++)
        {
            Vector3 home = PickPosition(i);
            NetworkObject spawned = Runner.Spawn(prefab, home, Quaternion.identity, null, (runner, obj) =>
            {
                NCGhost ghost = obj.GetComponent<NCGhost>();
                ghost.Type = type;
                ghost.Team = -1; // 중립
                ghost.ServerInit(this, home);
            });

            if (spawned != null)
            {
                AliveCount++;
            }
        }

        Debug.Log($"[NCGhostCamp] {type} {AliveCount}마리 등장");
    }

    /// <summary>이 무리에 들어간 피해를 팀별로 모은다(가로챔 판정). Host 전용.</summary>
    public void ServerNotifyDamage(int attackerSlot, float dealt)
    {
        if (attackerSlot >= 0 && dealt > 0f)
        {
            _teamDamage[NCPlayer.TeamOf(attackerSlot)] += dealt;
        }
    }

    /// <summary>
    /// 유령 한 마리 처치. 무리의 마지막 한 마리면 처치한 사람에게 유령 소탕 1(다음 무리에 밀려 사라진 경우는 세지 않음).
    /// 유령 이벤트에서는 전멸시킨(막타) 팀이 빙의 유령을 얻는다. 그 팀이 준 피해가 stealDamageShare보다 적으면 "가로챔". Host 전용.
    /// </summary>
    public void ServerNotifyDeath(int attackerSlot, Vector3 position)
    {
        AliveCount = Mathf.Max(0, AliveCount - 1);
        _lastHitSlot = attackerSlot;

        if (AliveCount > 0 || attackerSlot < 0 || attackerSlot >= NCSession.MaxPlayerSlots)
        {
            return;
        }

        if (NCSession.Instance != null)
        {
            NCSession.Instance.ServerCountGhostClear(attackerSlot);
        }

        if (NCBalance.Get.ghostEventMode == false)
        {
            return;
        }

        int team = NCPlayer.TeamOf(attackerSlot);
        float total = _teamDamage[0] + _teamDamage[1];
        ClearStolen = total > 0f && _teamDamage[team] / total < NCBalance.Get.stealDamageShare;
        ClearTeam = team;
        ClearCount++;
        ServerSpawnPossessed(team, position);
    }

    /// <summary>
    /// 빙의 유령을 낸다(이 무리 종류의 모습, 수치는 possess*). 그 팀에 이미 있으면 바꾼다(팀마다 하나). Host 전용.
    /// </summary>
    private void ServerSpawnPossessed(int team, Vector3 position)
    {
        for (int i = NCGhost.All.Count - 1; i >= 0; i--)
        {
            NCGhost old = NCGhost.All[i];
            if (old != null && old.IsPossessed && old.Team == team && old.Object != null && old.Object.IsValid)
            {
                Runner.Despawn(old.Object);
            }
        }

        if (NavMesh.SamplePosition(position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
        {
            position = hit.position;
        }

        NCGhostType type = Type;
        NetworkObject prefab = ghostPrefab != null ? ghostPrefab : Resources.Load<NetworkObject>("NC_Ghost");
        Runner.Spawn(prefab, position, Quaternion.identity, null, (runner, obj) =>
        {
            NCGhost ghost = obj.GetComponent<NCGhost>();
            ghost.Type = type;
            ghost.Team = team;
            ghost.ServerInit(null, position);
        });

        Debug.Log($"[NCGhostCamp] {team + 1}팀 빙의 유령({type}) 등장");
    }

    /// <summary>이 캠프의 남은 유령을 모두 없앤다(다음 이벤트가 시작될 때). Host 전용.</summary>
    public void ServerClear()
    {
        for (int i = NCGhost.All.Count - 1; i >= 0; i--)
        {
            NCGhost ghost = NCGhost.All[i];
            if (ghost != null && ghost.Camp == this && ghost.Object != null && ghost.Object.IsValid)
            {
                Runner.Despawn(ghost.Object);
            }
        }

        ServerReset();
    }

    public void ServerTick()
    {
        if (AliveCount > 0)
        {
            return;
        }

        // 유령 이벤트: 재등장·막타 보상 없음(등장은 NCSession이 정한다).
        if (NCBalance.Get.ghostEventMode)
        {
            return;
        }

        if (_wiped == false)
        {
            _wiped = true;
            RespawnTimer = TickTimer.CreateFromSeconds(Runner, NCBalance.Get.campRespawnSeconds);

            NCPlayer killer = NCPlayer.FindBySlot(_lastHitSlot);
            if (killer != null && killer.Health.IsDown == false)
            {
                killer.Health.ServerEndProtection();
                killer.ServerGrantReward(Type);
                RewardSlot = killer.Slot;
                RewardCount++;
            }

            return;
        }

        if (RespawnTimer.Expired(Runner))
        {
            ServerStart();
        }
    }

    private NCGhostType PickType()
    {
        if (pairWith == null)
        {
            return fixedType;
        }

        if (pairWith.IsActive)
        {
            return pairWith.Type == NCGhostType.Fast ? NCGhostType.Tank : NCGhostType.Fast;
        }

        return Random.Range(0, 2) == 0 ? NCGhostType.Fast : NCGhostType.Tank;
    }

    private Vector3 PickPosition(int index)
    {
        Vector3 origin = spawnPoints != null && spawnPoints.Length > 0
            ? spawnPoints[index % spawnPoints.Length].position
            : AreaBounds.center;

        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector2 jitter = Random.insideUnitCircle * 1.5f;
            Vector3 raw = new Vector3(origin.x + jitter.x, 0.1f, origin.z + jitter.y);

            if (NavMesh.SamplePosition(raw, out NavMeshHit hit, 1.5f, NavMesh.AllAreas) && Contains(hit.position))
            {
                return hit.position;
            }
        }

        return origin;
    }
}
