using TMPro;
using UnityEngine;

// 유령 등장 패널(UI_Entry 안의 GhostSpawnPanel, 원본 Source_file/Panel/GhostSpawnPanel)에 붙인다.
// 화면 요소의 "참조"만 들고 있고, 게임 로직은 없다(NCGhostEventAlert가 쓴다).
public class NCGhostSpawnPanelView : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _location;  // SpawnTextArea/LocationText — "북동 방"
    [SerializeField] private TextMeshProUGUI _message;   // SpawnTextArea/SpawnMessageText — "에 유령 무리 등장 · 남은 N마리"

    public TextMeshProUGUI Location => _location;
    public TextMeshProUGUI Message => _message;
}
