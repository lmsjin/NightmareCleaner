using Fusion;
using UnityEngine;

/// <summary>
/// 플레이어 외형 연출(모든 화면): 캐릭터 애니메이션과 몸 색. 게임 상태는 바꾸지 않고 [Networked] 값만 읽는다.
///
/// 애니메이션 우선순위: 쓰러짐(down → downwait) → 일어남(restart, 부활 직후 서 있을 때) → 재장전(reload) →
/// 사격(shot, 과충전 포함) → 피격(beshot) → 걷기(walk)/대기(idle).
/// 상태는 Animator Controller(`FBX/Character/Animators/Player.controller`)의 같은 이름 상태로 CrossFade한다.
///
/// 색: 텍스처를 살리기 위해 MaterialPropertyBlock의 _BaseColor로 살짝 섞는다.
/// 평소 slot1Tint/slot2Tint(1P/2P 구분, 프리팹 인스펙터에서 바꾼다), 맞으면 빨갛게 번쩍, 쓰러져 있으면 어둡게.
/// </summary>
public class NCPlayerVisual : NetworkBehaviour
{
    // 연출 상수(판정과 무관)
    private const float CrossFade = 0.1f;
    private const float WalkOn = 0.6f;          // m/s, 켜짐·꺼짐 사이를 두어 깜빡이지 않게
    private const float WalkOff = 0.3f;
    private const float SpeedSmoothing = 12f;
    private const float ShootHoldIntervals = 2.5f; // 마지막 발사 뒤 사격 자세를 유지하는 시간(발사 간격의 배수)
    private const float HitFlashSeconds = 0.15f;
    private const float DownDarken = 0.55f;

    private const string Idle = "Idle";
    private const string Walk = "Walk";
    private const string Shot = "Shot";
    private const string Reload = "Reload";
    private const string BeShot = "BeShot";
    private const string Down = "Down";
    private const string DownWait = "DownWait";
    private const string Restart = "Restart";

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ReloadSpeedParam = Animator.StringToHash("ReloadSpeed");
    private static readonly int WalkSpeedParam = Animator.StringToHash("WalkSpeed");

    [Tooltip("캐릭터 모델(FBX)의 Animator. 이 아래 렌더러들에 색을 섞는다")]
    [SerializeField] private Animator animator;

    [Header("몸 색 (텍스처에 곱해진다. 흰색 = 원래 텍스처 그대로)")]
    [Tooltip("1P 캐릭터 색. UI의 1P 색(NCStyle.P1)과는 따로 정한다")]
    [SerializeField] private Color slot1Tint = new Color(0.804f, 0.917f, 0.975f, 1f);
    [Tooltip("2P 캐릭터 색. UI의 2P 색(NCStyle.P2)과는 따로 정한다")]
    [SerializeField] private Color slot2Tint = new Color(0.985f, 0.929f, 0.792f, 1f);

    private NCPlayer _player;
    private Renderer[] _renderers = new Renderer[0];
    private MaterialPropertyBlock _block;
    private Color _shownTint = new Color(-1f, -1f, -1f, -1f);

    private string _state;
    private float _stateAge;
    private bool _wasDown;
    private int _seenShots;
    private int _seenHits;
    private float _shootTimer;
    private float _hitTimer;
    private bool _newHit;
    private float _flashTimer;
    private float _restartTimer;
    private Vector3 _lastPosition;
    private float _smoothedSpeed;
    private bool _walking;

    private void Awake()
    {
        _player = GetComponent<NCPlayer>();
        _block = new MaterialPropertyBlock();
        if (animator != null)
        {
            _renderers = animator.GetComponentsInChildren<Renderer>(true);
        }
    }

    public override void Spawned()
    {
        _seenShots = _player.Gun.ShotCount;
        _seenHits = _player.Health.HitCount;
        _wasDown = _player.Health.IsDown;
        _lastPosition = transform.position;
        _state = null;
    }

