using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 결과 화면. 아트 프리팹 UI_Result(Resources/UI/Scenes)에 값만 채운다.
///  - 승리·패배·무승부(각자 기준)와 한 줄 설명, 1P·2P 통계(지배율·처치·사망·유령 소탕·점령지 체류·명중률), 남은 시간
///  - [대기실로]는 호스트만 누를 수 있다(참가자에게는 "호스트 대기 중"). [나가기]는 둘 다.
/// 켜질 때 프리팹의 Animator가 결과 연출을 처음부터 재생한다(DisableAnimatorOnEnd).
/// </summary>
public class NCResultScreen
{
    private const string ResultPath = "UI/Scenes/UI_Result";

    private readonly NCResultView _view;
    private bool _shown;

    public NCResultScreen(RectTransform canvas)
    {
        _view = NCUiKit.InstantiateView<NCResultView>(ResultPath, canvas);
        if (_view == null)
        {
            return;
        }

        _view.ReplayButton.onClick.AddListener(() => NCSession.Instance?.RequestRetry());
        _view.ExitButton.onClick.AddListener(() => NCLauncher.Instance?.Leave());
    }

    public void SetVisible(bool visible)
    {
        if (_view == null)
        {
            return;
        }

        GameObject root = _view.gameObject;
        if (root.activeSelf != visible)
        {
            _shown = false;
            if (visible)
            {
                root.transform.SetAsLastSibling();
            }

            root.SetActive(visible);
        }
    }

    public void Tick(NCSession session, NCLauncher launcher)
    {
        if (_view == null || _shown)
        {
            return; // 결과는 한 번 확정되면 바뀌지 않는다.
        }

        _shown = true;
        NCPlayer me = NCPlayer.Local;
        bool draw = session.WinnerTeam < 0;
        bool win = draw == false && me != null && me.Team == session.WinnerTeam;
        Color tone = draw ? NCStyle.Brass : (win ? NCStyle.Success : NCStyle.Danger);

        _view.Title.text = draw ? "무승부" : (win ? "승리" : "패배");
        _view.Title.color = tone;
        _view.Subtitle.text = Subtitle(session.Cause, draw, win);

        // 시간 종료는 소수 차이로도 승부가 나므로 자세히 보여 준다.
        bool precise = session.Cause == NCEndCause.TimeUp || session.Cause == NCEndCause.Draw || session.Cause == NCEndCause.Overtime;
        // 카드 2장 = 팀 2개. 1:1이면 팀 = 슬롯이라 개인 기록 그대로, 2:2면 팀원 합계(지배율은 팀 값).
        int maxPlayers = NCBalance.Get.MaxPlayers;
        for (int team = 0; team < 2; team++)
        {
            int kills = 0, deaths = 0, clears = 0, shots = 0, hits = 0;
            float zone = 0f;
            for (int slot = team; slot < maxPlayers; slot += 2)
            {
                kills += session.Kills[slot];
                deaths += session.Deaths[slot];
                clears += session.GhostClears[slot];
                shots += session.Shots[slot];
                hits += session.Hits[slot];
                zone += session.ZoneSeconds[slot];
            }

            bool mine = me != null && me.Team == team;
            string dominance = DominanceLabel(session, team, precise);

            Set(_view.PlayerIndex, team, NCStyle.TeamName(team) + (mine ? "<size=60%> (나)</size>" : ""));
            SetPortrait(team, draw == false && team != session.WinnerTeam);
            Set(_view.CapturePercent, team, dominance);
            Set(_view.ControlRate, team, dominance);
            Set(_view.Kills, team, kills.ToString());
            Set(_view.Deaths, team, deaths.ToString());
            Set(_view.GhostKills, team, clears.ToString());
            Set(_view.ZoneTime, team, NCMath.FormatClock(Mathf.Floor(zone)));
            Set(_view.HitRate, team, shots > 0
                ? $"{Mathf.FloorToInt(100f * hits / shots)}%"
                : "-");
        }

        if (_view.Time != null)
        {
            _view.Time.text = NCMath.FormatClock(session.RemainingSeconds);
        }

        bool isHost = session.Runner != null && session.Runner.IsServer;
        _view.ReplayButton.interactable = isHost;
        if (_view.ReplayLabel != null)
        {
            _view.ReplayLabel.text = isHost ? "대기실로" : "호스트 대기 중";
        }

        NCUi.PlaySound(draw ? NCSound.Tick : (win ? NCSound.Win : NCSound.Lose));
    }

    private static string Subtitle(NCEndCause cause, bool draw, bool win)
    {
        if (cause == NCEndCause.OpponentLeft)
        {
            return "상대가 저택을 떠났습니다";
        }

        if (draw)
        {
            return "연장전 끝까지 승부가 나지 않았습니다";
        }

        string reason = cause == NCEndCause.Dominance ? "지배율 100%" : cause == NCEndCause.Overtime ? "연장전 끝에 지배율 우세" : "시간 종료 · 지배율 우세";
        return win ? $"새로운 저택의 주인이 되었습니다 ({reason})" : $"저택을 빼앗겼습니다 ({reason})";
    }

    /// <summary>카드 캐릭터 그림: 진 슬롯은 Loss, 이긴 슬롯·무승부는 Win.</summary>
    private void SetPortrait(int slot, bool lost)
    {
        Image[] images = _view.PlayerImage;
        Sprite[] sprites = lost ? _view.LossSprite : _view.WinSprite;
        if (images == null || slot >= images.Length || images[slot] == null
            || sprites == null || slot >= sprites.Length || sprites[slot] == null)
        {
            return;
        }

        images[slot].sprite = sprites[slot];
    }

    private static void Set(TMPro.TextMeshProUGUI[] texts, int slot, string value)
    {
        if (texts != null && slot < texts.Length && texts[slot] != null)
        {
            texts[slot].text = value;
        }
    }

    private static string DominanceLabel(NCSession session, int slot, bool precise)
    {
        return precise
            ? $"{Mathf.Floor(session.Dominance[slot] * 100f) / 100f:0.00}%"
            : $"{session.DominancePercent(slot)}%";
    }
}
