using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Result 프리팹(경기 결과창, Resources/UI/Scenes/UI_Result)에 붙인다.
// 화면 요소의 "참조"만 들고 있고, 게임 로직은 없다(NCResultScreen이 쓴다).
// 슬롯별 배열은 [0] = 1P, [1] = 2P.
public class NCResultView : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _title;        // 승리·패배·무승부
    [SerializeField] private TextMeshProUGUI _subtitle;     // 한 줄 설명
    [SerializeField] private TextMeshProUGUI _time;         // 남은 시간 값
    [SerializeField] private Button _replayButton;          // 대기실로(호스트만 누를 수 있다)
    [SerializeField] private TextMeshProUGUI _replayLabel;
    [SerializeField] private Button _exitButton;            // 나가기

    [SerializeField] private TextMeshProUGUI[] _playerIndex = new TextMeshProUGUI[2];   // 카드 위 "1P"/"2P"
    [SerializeField] private TextMeshProUGUI[] _capturePercent = new TextMeshProUGUI[2]; // 카드 아래 지배율
    [SerializeField] private TextMeshProUGUI[] _controlRate = new TextMeshProUGUI[2];
    [SerializeField] private TextMeshProUGUI[] _kills = new TextMeshProUGUI[2];
    [SerializeField] private TextMeshProUGUI[] _deaths = new TextMeshProUGUI[2];
    [SerializeField] private TextMeshProUGUI[] _ghostKills = new TextMeshProUGUI[2];
    [SerializeField] private TextMeshProUGUI[] _zoneTime = new TextMeshProUGUI[2];
    [SerializeField] private TextMeshProUGUI[] _hitRate = new TextMeshProUGUI[2];

    [SerializeField] private Image[] _playerImage = new Image[2];   // 카드 캐릭터 그림(player_image)
    [SerializeField] private Sprite[] _winSprite = new Sprite[2];   // 이겼거나 무승부일 때(1P_Win·2P_Win)
    [SerializeField] private Sprite[] _lossSprite = new Sprite[2];  // 졌을 때(1P_Loss·2P_Loss)

    public TextMeshProUGUI Title => _title;
    public TextMeshProUGUI Subtitle => _subtitle;
    public TextMeshProUGUI Time => _time;
    public Button ReplayButton => _replayButton;
    public TextMeshProUGUI ReplayLabel => _replayLabel;
    public Button ExitButton => _exitButton;
    public TextMeshProUGUI[] PlayerIndex => _playerIndex;
    public TextMeshProUGUI[] CapturePercent => _capturePercent;
    public TextMeshProUGUI[] ControlRate => _controlRate;
    public TextMeshProUGUI[] Kills => _kills;
    public TextMeshProUGUI[] Deaths => _deaths;
    public TextMeshProUGUI[] GhostKills => _ghostKills;
    public TextMeshProUGUI[] ZoneTime => _zoneTime;
    public TextMeshProUGUI[] HitRate => _hitRate;
    public Image[] PlayerImage => _playerImage;
    public Sprite[] WinSprite => _winSprite;
    public Sprite[] LossSprite => _lossSprite;
}
