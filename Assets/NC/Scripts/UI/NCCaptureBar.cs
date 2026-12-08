using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 점령 진행 게이지(내 화면만, 2026-12-08): 시간 칸 아래 가로 바. 퍼센트 글자 대신 바가 빼앗는 팀 색으로 왼쪽부터 찬다.
/// 배경은 구역 주인 팀 색(어둡게), 주인이 없으면 기본 바 배경. 대치 중(진행 정지)이면 채움이 흰색 쪽으로 깜빡인다.
/// NCZone(Capture·CaptureTeam·Owner)만 읽는다(판정 아님). 점령 상태 글자는 NCHud가 이 바 위에 겹쳐 쓴다.
/// </summary>
public class NCCaptureBar
{
    private const float FollowSpeed = 2f;       // 화면 채움이 실제 진행을 따라가는 속도(초당 비율)
    private const float OwnerBackDarken = 0.35f; // 주인 팀 색을 이만큼 밝기로 어둡게 깐다
    private const float BlinkSpeed = 4f;        // 대치 중 깜빡임

    private readonly GameObject _root;
    private readonly Image _back;
    private readonly Image _fill;
    private float _shown;

    public NCCaptureBar(Transform parent, Vector2 position, Vector2 size)
    {
        _fill = NCUiKit.NewBar("CaptureBar", parent, NCStyle.P1, out RectTransform back);
        NCUiKit.Place(back, new Vector2(0.5f, 0f), position, size);
        _back = back.GetComponent<Image>();
        _root = back.gameObject;
        _root.SetActive(false);
    }

    /// <summary>빼앗는 중이면 바를 보이고 채운다. 보이는지를 돌려준다.</summary>
    public bool Tick(NCZone zone, bool contested)
    {
        bool capturing = zone != null && zone.Object != null && zone.Object.IsValid && zone.CaptureTeam >= 0 && zone.Capture > 0f;
        if (capturing == false)
        {
            _shown = 0f;
            if (_root.activeSelf) _root.SetActive(false);
            return false;
        }

        if (_root.activeSelf == false)
        {
            _root.SetActive(true);
        }

        _shown = Mathf.MoveTowards(_shown, Mathf.Clamp01(zone.Capture), Time.deltaTime * FollowSpeed);
        NCUiKit.SetBar(_fill, _shown);

        Color fill = NCStyle.TeamColor(zone.CaptureTeam);
        if (contested)
        {
            fill = Color.Lerp(fill, NCStyle.Text, Mathf.PingPong(Time.time * BlinkSpeed, 1f) * 0.6f);
        }

        _fill.color = fill;

        Color back = NCStyle.BarBack;
        if (zone.Owner >= 0)
        {
            Color owner = NCStyle.TeamColor(zone.Owner) * OwnerBackDarken;
            back = new Color(owner.r, owner.g, owner.b, NCStyle.BarBack.a);
        }

        _back.color = back;
        return true;
    }
}
