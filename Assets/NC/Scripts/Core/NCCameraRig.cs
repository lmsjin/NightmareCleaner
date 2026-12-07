using UnityEngine;

/// <summary>
/// 쿼터뷰 카메라. 내 캐릭터를 따라간다(로컬 연출, 네트워크와 무관). Main Camera에 붙인다.
/// 내가 쓰러져 있는 동안에는 spectateDelaySeconds 뒤부터 상대를 따라가고(관전), 부활하면 돌아온다.
///
/// 스무딩을 넣지 않고 "보간된 캐릭터 위치 + 고정 오프셋"에 바로 붙인다.
/// Fusion은 Tick(60Hz)마다 위치를 확정하고 화면에서는 보간해 보여주는데, 카메라에 한 번 더 스무딩을 걸면
/// 프레임과 Tick이 어긋날 때 카메라가 한 박자씩 밀려 "툭" 끊겨 보이기 때문이다.
///
/// 아래쪽 살짝 이동(lean): 비스듬히 내려다보는 시점이라 화면 위(북)는 멀리, 아래(남)는 가깝게만 보인다.
/// 평소엔 원래 위치에 있다가, 내 캐릭터보다 아래쪽을 조준하면 그 거리에 비례해 카메라를 남쪽으로 옮긴다(위·옆 조준이면 원위치).
/// 상대 위치를 보지 않으므로 숨은 상대가 카메라 움직임으로 드러나지 않는다.
/// 경기 중(카운트다운 제외)이고 메뉴가 닫혀 있을 때만 움직인다(대기실·결과 화면에선 마우스를 따라가지 않음).
/// 따라가는 위치는 그대로 바로 붙이고 이동량만 부드럽게 바꾸므로 위 "툭" 문제는 생기지 않는다.
/// (2026-12-07: "보이는 아래쪽 상대가 화면에 들어올 만큼" 방식도 시험했으나, 상대가 거리 경계를 넘나들 때
///  카메라가 원위치↔이동을 왕복해 어색해서 조준 방식으로 결정)
/// </summary>
public class NCCameraRig : MonoBehaviour
{
    private static NCCameraRig _instance;
    private static Transform _pendingTarget;

    [SerializeField] private Vector3 offset = new Vector3(0f, 13f, -8.5f);
    [Tooltip("카메라가 바라보는 지점의 높이(캐릭터 발 기준)")]
    [SerializeField] private float lookHeight = 0.8f;

    [Header("아래쪽 살짝 이동")]
    [Tooltip("끄면 카메라가 늘 원래 위치(예전과 같음)")]
    [SerializeField] private bool leanToAim = true;
    [Tooltip("최대 이동량 배율. 1이면 위·아래 시야가 같아지는 만큼(카메라 각도·FOV에서 자동 계산). " +
             "크게 하면 캐릭터가 화면 위쪽으로 올라가 머리 위 표시가 유령 배너에 가린다")]
    [SerializeField] private float leanMaxScale = 0.65f;
    [Tooltip("이동량이 바뀌는 데 걸리는 시간(초)")]
    [SerializeField] private float leanSmoothSeconds = 0.25f;
    [Tooltip("캐릭터보다 이만큼(m) 아래를 조준하면 최대로 이동(그보다 가까우면 비례)")]
    [SerializeField] private float leanAimFullMeters = 6f;

    private Transform _target;
    private Camera _camera;
    private float _lean;          // 지금 이동량(m, 남쪽)
    private float _leanVelocity;  // SmoothDamp용

    public static void SetTarget(Transform target)
    {
        _pendingTarget = target;

        if (_instance != null)
        {
            _instance._target = target;
            _instance.Follow();
        }
    }

