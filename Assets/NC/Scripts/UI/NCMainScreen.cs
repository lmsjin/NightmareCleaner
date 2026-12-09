using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 타이틀 화면(UI 기획서 03장, SCR-01) 버튼 동작. NCMainView와 같은 오브젝트(UI_Main 루트)에 붙인다.
///  - MAIN-01 게임 시작 → 게임 씬(NC_Game) 로드. 두 번 눌러도 한 번만 로드한다.
///  - MAIN-02 설정     → 타이틀 전용 설정창 UI_Option_M(Resources/UI/Scenes)을 타이틀 위에 띄운다.
///                       [돌아가기]로 창을 닫는다(나가기 버튼이 있으면 같이 닫기). 음량 슬라이더는 NCAudioSettings.
///  - MAIN-03 종료     → 프로그램 종료. (기획서의 "종료 확인 팝업"은 팝업 UI가 생기면 추가)
/// 버튼은 화면 전환만 요청하고 게임 상태는 만들지 않는다(기획서 03장 프로그래밍 기준).
/// </summary>
[RequireComponent(typeof(NCMainView))]
public class NCMainScreen : MonoBehaviour
{
    [Tooltip("게임 시작 시 불러올 씬 이름 (Build Profiles에 등록되어 있어야 함)")]
    [SerializeField] private string _gameSceneName = "NC_Game";

    private const string OptionPath = "UI/Scenes/UI_Option_M"; // 타이틀 전용 설정창(나가기 버튼 없음)

    private NCMainView _view;
    private NCOptionView _option; // 설정창(처음 누를 때 만든다)
    private bool _loading; // 게임 시작을 이미 눌렀는지 (중복 로드 방지)

    private void Awake()
    {
        _view = GetComponent<NCMainView>();
    }

    private void OnEnable()
    {
        if (_view.StartButton != null) _view.StartButton.onClick.AddListener(OnStart);
        if (_view.QuitButton != null) _view.QuitButton.onClick.AddListener(OnQuit);
        if (_view.SettingButton != null) _view.SettingButton.onClick.AddListener(OnSetting);
        if (_view.TutorialButton != null) _view.TutorialButton.onClick.AddListener(OnTutorial);
    }

    private void OnDisable()
    {
        // 이벤트 구독 해제 (규칙: += 하면 반드시 -=)
        if (_view.StartButton != null) _view.StartButton.onClick.RemoveListener(OnStart);
        if (_view.QuitButton != null) _view.QuitButton.onClick.RemoveListener(OnQuit);
        if (_view.SettingButton != null) _view.SettingButton.onClick.RemoveListener(OnSetting);
        if (_view.TutorialButton != null) _view.TutorialButton.onClick.RemoveListener(OnTutorial);
    }

    // ───────── 튜토리얼 ─────────

    private const string TutorialPath = "UI/Scenes/UI_Tutorial"; // 튜토리얼 창
    private NCTutorialView _tutorial; // 튜토리얼 창(처음 누를 때 만든다)

    // 튜토리얼 버튼 — 튜토리얼 창을 맨 위에 띄운다. 켜질 때 프리팹 Animator가 열림 연출을 재생한다.
    private void OnTutorial()
    {
        if (_tutorial == null)
        {
            _tutorial = NCUiKit.InstantiateView<NCTutorialView>(TutorialPath, (RectTransform)transform);
            if (_tutorial == null)
            {
                return;
            }

            if (_tutorial.ExitButton != null) _tutorial.ExitButton.onClick.AddListener(CloseTutorial);
        }

        _tutorial.transform.SetAsLastSibling();
        _tutorial.gameObject.SetActive(true);
    }

    private void CloseTutorial()
    {
        if (_tutorial != null)
        {
            _tutorial.gameObject.SetActive(false);
        }
    }

    // MAIN-02 설정 — 설정창을 맨 위에 띄운다. 켜질 때 프리팹 Animator가 열림 연출을 재생한다.
    private void OnSetting()
    {
        if (_option == null)
        {
            _option = NCUiKit.InstantiateView<NCOptionView>(OptionPath, (RectTransform)transform);
            if (_option == null)
            {
                return;
            }

            if (_option.ContinueButton != null) _option.ContinueButton.onClick.AddListener(CloseSetting);
            if (_option.ExitButton != null) _option.ExitButton.onClick.AddListener(CloseSetting);
            NCMenuScreen.BindVolume(_option.BgmSlider, NCAudioSettings.Bgm, v => NCAudioSettings.Bgm = v);
            NCMenuScreen.BindVolume(_option.EffectSlider, NCAudioSettings.Effect, v => NCAudioSettings.Effect = v);
            NCUiKit.AddControlGuides(_option.ControlsGuide); // 인게임과 같은 "우클릭 대쉬"·"Tab 미니맵"
        }

        _option.transform.SetAsLastSibling();
        _option.gameObject.SetActive(true);
    }

    private void CloseSetting()
    {
        if (_option != null)
        {
            _option.gameObject.SetActive(false);
        }
    }

    // MAIN-01 게임 시작
    private void OnStart()
    {
        if (_loading) return;

        if (Application.CanStreamedLevelBeLoaded(_gameSceneName) == false)
        {
            Debug.LogError($"[UI] '{_gameSceneName}' 씬이 Build Profiles에 없음 — 씬 목록에 추가하세요");
            return;
        }

        _loading = true;
        _view.StartButton.interactable = false; // 로딩 중 다시 누르지 못하게
        SceneManager.LoadScene(_gameSceneName);
    }

    // MAIN-03 종료
    private void OnQuit()
    {
        Debug.Log("[UI] 게임 종료");
#if UNITY_EDITOR
        // 에디터에서는 Application.Quit()이 동작하지 않으므로 Play 모드를 멈춘다
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