    public override void Render()
    {
        NCHealth health = _player.Health;
        NCGun gun = _player.Gun;
        NCBalance balance = NCBalance.Get;
        float dt = Time.deltaTime;

        if (gun.ShotCount != _seenShots)
        {
            _seenShots = gun.ShotCount;
            float interval = gun.IsOvercharged ? balance.overchargeFireInterval : balance.FireIntervalOf(_player.Role);
            _shootTimer = interval * ShootHoldIntervals;
        }

        if (health.HitCount != _seenHits)
        {
            _seenHits = health.HitCount;
            _flashTimer = HitFlashSeconds;
            _hitTimer = ClipLength(BeShot);
            _newHit = true;
        }

        bool down = health.IsDown;
        if (_wasDown && down == false)
        {
            _restartTimer = ClipLength(Restart);
        }

        _wasDown = down;
        _shootTimer -= dt;
        _hitTimer -= dt;
        _flashTimer -= dt;
        _restartTimer -= dt;

        UpdateWalking(dt);
        UpdateAnimation(down, gun, balance);
        UpdateTint(down);
    }

    private void UpdateWalking(float dt)
    {
        Vector3 position = transform.position;
        if (dt > 0f)
        {
            float speed = NCMath.FlatDistance(position, _lastPosition) / dt;
            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, speed, 1f - Mathf.Exp(-SpeedSmoothing * dt));
        }

        _lastPosition = position;
        _walking = _walking ? _smoothedSpeed > WalkOff : _smoothedSpeed > WalkOn;
    }

    private void UpdateAnimation(bool down, NCGun gun, NCBalance balance)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            return;
        }

        _stateAge += Time.deltaTime;

        // 재장전 동작을 실제 재장전 시간에 맞춘다. 걷기는 이동 속도(보상 포함)에 맞춘다.
        animator.SetFloat(ReloadSpeedParam, balance.ReloadOf(_player.Role) > 0f ? ClipLength(Reload) / balance.ReloadOf(_player.Role) : 1f);
        animator.SetFloat(WalkSpeedParam, balance.MoveSpeedOf(_player.Role) > 0f ? Mathf.Max(0.5f, _smoothedSpeed / balance.MoveSpeedOf(_player.Role)) : 1f);

        string next;
        if (down)
        {
            bool fallen = (_state == Down && _stateAge >= ClipLength(Down)) || _state == DownWait;
            next = fallen ? DownWait : Down;
        }
        else if (_restartTimer > 0f && _walking == false)
        {
            next = Restart;
        }
        else if (gun.IsReloading)
        {
            next = Reload;
        }
        else if (_shootTimer > 0f)
        {
            next = Shot; // 과충전 사격도 같은 동작
        }
        else if (_hitTimer > 0f)
        {
            next = BeShot;
        }
        else
        {
            next = _walking ? Walk : Idle;
        }

        // 피격 동작 중에 또 맞으면 처음부터 다시 재생한다.
        bool replayHit = next == BeShot && _state == BeShot && _newHit;
        _newHit = false;

        if (next != _state || replayHit)
        {
            animator.CrossFadeInFixedTime(next, CrossFade, 0, 0f);
            _state = next;
            _stateAge = 0f;
        }
    }

    private void UpdateTint(bool down)
    {
        Color tint = _player.Team == 0 ? slot1Tint : slot2Tint;
        if (_flashTimer > 0f)
        {
            tint = NCStyle.Danger;
        }
        else if (down)
        {
            tint *= DownDarken;
            tint.a = 1f;
        }

        if (tint == _shownTint)
        {
            return;
        }

        _shownTint = tint;
        foreach (Renderer renderer in _renderers)
        {
            if (renderer == null)
            {
                continue;
            }

            renderer.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, tint);
            renderer.SetPropertyBlock(_block);
        }
    }

    /// <summary>상태 이름에 맞는 클립 길이. 클립 이름이 "Armature|상태이름(소문자)"인 것을 처음 한 번 찾아 둔다.</summary>
    private float ClipLength(string state)
    {
        if (_clipLengths == null)
        {
            _clipLengths = new System.Collections.Generic.Dictionary<string, float>();
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                {
                    int bar = clip.name.LastIndexOf('|');
                    _clipLengths[clip.name.Substring(bar + 1).ToLowerInvariant()] = clip.length;
                }
            }
        }

        return _clipLengths.TryGetValue(state.ToLowerInvariant(), out float length) ? length : 0f;
    }

    private System.Collections.Generic.Dictionary<string, float> _clipLengths;
}
