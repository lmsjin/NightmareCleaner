using TMPro;
using UnityEngine;

// 유령 예고 패널(UI_Entry 안의 GhostWarningPanel, 원본 Source_file/Panel/GhostWarningPanel)에 붙인다.
// 화면 요소의 "참조"만 들고 있고, 게임 로직은 없다(NCGhostEventAlert가 쓴다). 테두리 깜빡임은 프리팹 Animator가 한다.
public class NCGhostWarningPanelView : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _location;        // FirstLineTextArea/LocationText — "북쪽 방"
    [SerializeField] private TextMeshProUGUI _countdown;       // FirstLineTextArea/CountdownText — 등장까지 남은 초
    [SerializeField] private TextMeshProUGUI _ghostType;       // SecondLineTextArea/GhostTypeText — "기본 유령 "
    [SerializeField] private TextMeshProUGUI _ghostCount;      // SecondLineTextArea/GhostCountText — 마릿수
    [SerializeField] private TextMeshProUGUI _dominanceBonus;  // SecondLineTextArea/DominanceBonusText — 처치마다 지배율

    public TextMeshProUGUI Location => _location;
    public TextMeshProUGUI Countdown => _countdown;
    public TextMeshProUGUI GhostType => _ghostType;
    public TextMeshProUGUI GhostCount => _ghostCount;
    public TextMeshProUGUI DominanceBonus => _dominanceBonus;
}
