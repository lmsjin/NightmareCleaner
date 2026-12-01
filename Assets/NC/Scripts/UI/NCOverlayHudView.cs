using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 머리 위 체력·탄창 프리팹(Resources/UI/Scenes/UI_PlayerOverlayHud)에 붙인다.
// 화면 요소의 "참조"만 들고 있고, 게임 로직은 없다(NCOverhead가 쓴다).
public class NCOverlayHudView : MonoBehaviour
{
    [SerializeField] private Slider _hpBar;                     // HPBar (0~1)
    [SerializeField] private Image _hpFill;                     // HPBar/Fill Area/Fill — 체력이 낮으면 색을 바꾼다
    [SerializeField] private GameObject _bulletPanel;           // BulletPanel — 내 캐릭터만 보인다
    [SerializeField] private TextMeshProUGUI _remainingCount;   // 남은 탄
    [SerializeField] private TextMeshProUGUI _maxCount;         // 탄창 크기

    public Slider HpBar => _hpBar;
    public Image HpFill => _hpFill;
    public GameObject BulletPanel => _bulletPanel;
    public TextMeshProUGUI RemainingCount => _remainingCount;
    public TextMeshProUGUI MaxCount => _maxCount;
}
