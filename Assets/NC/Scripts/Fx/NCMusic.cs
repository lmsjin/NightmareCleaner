using UnityEngine;

/// <summary>
/// 배경음악(내 PC만). 씬이 바뀌어도 남는 하나짜리 오브젝트로 스스로 생긴다(씬에 붙일 필요 없음).
///  - 타이틀·접속·대기실: 타이틀 곡 / 카운트다운·경기: 인게임 곡 / 결과: 끔(승리·패배 소리만, NCUi.PlaySound)
///  - 곡이 바뀔 때 AudioSource 2개로 크로스페이드, 같은 곡이 이어지면 처음부터 다시 틀지 않는다.
///  - 음량 = 곡 음량 × 설정창 배경음악(NCAudioSettings.Bgm), 매 프레임 반영.
/// 음원은 Resources/Audio/Music/bgm_title·bgm_ingame. 파일이 없으면 그 곡은 조용히 건너뛴다.
/// 판정 값(NCSession.Phase)은 읽기만 한다.
/// </summary>
public class NCMusic : MonoBehaviour
{
    private const string TitlePath = "Audio/Music/bgm_title";
    private const string IngamePath = "Audio/Music/bgm_ingame";
    private const float MusicVolume = 0.5f;  // 효과음보다 작게
    private const float FadeSeconds = 1f;

    private readonly AudioSource[] _sources = new AudioSource[2];
    private int _current;           // 지금 커지는(또는 재생 중인) 쪽
    private string _wanted = "";    // 지금 틀어야 할 곡 경로("" = 끔)
    private AudioClip _title;
    private AudioClip _ingame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        GameObject go = new GameObject("NCMusic");
        DontDestroyOnLoad(go);
        go.AddComponent<NCMusic>();
    }

    private void Awake()
    {
        for (int i = 0; i < _sources.Length; i++)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            _sources[i] = source;
        }

        _title = Resources.Load<AudioClip>(TitlePath);
        _ingame = Resources.Load<AudioClip>(IngamePath);
    }

    private void Update()
    {
        string wanted = WantedPath();
        if (wanted != _wanted)
        {
            _wanted = wanted;
            SwitchTo(ClipFor(wanted));
        }

        float target = MusicVolume * NCAudioSettings.Bgm;
        float step = MusicVolume * Time.unscaledDeltaTime / FadeSeconds;
        for (int i = 0; i < _sources.Length; i++)
        {
            AudioSource source = _sources[i];
            bool active = i == _current && source.clip != null && _wanted.Length > 0;
            // 커지는 쪽은 목표 음량까지(슬라이더를 내리면 바로 따라 내려감), 나머지는 0까지
            source.volume = active ? Mathf.Min(Mathf.MoveTowards(source.volume, target, step), target) : Mathf.MoveTowards(source.volume, 0f, step);
            if (active == false && source.isPlaying && source.volume <= 0f)
            {
                source.Stop();
            }
        }
    }

    /// <summary>지금 상태에 맞는 곡 경로. 세션이 없으면(타이틀·접속) 타이틀 곡.</summary>
    private static string WantedPath()
    {
        NCSession session = NCSession.Instance;
        if (session == null || session.Object == null || session.Object.IsValid == false)
        {
            return TitlePath;
        }

        switch (session.Phase)
        {
            case NCPhase.Countdown:
            case NCPhase.Playing:
                return IngamePath;
            case NCPhase.Result:
                return "";
            default:
                return TitlePath;
        }
    }

    private AudioClip ClipFor(string path) => path == TitlePath ? _title : path == IngamePath ? _ingame : null;

    /// <summary>다른 쪽 AudioSource에서 새 곡을 0부터 키운다. 이미 그 곡이 남아 있는 쪽이 있으면 이어서 쓴다.</summary>
    private void SwitchTo(AudioClip clip)
    {
        if (clip == null)
        {
            return; // 끔(Result)이거나 음원 없음: Update가 줄여서 멈춘다
        }

        for (int i = 0; i < _sources.Length; i++)
        {
            if (_sources[i].clip == clip && _sources[i].isPlaying)
            {
                _current = i; // 페이드 아웃 중이던 같은 곡을 다시 키운다
                return;
            }
        }

        _current = 1 - _current;
        AudioSource source = _sources[_current];
        source.clip = clip;
        source.volume = 0f;
        source.Play();
    }
}
