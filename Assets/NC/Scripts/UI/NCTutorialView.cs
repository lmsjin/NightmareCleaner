using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 튜토리얼 창 아트 프리팹(Resources/UI/Scenes/UI_Tutorial, Variant) 루트에 붙인다.
/// 버튼·그림·글 "참조"만 들고 있고 로직은 없다 — 열고 닫기는 NCMainScreen, 장 넘기기는 NCTutorialScreen.
/// 컴포넌트를 처음 붙이면 Reset()이 아트 프리팹 이름으로 칸을 자동으로 채운다.
/// </summary>
public class NCTutorialView : MonoBehaviour
{
    [Tooltip("이전 장 (PrevButton)")]
    [SerializeField] private Button _prevButton;
    [Tooltip("다음 장 (NextButton)")]
    [SerializeField] private Button _nextButton;
    [Tooltip("창 닫기 (ExitButton)")]
    [SerializeField] private Button _exitButton;

    [Tooltip("장마다 바뀌는 플레이 장면 그림 (PlaySceneImage)")]
    [SerializeField] private Image _sceneImage;
    [Tooltip("장 제목 (Title)")]
    [SerializeField] private TMP_Text _titleText;
    [Tooltip("장 설명 (DescriptionPanel/DescriptionText)")]
    [SerializeField] private TMP_Text _descriptionText;

    public Button PrevButton => _prevButton;
    public Button NextButton => _nextButton;
    public Button ExitButton => _exitButton;
    public Image SceneImage => _sceneImage;
    public TMP_Text TitleText => _titleText;
    public TMP_Text DescriptionText => _descriptionText;

    // 에디터에서 컴포넌트를 붙이거나 ⋮ > Reset 을 누르면 실행된다(빌드에서는 호출되지 않음).
    private void Reset()
    {
        _prevButton = Find<Button>("PrevButton");
        _nextButton = Find<Button>("NextButton");
        _exitButton = Find<Button>("ExitButton");
        _sceneImage = Find<Image>("PlaySceneImage");
        _titleText = Find<TMP_Text>("Title");
        _descriptionText = Find<TMP_Text>("DescriptionPanel/DescriptionText");
    }

    private T Find<T>(string path) where T : Component
    {
        Transform found = transform.Find(path);
        if (found == null)
        {
            Debug.LogWarning($"[UI] NCTutorialView: '{path}' 를 찾지 못함 — Inspector에서 직접 연결하세요");
            return null;
        }
        return found.GetComponent<T>();
    }
}
