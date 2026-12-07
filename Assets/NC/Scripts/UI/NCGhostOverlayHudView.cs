using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 유령 머리 위 체력바 프리팹(Resources/UI/Scenes/UI_GhostOve0rlayHud)에 붙인다.
// 화면 요소의 "참조"만 들고 있고, 게임 로직은 없다(NCGhostBar가 쓴다).
public class NCGhostOverlayHudView : MonoBehaviour
{
    [SerializeField] private Slider _hpBar;               // HPBar (0~1)
    [SerializeField] private Image _hpFill;               // HPBar/Fill Area/Fill — 복귀 중이면 색을 바꾼다
    [SerializeField] private TextMeshProUGUI _currentHp;  // 현재 체력
    [SerializeField] private TextMeshProUGUI _maxHp;      // 최대 체력

    public Slider HpBar => _hpBar;
    public Image HpFill => _hpFill;
    public TextMeshProUGUI CurrentHp => _currentHp;
    public TextMeshProUGUI MaxHp => _maxHp;
}
