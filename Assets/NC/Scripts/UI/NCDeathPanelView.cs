using TMPro;
using UnityEngine;

// 사망 패널(UI_Entry 안의 DeathPanel, 원본 Source_file/Panel/DeathPanel)에 붙인다.
// 화면 요소의 "참조"만 들고 있고, 게임 로직은 없다(NCHud가 쓴다).
public class NCDeathPanelView : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _title;      // TitleText "사망했습니다"
    [SerializeField] private TextMeshProUGUI _countdown;  // RespawnTextArea/RespawnCountdownText — 부활까지 남은 초

    public TextMeshProUGUI Title => _title;
    public TextMeshProUGUI Countdown => _countdown;
}
