using UnityEngine;
using UnityEngine.UI;

// Popup 프리팹(설정창 나가기 확인, Resources/UI/Scenes/UI_Popup)에 붙인다.
// 화면 요소의 "참조"만 들고 있고, 게임 로직은 없다(NCMenuScreen이 쓴다).
public class NCPopupView : MonoBehaviour
{
    [SerializeField] private Button _okButton;      // 확인(나가기)
    [SerializeField] private Button _cancelButton;  // 취소

    public Button OkButton => _okButton;
    public Button CancelButton => _cancelButton;
}
