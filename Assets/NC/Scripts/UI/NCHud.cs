using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 인게임 HUD. 확정된 값을 읽어 그리기만 한다.
///  - 상단 중앙: 남은 시간 · 점령 구역 상태, 양옆에 1P·2P 지배율(아트 프리팹 바)
///  - 머리 위 체력·탄창·대쉬(NCOverhead), 유령 체력(NCGhostBar). 오른쪽 하단 과충전 패널은 2026-12-07 삭제(이벤트 모드에선 얻을 방법이 없음)
///  - 카운트다운 큰 숫자, 부활 대기, 보호 표시, 짧은 알림
/// </summary>
public class NCHud
{
    private readonly GameObject _root;
    private readonly NCEntryView _view; // 못 불러오면 null → Tick을 건너뛴다

    private readonly TextMeshProUGUI _timeText;
    private readonly TextMeshProUGUI _zoneText;
    private readonly DominanceBar _dominanceA;
    private readonly DominanceBar _dominanceB;

    private readonly NCOverhead[] _overheads;
    private readonly List<NCGhostBar> _ghostBars = new List<NCGhostBar>();
    private readonly RectTransform _rootRect;


    // 마우스 커서 자리의 빨간 조준점(경기 중·살아 있음·메뉴 닫힘일 때만, 그동안 OS 커서는 숨긴다).
    // 갈색 바닥·붉은 카펫에 묻히지 않도록 검은 테두리 위에 선명한 빨강을 겹쳐 그린다.
    private const float CrosshairSize = 38f;     // 빨간 원 지름
    private const int CrosshairBorder = 8;       // 빨간 원 두께(64px 기준)
    private const float CrosshairOutline = 42f;  // 검은 테두리 지름
    private const int CrosshairOutlineBorder = 14;
    private const float CrosshairDot = 6f;
    private const float CrosshairDotOutline = 10f;
    private static readonly Color CrosshairShadow = new Color(0f, 0f, 0f, 0.8f);
    private readonly RectTransform _crosshair;

    private readonly TextMeshProUGUI _controlsHint; // 왼쪽 아래 "H 조작키"
    private bool _showControls;                     // H로 켜고 끈다(경기 중)

    private readonly TextMeshProUGUI _countdown;
    private readonly NCDeathPanelView _deathPanel; // 아트 프리팹(UI_Entry 안의 DeathPanel). 없으면 null
    private readonly Image _deathVignette;
    private readonly GameObject _protectPanel;

    private readonly CanvasGroup _message;
    private readonly TextMeshProUGUI _messageText;
    private readonly Image _messageAccent;
    private float _messageUntil;
    private float _messageShownAt;
    // 한꺼번에 생긴 알림(예: 가로챔과 점령 교체)이 서로 덮지 않게 줄 세운다. 긴 설명을 두 번에 나눠 띄울 때도 쓴다.
    private readonly Queue<KeyValuePair<string, Color>> _pendingMessages = new Queue<KeyValuePair<string, Color>>();
    private const int MaxPendingMessages = 3;

    private readonly NCMinimap _minimap;
    private readonly NCHitFeedback _hitFeedback;

    // 값이 바뀔 때만 글자를 새로 만든다(매 프레임 문자열 생성 방지).
    private int _shownSeconds = -1;
    private int _shownZone = -1;
    private int _shownCountdown = -1;
    private int _shownRespawn = -1;

    private readonly Dictionary<NCGhostCamp, int> _seenRewards = new Dictionary<NCGhostCamp, int>();
    private readonly Dictionary<NCGhostCamp, bool> _seenActive = new Dictionary<NCGhostCamp, bool>();
    private bool _wasPlaying;

    // 유령 이벤트 상태 줄(점령 상태 아래): 예고 중 남은 초 / 진행 중 남은 마릿수
    private readonly NCGhostEventAlert _ghostAlert; // 유령 이벤트 배너·방향 표식
    private readonly NCAimLine _aimLine = new NCAimLine(); // 총구 → 조준점 조준선(내 화면만)
    private readonly NCBlackout _blackout = new NCBlackout(); // 정전된 방의 어둠(내 화면만)

