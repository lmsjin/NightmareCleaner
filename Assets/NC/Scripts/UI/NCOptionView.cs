using UnityEngine;
using UnityEngine.UI;

// 설정창 프리팹(Resources/UI/Scenes: 인게임 Esc용 UI_Option, 타이틀용 UI_Option_M)에 붙인다.
// 화면 요소의 "참조"만 들고 있고, 게임 로직은 없다(NCMenuScreen이 쓴다).
public class NCOptionView : MonoBehaviour
{
    [SerializeField] private Button _continueButton;   // 돌아가기
    [SerializeField] private Button _exitButton;       // 나가기 → UI_Popup
    [SerializeField] private Slider _bgmSlider;        // 배경음악 음량
    [SerializeField] private Slider _effectSlider;     // 효과음 음량

    public Button ContinueButton => _continueButton;
    public Button ExitButton => _exitButton;
    public Slider BgmSlider => _bgmSlider;
    public Slider EffectSlider => _effectSlider;
}