    private void Awake()
    {
        _instance = this;
        _target = _pendingTarget;
        _camera = GetComponent<Camera>();
        NCWallFade.Clear(); // 씬을 다시 불렀으면 이전 반투명 상태를 버린다
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void LateUpdate()
    {
        Follow();

        // 카메라와 캐릭터 사이를 가리는 벽·가구를 반투명하게(내 화면만)
        NCWallFade.Tick(transform, _followed);
    }

    private Transform _followed; // 지금 카메라가 따라가는 캐릭터(관전 중이면 상대)

    /// <summary>지금 상대를 관전 중인지(HUD 안내용).</summary>
    public static bool IsSpectating { get; private set; }

    /// <summary>지금 카메라가 따라가는 캐릭터(관전 중이면 상대, 없으면 null). 화면 표시 거리 계산용.</summary>
    public static Transform Followed => _instance != null ? _instance._followed : null;

    /// <summary>지금 아래쪽 이동량(m). 시험·확인용.</summary>
    public static float Lean => _instance != null ? _instance._lean : 0f;

    private void Follow()
    {
        if (_target == null)
        {
            IsSpectating = false;
            _followed = null;
            return;
        }

        NCPlayer opponent = SpectateTarget();
        IsSpectating = opponent != null;
        Transform follow = IsSpectating ? opponent.transform : _target;
        _followed = follow;

        Vector3 back = new Vector3(offset.x, 0f, offset.z).normalized; // 캐릭터 → 카메라 수평 방향(=화면 아래쪽)
        float goal = IsSpectating ? 0f : LeanGoal(follow.position, back);
        _lean = Mathf.SmoothDamp(_lean, goal, ref _leanVelocity, Mathf.Max(0.01f, leanSmoothSeconds));

        // 각도는 오프셋으로 정해지는 고정값이라 위치만 옮긴다(회전 흔들림 없음).
        transform.position = follow.position + offset + back * _lean;
        transform.rotation = Quaternion.LookRotation(Vector3.up * lookHeight - offset, Vector3.up);
    }

    /// <summary>
    /// 목표 이동량(m, 0 ~ 최대): 조준점(조준점·조준선과 같은 값)이 내 캐릭터보다 아래쪽인 거리에 비례.
    /// leanAimFullMeters 이상 아래면 최대, 위·옆 조준이면 0. 마우스를 움직인 만큼 연속으로 바뀐다.
    /// </summary>
    private float LeanGoal(Vector3 me, Vector3 back)
    {
        NCLauncher launcher = NCLauncher.Instance;
        if (leanToAim == false || launcher == null || back.sqrMagnitude < 0.0001f)
        {
            return 0f;
        }

        // 경기 중(카운트다운 제외)이고 메뉴·팝업이 닫혀 있을 때만. 대기실·결과 화면에서 마우스를 움직여도 카메라는 그대로.
        NCSession session = NCSession.Instance;
        if (session == null || session.Object == null || session.Object.IsValid == false || session.IsPlaying == false
            || NCUi.InputBlocked)
        {
            return 0f;
        }

        float max = MaxLean() * leanMaxScale;
        if (max <= 0f)
        {
            return 0f;
        }

        float below = Vector3.Dot(NCMath.Flat(launcher.ReadAimPoint() - me), back); // 조준점이 얼마나 아래쪽인지
        return Mathf.Clamp01(below / Mathf.Max(0.1f, leanAimFullMeters)) * max;
    }

    /// <summary>이동이 없을 때 캐릭터 발 높이 바닥에서 화면 아래 끝까지 보이는 거리(m).</summary>
    private float SouthView()
    {
        if (_camera == null || offset.y <= 0f)
        {
            return 0f;
        }

        float cameraBack = new Vector2(offset.x, offset.z).magnitude;
        return cameraBack - GroundDistance(offset.y, Pitch() + _camera.fieldOfView * 0.5f);
    }

    /// <summary>
    /// 최대 이동량: 캐릭터 기준 화면 위 끝·아래 끝까지 보이는 바닥 거리가 같아지는 양.
    /// 카메라 각도(offset)·FOV에서 계산하므로 값을 바꿔도 자동으로 맞는다.
    /// </summary>
    private float MaxLean()
    {
        if (_camera == null || offset.y <= 0f)
        {
            return 0f;
        }

        float half = _camera.fieldOfView * 0.5f;
        float pitch = Pitch();
        float far = GroundDistance(offset.y, pitch - half);    // 화면 위 끝(먼 쪽)
        if (float.IsInfinity(far))
        {
            return 0f;
        }

        float cameraBack = new Vector2(offset.x, offset.z).magnitude;
        float north = far - cameraBack;
        return Mathf.Max(0f, (north - SouthView()) * 0.5f);
    }

    /// <summary>카메라가 수평 아래로 내려다보는 각(도).</summary>
    private float Pitch()
    {
        Vector3 look = Vector3.up * lookHeight - offset;
        return Mathf.Atan2(-look.y, new Vector2(look.x, look.z).magnitude) * Mathf.Rad2Deg;
    }

    /// <summary>
    /// 높이 height에서 수평 아래로 angle(도)만큼 내려가는 광선이 바닥에 닿는 수평 거리(카메라가 보는 방향 기준).
    /// 수평 이상이면 무한대, 90°를 넘으면(카메라 뒤쪽 바닥) 음수.
    /// </summary>
    private static float GroundDistance(float height, float angle)
    {
        return angle <= 0.01f ? float.PositiveInfinity : height / Mathf.Tan(angle * Mathf.Deg2Rad);
    }

    /// <summary>내가 쓰러진 지 지연 시간이 지났으면 따라갈 상대. 아니면 null.</summary>
    private static NCPlayer SpectateTarget()
    {
        NCPlayer me = NCPlayer.Local;
        if (me == null || me.Object == null || me.Object.IsValid == false || me.Health.IsDown == false)
        {
            return null;
        }

        NCBalance balance = NCBalance.Get;
        if (me.Health.RespawnRemaining > balance.respawnSeconds - balance.spectateDelaySeconds)
        {
            return null;
        }

        // 살아 있는 아군을 먼저, 없으면 상대(1:1이면 상대뿐).
        NCPlayer fallback = null;
        foreach (NCPlayer player in NCPlayer.All)
        {
            if (player == me || player.Object == null || player.Object.IsValid == false)
            {
                continue;
            }

            if (player.IsAllyOf(me) && player.Health.IsDown == false)
            {
                return player;
            }

            if (player.IsAllyOf(me) == false && fallback == null)
            {
                fallback = player;
            }
        }

        return fallback;
    }
}