    // 2026-12-08 재설계: 점령 상태 줄은 주인·빼앗기 진행도·연장전, 그 아래 빙의 유령 남은 시간
    private readonly TextMeshProUGUI _possessText;
    private readonly NCCaptureBar _captureBar; // 점령 진행 게이지(점령 상태 글자 밑에 깔림)
    private int _shownZoneKey = int.MinValue;
    private int _shownPossessKey = -1;
    private int _seenFlips = -1;
    private bool _seenOvertime;
    private readonly Dictionary<NCGhostCamp, int> _seenClears = new Dictionary<NCGhostCamp, int>();

    public NCHud(RectTransform canvas)
    {
        RectTransform root = NCUiKit.NewRect("Hud", canvas);
        NCUiKit.Stretch(root);
        _root = root.gameObject;
        _rootRect = root;

        _deathVignette = NCUiKit.NewImage("DeathVignette", root, null, new Color(0.6f, 0.05f, 0.1f, 0.2f));
        NCUiKit.Stretch(_deathVignette.rectTransform);

        GameObject prefab = Resources.Load<GameObject>("UI/Scenes/UI_Entry");
        _view = prefab != null ? Object.Instantiate(prefab, root, false).GetComponent<NCEntryView>() : null;
        if (_view == null)
        {
            Debug.LogError("[UI] UI_Entry 프리팹 또는 루트의 NCEntryView를 찾을 수 없음 — 경로·Variant 확인");
            return;
        }

        _view.FillMissing();

        RectTransform entryRect = (RectTransform)_view.transform;
        NCUiKit.Stretch(entryRect);
        entryRect.localScale = Vector3.one;
        entryRect.anchoredPosition3D = Vector3.zero;

        AddCodeGuides((RectTransform)_view.Controls.transform);

        _controlsHint = NCUiKit.NewText("ControlsHint", root, "H  조작키", 20f, NCStyle.TextDim, TextAlignmentOptions.Left);
        NCUiKit.Place(_controlsHint.rectTransform, new Vector2(0f, 0f), new Vector2(NCStyle.Margin + 80f, NCStyle.Margin + 14f), new Vector2(160f, 28f));

        // 아직 쓰지 않는 아트: 탄창은 머리 위에 있고, 효과 칸은 보상이 생기면 쓴다.
        HideUnused(_view.AmmoPanel);
        HideUnused(_view.EffectPanel);

        // 상단: 시간 · 점령 상태(시간 칸 바로 아래, 프리팹에 없어 코드로 만든다) · 1P·2P 지배율(프리팹 바)
        _timeText = _view.TimeText;
        _view.TimeLabel.text = "남은 시간";
        _captureBar = new NCCaptureBar(_timeText.transform.parent, new Vector2(0f, -30f), new Vector2(600f, 52f)); // 글자보다 먼저 만들어 밑에 깔린다(시간 칸이 약 0.63배로 줄어 있어 크게 잡는다)
        _zoneText = NCUiKit.NewText("ZoneText", _timeText.transform.parent, "", NCStyle.FontGuide * 1.4f, NCStyle.Text, style: FontStyles.Bold);
        NCUiKit.Place(_zoneText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -30f), new Vector2(580f, 52f)); // 게이지 바 안에 쓴다
        _possessText = NCUiKit.NewText("PossessText", _timeText.transform.parent, "", NCStyle.FontGuide * 1.1f, NCStyle.GhostTelegraph, style: FontStyles.Bold);
        NCUiKit.Place(_possessText.rectTransform, new Vector2(0.5f, 0f), new Vector2(500f, -30f), new Vector2(360f, 40f)); // 게이지 바 오른쪽(아래는 유령 예고 패널 자리라 좁다)
        _possessText.alignment = TextAlignmentOptions.Left;
        FitOneLine(_zoneText);
        _zoneText.outlineWidth = 0.22f; // 노란 게이지 위의 흰 글자도 읽히게
        _zoneText.outlineColor = new Color32(0, 0, 0, 230);
        FitOneLine(_possessText);
        // 유령 이벤트 배너는 시간 칸이 든 아트 패널(축소됨)이 아니라 HUD 루트 기준으로 둔다
        _ghostAlert = new NCGhostEventAlert(root, _view.GhostWarningPanel, _view.GhostSpawnPanel);
        _dominanceA = new DominanceBar(_view, 0);
        _dominanceB = new DominanceBar(_view, 1);

