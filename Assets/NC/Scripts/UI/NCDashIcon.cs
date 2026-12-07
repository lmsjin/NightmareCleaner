using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 머리 위 체력바 옆 대쉬 아이콘(내 캐릭터만, 항상 표시). NCOverhead가 만들고 매 프레임 Show를 부른다.
/// 쓸 수 있으면 밝게, 대기 중이면 어두운 덮개가 시계 방향으로 걷히며 남은 초를 보여 주고, 다시 쓸 수 있게 되는 순간 잠깐 커진다.
/// 판정은 건드리지 않고 NCPlayer.DashReadyRatio만 읽는다.
/// </summary>
public class NCDashIcon
{
    private const string IconPath = "UI/Icon/mansion-clash-move-speed-up-512"; // 예전 이동 속도 보상 아이콘

    // 연출 상수
    private const float Size = 46f;
    private const float IconInset = 5f;
    private const float CoverAlpha = 0.55f;
    private const float CoolingIconAlpha = 0.55f;
    private const float TextSize = 22f;
    private const float PopSeconds = 0.22f;
    private const float PopScale = 0.3f;

    private readonly RectTransform _root;
    private readonly Image _icon;
    private readonly Image _cover;
    private readonly TextMeshProUGUI _seconds;
    private bool _wasCooling;
    private float _popLeft;
    private int _shownTenths = -1;

    public RectTransform Root => _root;

    public NCDashIcon(RectTransform parent, Vector2 position)
    {
        _root = NCUiKit.NewRect("DashIcon", parent);
        NCUiKit.Place(_root, new Vector2(0.5f, 0.5f), position, Vector2.one * Size);

        Image back = NCUiKit.NewImage("Back", _root, NCUiKit.CircleSprite, new Color(0.05f, 0.06f, 0.1f, 0.85f));
        NCUiKit.Stretch(back.rectTransform);

        _icon = NCUiKit.NewImage("Icon", _root, Resources.Load<Sprite>(IconPath), Color.white);
        _icon.preserveAspect = true;
        NCUiKit.Stretch(_icon.rectTransform, IconInset);

        _cover = NCUiKit.NewImage("Cover", _root, NCUiKit.CircleSprite, new Color(0f, 0f, 0f, CoverAlpha));
        _cover.type = Image.Type.Filled;
        _cover.fillMethod = Image.FillMethod.Radial360;
        _cover.fillOrigin = (int)Image.Origin360.Top;
        _cover.fillClockwise = false; // 남은 부분이 시계 방향으로 걷힌다
        NCUiKit.Stretch(_cover.rectTransform);

        _seconds = NCUiKit.NewText("Seconds", _root, "", TextSize, Color.white, style: FontStyles.Bold);
        _seconds.outlineWidth = 0.3f;
        _seconds.outlineColor = Color.black;
        NCUiKit.Stretch(_seconds.rectTransform);
    }

    public void Show(NCPlayer player, bool mine)
    {
        if (_root.gameObject.activeSelf != mine)
        {
            _root.gameObject.SetActive(mine);
        }

        if (mine == false)
        {
            return;
        }

        float ratio = player.DashReadyRatio;
        bool cooling = ratio < 1f;

        _cover.fillAmount = cooling ? 1f - ratio : 0f;
        _icon.color = new Color(1f, 1f, 1f, cooling ? CoolingIconAlpha : 1f);

        int tenths = cooling ? Mathf.CeilToInt((1f - ratio) * NCBalance.Get.dashCooldownSeconds * 10f) : 0;
        if (tenths != _shownTenths)
        {
            _shownTenths = tenths;
            _seconds.text = tenths <= 0 ? "" : tenths < 10 ? (tenths / 10f).ToString("0.0") : Mathf.CeilToInt(tenths / 10f).ToString();
        }

        // 다시 쓸 수 있게 되는 순간 잠깐 커진다.
        if (_wasCooling && cooling == false)
        {
            _popLeft = PopSeconds;
        }

        _wasCooling = cooling;
        _popLeft = Mathf.Max(0f, _popLeft - Time.deltaTime);
        _root.localScale = Vector3.one * (1f + PopScale * Mathf.Sin(Mathf.PI * (_popLeft / PopSeconds)));
    }
}