        // 알림
        RectTransform message = NCUiKit.NewPanel("Message", root, deep: true);
        NCUiKit.Place(message, new Vector2(0.5f, 1f), new Vector2(0f, -312f), new Vector2(640f, 60f)); // 유령 예고 패널(UI_Entry, 아래 끝 약 -266) 바로 아래. 더 내리면 머리 위 탄창 숫자를 가린다
        _messageAccent = message.Find("Frame").GetComponent<Image>();
        _messageText = NCUiKit.NewText("Text", message, "", NCStyle.FontGuide, NCStyle.Text, style: FontStyles.Bold);
        NCUiKit.Stretch(_messageText.rectTransform);
        _messageText.rectTransform.offsetMin = new Vector2(20f, 0f);
        _messageText.rectTransform.offsetMax = new Vector2(-20f, 0f);
        FitOneLine(_messageText);
        _message = message.gameObject.AddComponent<CanvasGroup>();
        _message.alpha = 0f;

        // 머리 위 체력·탄창은 다른 HUD 뒤에 그린다.
        _overheads = new NCOverhead[NCSession.MaxPlayerSlots];
        for (int slot = 0; slot < _overheads.Length; slot++)
        {
            _overheads[slot] = new NCOverhead(root, slot);
        }
        root.Find("Overhead1").SetAsFirstSibling();
        root.Find("Overhead0").SetAsFirstSibling();

        _minimap = new NCMinimap(root);
        _hitFeedback = new NCHitFeedback(root, ShowMessage);

        // 카운트다운
        _countdown = NCUiKit.NewText("Countdown", root, "", 180f, NCStyle.Text, style: FontStyles.Bold);
        NCUiKit.Place(_countdown.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(400f, 220f));

        // 사망(부활 대기): 아트 패널. 켜질 때 Animator가 등장 연출을 재생한다.
        _deathPanel = _view.DeathPanel;
        if (_deathPanel != null)
        {
            _deathPanel.gameObject.SetActive(false);
        }

        // 보호
        RectTransform protect = NCUiKit.NewPanel("Protect", root, deep: true);
        NCUiKit.Place(protect, new Vector2(0.5f, 0f), new Vector2(0f, 200f), new Vector2(420f, 48f));
        TextMeshProUGUI protectText = NCUiKit.NewText("Text", protect, "부활 보호 중 · 사격하면 해제", 22f, NCStyle.Text);
        NCUiKit.Stretch(protectText.rectTransform);
        _protectPanel = protect.gameObject;

        // 조준점: 다른 HUD보다 위에 그리도록 마지막에 만든다. 아래부터 검은 테두리 → 빨간 원 → 검은 점 → 빨간 점.
        _crosshair = NCUiKit.NewRect("Crosshair", root);
        NCUiKit.Place(_crosshair, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * CrosshairOutline);
        AddCrosshairPart("Outline", NCUiKit.Ring(CrosshairOutlineBorder), CrosshairShadow, CrosshairOutline);
        AddCrosshairPart("Ring", NCUiKit.Ring(CrosshairBorder), NCStyle.Crosshair, CrosshairSize);
        AddCrosshairPart("DotOutline", NCUiKit.CircleSprite, CrosshairShadow, CrosshairDotOutline);
        AddCrosshairPart("Dot", NCUiKit.CircleSprite, NCStyle.Crosshair, CrosshairDot);
        _crosshair.gameObject.SetActive(false);
    }

    private void AddCrosshairPart(string name, Sprite sprite, Color color, float size)
    {
        Image image = NCUiKit.NewImage(name, _crosshair, sprite, color);
        image.type = Image.Type.Simple;
        NCUiKit.Place(image.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * size);
    }

    /// <summary>마우스 커서 자리에 조준점을 옮기고, 보이는 동안 OS 커서를 숨긴다. 조준점이 보이는지 돌려준다(조준선도 같은 조건).</summary>
    private bool TickCrosshair()
    {
        NCPlayer me = NCPlayer.Local;
        NCSession session = NCSession.Instance;
        Mouse mouse = Mouse.current;

        bool show = mouse != null
                    && me != null && me.Object != null && me.Object.IsValid && me.Health.IsDown == false
                    && session != null && session.Object != null && session.Object.IsValid && session.IsPlaying
                    && NCUi.InputBlocked == false;

        _crosshair.gameObject.SetActive(show);
        Cursor.visible = show == false;

        if (show && RectTransformUtility.ScreenPointToLocalPointInRectangle(_rootRect, mouse.position.ReadValue(), null, out Vector2 local))
        {
            // 조준점은 가운데 앵커(0.5, 0.5)라 HUD 중심 기준 좌표를 그대로 쓴다.
            _crosshair.anchoredPosition = local;
        }

        return show;
    }

    /// <summary>
    /// 아트 프리팹(UI_Entry_new) 조작 안내에 없는 항목을 아랫줄에 코드로 넣는다: 왼쪽 "우클릭 대쉬", 오른쪽 "Tab 미니맵".
    /// 아랫줄은 재장전이 왼쪽부터 차 있어 오른쪽으로 밀어 대쉬 자리를 만든다(밀지 않으면 대쉬 키가 R 키와 겹친다).
    /// 미니맵은 과충전(Q) 안내를 지운 오른쪽 빈자리에 둔다.
    /// </summary>
    private static void AddCodeGuides(RectTransform controls)
    {
        const float shift = 80f;
        foreach (string group in new[] { "reload" }) // 과충전(Q) 안내는 2026-12-07 프리팹에서 지움
        {
            if (controls.Find(group) is RectTransform rect)
            {
                rect.anchoredPosition += new Vector2(shift, 0f);
            }
        }

        // 키캡 폭은 영문 글자 수 기준이라 한글 "우클릭"이 넘친다 → 폭을 직접 준다.
        RectTransform key = NCUiKit.NewKeyCap("KeyDash", controls, "우클릭", 34f);
        NCUiKit.Place(key, new Vector2(0.5f, 0.5f), new Vector2(-245f, -39f), new Vector2(88f, 34f));

        TextMeshProUGUI text = NCUiKit.NewText("DashText", controls, "대쉬", NCStyle.FontGuide, NCStyle.Text, TextAlignmentOptions.Left, FontStyles.Bold);
        NCUiKit.Place(text.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-150f, -36f), new Vector2(70f, 34f));

        RectTransform tabKey = NCUiKit.NewKeyCap("KeyMinimap", controls, "Tab", 34f);
        NCUiKit.Place(tabKey, new Vector2(0.5f, 0.5f), new Vector2(150f, -39f), new Vector2(68f, 34f));

        TextMeshProUGUI tabText = NCUiKit.NewText("MinimapText", controls, "미니맵", NCStyle.FontGuide, NCStyle.Text, TextAlignmentOptions.Left, FontStyles.Bold);
        NCUiKit.Place(tabText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(250f, -36f), new Vector2(100f, 34f));
    }

    private static void HideUnused(GameObject art)
    {
        if (art != null)
        {
            art.SetActive(false);
        }
    }

    public void SetVisible(bool visible)
    {
        if (_root.activeSelf != visible)
        {
            _root.SetActive(visible);
            _hitFeedback?.Clear();
        }

        if (visible == false)
        {
            Cursor.visible = true; // 조준점이 숨긴 OS 커서를 되돌린다(대기실·결과 화면)
            _aimLine.Hide();
            _blackout.Hide();
        }
    }

    public void Tick(NCSession session, NCLauncher launcher)
    {
        if (_view == null)
        {
            return;
        }

        bool ready = session != null && session.Object != null && session.Object.IsValid;
        NCPlayer me = NCPlayer.Local;
        bool meReady = me != null && me.Object != null && me.Object.IsValid;

        TickTop(session, ready);
        _minimap.Tick(me, session);

        bool playing = ready && session.IsPlaying;
        bool down = meReady && playing && me.Health.IsDown;
        _deathVignette.enabled = down;
        if (_deathPanel != null && _deathPanel.gameObject.activeSelf != down)
        {
            _deathPanel.gameObject.SetActive(down);
        }

        _protectPanel.SetActive(meReady && playing && me.Health.IsProtected);

        // 사망·보호 패널이 조작 안내와 같은 높이라, 그동안은 조작 안내를 잠시 숨긴다(H 설정은 유지).
        if (down || _protectPanel.activeSelf)
        {
            _view.Controls.SetActive(false);
        }

        if (down && _deathPanel != null && _deathPanel.Countdown != null)
        {
            int seconds = Mathf.CeilToInt(me.Health.RespawnRemaining);
            if (seconds != _shownRespawn)
            {
                _shownRespawn = seconds;
                _deathPanel.Countdown.text = seconds.ToString();
            }
        }

        DetectEvents(session, playing);
        if (_pendingMessages.Count > 0 && Time.time - _messageShownAt >= NCBalance.Get.messageMinSeconds)
        {
            KeyValuePair<string, Color> next = _pendingMessages.Dequeue();
            DisplayMessage(next.Key, next.Value);
        }

        _message.alpha = Mathf.MoveTowards(_message.alpha, Time.time < _messageUntil ? 1f : 0f, Time.deltaTime * 6f);
    }

    /// <summary>카메라가 움직인 뒤 머리 위 표시를 옮긴다(LateUpdate).</summary>
    public void LateTick()
    {
        if (_view == null || _root.activeSelf == false)
        {
            return;
        }

        _aimLine.LateTick(TickCrosshair());

        foreach (NCOverhead overhead in _overheads)
        {
            overhead.Tick();
        }

        _hitFeedback.LateTick();
        _ghostAlert.LateTick();

        NCSession session = NCSession.Instance;
        bool playing = session != null && session.Object != null && session.Object.IsValid && session.IsPlaying;
        _blackout.LateTick(session, playing);

        while (_ghostBars.Count < NCGhost.All.Count)
        {
            _ghostBars.Add(new NCGhostBar(_rootRect));
        }

        for (int i = 0; i < _ghostBars.Count; i++)
        {
            _ghostBars[i].Tick(i < NCGhost.All.Count ? NCGhost.All[i] : null);
        }
    }

    private void TickTop(NCSession session, bool ready)
    {
        float remaining = ready ? session.RemainingSeconds : NCBalance.Get.matchSeconds;
        int seconds = Mathf.CeilToInt(Mathf.Max(0f, remaining));
        if (seconds != _shownSeconds)
        {
            _shownSeconds = seconds;
            _timeText.text = NCMath.FormatClock(seconds);
        }

        bool urgent = ready && session.IsPlaying && remaining <= 30f;
        _timeText.color = urgent ? Color.Lerp(NCStyle.Danger, NCStyle.Text, Mathf.PingPong(Time.time * 2f, 1f)) : NCStyle.Text;

        bool countdown = ready && session.Phase == NCPhase.Countdown;
        bool playing = ready && session.IsPlaying;

        // H: 경기 중 조작 안내 켜기·끄기(메뉴가 열려 있으면 무시). 카운트다운에는 늘 보인다.
        Keyboard keyboard = Keyboard.current;
        if (playing && NCUi.InputBlocked == false && keyboard != null && keyboard.hKey.wasPressedThisFrame)
        {
            ToggleControls();
        }

        _view.Controls.SetActive(countdown || (playing && _showControls));
        _controlsHint.gameObject.SetActive(countdown || playing);
        _countdown.gameObject.SetActive(countdown);

        if (countdown)
        {
            int number = Mathf.Max(1, Mathf.CeilToInt(session.CountdownSeconds));
            if (number != _shownCountdown)
            {
                _shownCountdown = number;
                _countdown.text = number.ToString();
                NCUi.PlaySound(NCSound.Tick);
            }
        }
        else
        {
            _shownCountdown = -1;
        }

        if (ready == false)
        {
            return;
        }

        _dominanceA.Show(session.DominancePercent(0), session.Dominance[0] / NCSession.WinDominance);
        _dominanceB.Show(session.DominancePercent(1), session.Dominance[1] / NCSession.WinDominance);

        NCZone owner = NCZone.Instance;
        bool zoneReady = owner != null && owner.Object != null && owner.Object.IsValid;
        // 값이 바뀔 때만 글자를 새로 만든다.
        bool onHold = zoneReady && session.IsOnHold(owner.Owner); // 추가 시간: 99%에서 멈춤
        int labelKey = zoneReady
            ? (((((int)session.Zone * 3 + owner.Owner + 1) * 3 + owner.CaptureTeam + 1) * 2 + (owner.Capture > 0f ? 1 : 0)) * 2 + (owner.Overtime ? 1 : 0)) * 2 + (onHold ? 1 : 0)
            : -1 - (int)session.Zone;
        if (labelKey != _shownZoneKey)
        {
            _shownZoneKey = labelKey;
            _zoneText.text = zoneReady ? ZoneLabel(session.Zone, owner, onHold) : ZoneLabel(session.Zone);
        }

        int zone = (int)session.Zone;
        Color color = session.Zone == NCZoneState.Contested ? NCStyle.Danger
            : zoneReady && owner.Owner >= 0 ? NCStyle.TeamColor(owner.Owner) : NCSession.ZoneColor(session.Zone);
        if (zoneReady && (owner.Overtime || onHold))
        {
            color = Color.Lerp(color, NCStyle.Danger, Mathf.PingPong(Time.time * 3f, 1f) * 0.6f);
        }

        // 빼앗는 중이면 게이지 바를 보이고 글자는 바 위에서 흰색으로(2026-12-08: 퍼센트 대신 바)
        if (_captureBar.Tick(zoneReady ? owner : null, session.Zone == NCZoneState.Contested))
        {
            color = NCStyle.Text;
        }

        _zoneText.color = color;

        if (zone != _shownZone)
        {
            bool first = _shownZone < 0;
            _shownZone = zone;

            if (first == false && session.IsPlaying)
            {
                NCUi.PlaySound(NCSound.Tick);
            }
        }

        int possessKey = 0;
        foreach (NCGhost ghost in NCGhost.All)
        {
            if (ghost.Object != null && ghost.Object.IsValid && ghost.IsPossessed)
            {
                possessKey += (Mathf.CeilToInt(ghost.LifeRemaining) + 1) * (ghost.Team == 0 ? 1 : 1000);
            }
        }

        if (possessKey != _shownPossessKey)
        {
            _shownPossessKey = possessKey;
            _possessText.text = PossessLabel();
        }
    }

    /// <summary>조작 안내 표시를 뒤집는다(H키).</summary>
    public void ToggleControls() => _showControls = _showControls == false;

    public bool ControlsShown => _view != null && _view.Controls.activeSelf;

    private static string ZoneLabel(NCZoneState zone)
    {
        switch (zone)
        {
            case NCZoneState.TeamA: return $"{NCStyle.TeamName(0)} 점령 중";
            case NCZoneState.TeamB: return $"{NCStyle.TeamName(1)} 점령 중";
            case NCZoneState.Contested: return "대치 중";
            default: return "중립";
        }
    }

    /// <summary>"1팀 구역 · 2팀 빼앗는 중 40%", "대치 중", "연장전 · …" (2026-12-08).</summary>
    private static string ZoneLabel(NCZoneState zone, NCZone owner, bool onHold)
    {
        string text;
        if (zone == NCZoneState.Contested)
        {
            text = owner.Owner >= 0 ? $"{NCStyle.TeamName(owner.Owner)} 구역 · 대치 중" : "대치 중";
        }
        else if (owner.CaptureTeam >= 0 && owner.Capture > 0f)
        {
            string verb = owner.Owner >= 0 ? "빼앗는 중" : "점령 중";
            text = owner.Owner >= 0
                ? $"{NCStyle.TeamName(owner.Owner)} 구역 · {NCStyle.TeamName(owner.CaptureTeam)} {verb}"
                : $"{NCStyle.TeamName(owner.CaptureTeam)} {verb}";
        }
        else
        {
            text = owner.Owner >= 0 ? $"{NCStyle.TeamName(owner.Owner)} 구역" : "중립 구역";
        }

        if (onHold) text = "추가 시간 · " + text;
        return owner.Overtime ? "연장전 · " + text : text;
    }

    /// <summary>빙의 유령 남은 시간(팀마다). 없으면 빈 줄.</summary>
    private static string PossessLabel()
    {
        string text = "";
        foreach (NCGhost ghost in NCGhost.All)
        {
            if (ghost.Object == null || ghost.Object.IsValid == false || ghost.IsPossessed == false)
            {
                continue;
            }

            text += (text.Length > 0 ? "   " : "") + $"{NCStyle.TeamName(ghost.Team)} 빙의 {Mathf.CeilToInt(ghost.LifeRemaining)}초";
        }

        return text;
    }

    private void DetectEvents(NCSession session, bool playing)
    {
        if (playing && _wasPlaying == false)
        {
            ShowMessage("중앙을 차지하세요!", NCStyle.Brass, "구역 주인 팀만 지배율이 오릅니다");
        }

        foreach (NCGhostCamp camp in NCGhostCamp.All)
        {
            if (camp.Object == null || camp.Object.IsValid == false)
            {
                continue;
            }

            int rewards = camp.RewardCount;
            if (playing && _seenRewards.TryGetValue(camp, out int seen) && rewards > seen)
            {
                string who = $"{camp.RewardSlot + 1}P";
                bool mine = NCPlayer.Local != null && NCPlayer.Local.Slot == camp.RewardSlot;
                ShowMessage(mine ? RewardMessage(camp.Type) : $"{who} {RewardName(camp.Type)} 획득", NCStyle.ShotOvercharge);
                NCUi.PlaySound(NCSound.Reward);
            }

            _seenRewards[camp] = rewards;

            bool active = camp.IsActive;
            bool wasActive = _seenActive.TryGetValue(camp, out bool was) && was;
            // 유령 이벤트 모드의 등장은 GhostSpawnPanel(NCGhostEventAlert)이 알린다.
            if (playing && _wasPlaying && active && wasActive == false && _seenActive.ContainsKey(camp)
                && NCBalance.Get.ghostEventMode == false)
            {
                ShowMessage($"유령 등장 · {GhostLabel(camp.Type)}", NCStyle.GhostTelegraph);
            }

            // 유령 이벤트: 무리를 전멸시킨 팀이 빙의 유령을 얻는다. 상대 팀이 깎아 둔 무리를 막타로 가져가면 "가로챔!"(2026-12-08).
            int clears = camp.ClearCount;
            if (playing && _seenClears.TryGetValue(camp, out int seenClears) && clears > seenClears)
            {
                int team = camp.ClearTeam;
                bool ours = NCPlayer.Local == null || NCPlayer.Local.Team == team;
                string who = NCStyle.TeamName(team);
                string text = camp.ClearStolen
                    ? $"가로챔! {who} 빙의 획득"
                    : $"{who} 유령 무리 전멸 · 빙의 {NCBalance.Get.possessSeconds:0}초";
                ShowMessage(text, ours ? NCStyle.TeamColor(team) : NCStyle.Danger);
                NCUi.PlaySound(NCSound.Reward);
            }

            _seenClears[camp] = clears;
            _seenActive[camp] = active;
        }

        // 중앙 주인 교체·연장전 알림
        NCZone zone = NCZone.Instance;
        if (zone != null && zone.Object != null && zone.Object.IsValid)
        {
            if (playing && _seenFlips >= 0 && zone.FlipCount > _seenFlips && zone.Owner >= 0)
            {
                bool ours = NCPlayer.Local == null || NCPlayer.Local.Team == zone.Owner;
                ShowMessage(ours ? "중앙을 차지했습니다!" : $"{NCStyle.TeamSubject(zone.Owner)} 중앙을 빼앗았습니다", ours ? NCStyle.TeamColor(zone.Owner) : NCStyle.Danger);
                NCUi.PlaySound(NCSound.Tick);
            }

            if (playing && zone.Overtime && _seenOvertime == false)
            {
                ShowMessage("연장전!", NCStyle.Danger, "지고 있는 팀이 구역에 있으면 계속");
                NCUi.PlaySound(NCSound.Reward);
            }

            _seenFlips = zone.FlipCount;
            _seenOvertime = zone.Overtime;
        }

        _ghostAlert.Tick(session, playing); // 예고·등장 패널(UI_Entry 안의 아트 패널)
        _wasPlaying = playing;
    }

    public static string RewardName(NCGhostType type)
    {
        switch (type)
        {
            case NCGhostType.Fast: return "이동 속도";
            case NCGhostType.Tank: return "최대 체력";
            default: return "과충전";
        }
    }

    private static string RewardMessage(NCGhostType type)
    {
        NCBalance balance = NCBalance.Get;
        switch (type)
        {
            case NCGhostType.Fast: return $"이동 속도 +{Mathf.RoundToInt((balance.speedRewardMultiplier - 1f) * 100f)}% · {balance.speedRewardSeconds:0}초";
            case NCGhostType.Tank: return $"최대 체력 +{balance.healthRewardAmount} · {balance.healthRewardSeconds:0}초";
            default: return "과충전 획득 · Q로 사용";
        }
    }

    public static string GhostLabel(NCGhostType type)
    {
        switch (type)
        {
            case NCGhostType.Fast: return "빠른 유령";
            case NCGhostType.Tank: return "탱커 유령";
            default: return "기본 유령";
        }
    }

    private void ShowMessage(string text, Color accent)
    {
        ShowMessage(text, accent, null);
    }

    /// <summary>한 줄로 두고, 칸보다 길면 글자를 줄인다(최대는 지금 크기, 최소 60%).</summary>
    private static void FitOneLine(TextMeshProUGUI text)
    {
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.enableAutoSizing = true;
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = text.fontSize * 0.6f;
    }

    /// <summary>
    /// 알림을 띄운다. 앞 알림이 messageMinSeconds도 안 보였으면 줄을 세웠다가 이어서 띄운다.
    /// follow가 있으면 이 알림 뒤에 같은 색으로 이어서 띄운다(칸에 한 줄씩 들어가게).
    /// </summary>
    private void ShowMessage(string text, Color accent, string follow)
    {
        bool busy = Time.time < _messageUntil && Time.time - _messageShownAt < NCBalance.Get.messageMinSeconds;
        if (busy || _pendingMessages.Count > 0)
        {
            Enqueue(text, accent);
        }
        else
        {
            DisplayMessage(text, accent);
        }

        if (follow != null)
        {
            Enqueue(follow, accent);
        }
    }

    private void Enqueue(string text, Color accent)
    {
        if (_pendingMessages.Count < MaxPendingMessages)
        {
            _pendingMessages.Enqueue(new KeyValuePair<string, Color>(text, accent));
        }
    }

    private void DisplayMessage(string text, Color accent)
    {
        _messageText.text = text;
        _messageAccent.color = accent;
        _messageShownAt = Time.time;
        _messageUntil = Time.time + NCBalance.Get.messageSeconds;
    }

    // ───────── 지배율 ─────────

    /// <summary>
    /// 아트 프리팹의 지배율 바. 채움 이미지는 Sliced라 폭을 비율만큼 줄인다.
    /// 앵커·피벗은 아트가 정한 대로 두므로 바는 가운데 쪽 끝에서부터 찬다.
    /// </summary>
    private class DominanceBar
    {
        private readonly TextMeshProUGUI _name; // "1P" 글자(아트). 2:2면 "1팀"
        private readonly int _slot;
        private int _shownTeamSize = -1;
        private readonly TextMeshProUGUI _text;
        private readonly RectTransform _fill;
        private readonly Image _fillImage;
        private readonly float _width;
        private int _shown = -1;

        public DominanceBar(NCEntryView view, int slot)
        {
            _slot = slot;
            _name = view.SideName(slot);
            _text = view.DominanceText(slot);
            _fill = view.DominanceFill(slot);

            if (_fill != null)
            {
                _width = _fill.sizeDelta.x;
                _fillImage = _fill.GetComponent<Image>();
            }

            Show(0, 0f); // 프리팹은 가득 찬 상태로 그려져 있다
        }

        public void Show(int percent, float ratio)
        {
            int teamSize = NCBalance.Get.teamSize; // 방마다 같지만 시험 중 바뀔 수 있어 바뀔 때만 다시 쓴다
            if (_name != null && teamSize != _shownTeamSize)
            {
                _shownTeamSize = teamSize;
                _name.text = NCStyle.TeamName(_slot);
            }

            if (_text != null && percent != _shown)
            {
                _shown = percent;
                _text.text = $"{percent}%";
            }

            if (_fill == null)
            {
                return;
            }

            ratio = Mathf.Clamp01(ratio);
            _fill.sizeDelta = new Vector2(_width * ratio, _fill.sizeDelta.y);

            if (_fillImage != null)
            {
                _fillImage.enabled = ratio > 0.001f;
            }
        }
    }
}
