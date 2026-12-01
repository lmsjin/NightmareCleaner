using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 플레이어 한 명의 머리 위 표시. 체력바와 탄창은 아트 프리팹 UI_PlayerOverlayHud(Resources/UI/Scenes)에 값만 채운다.
/// 체력바는 모두에게, 탄창·재장전·대쉬 대기는 자기 것만 보여 준다(재장전·대쉬 바는 코드로 만든 것).
/// 상대는 카메라에서 벽에 가려지면 숨긴다(위치를 알려 주지 않기 위해).
/// 카메라가 움직인 뒤(LateUpdate)에 Tick을 불러야 흔들리지 않는다.
/// </summary>
public class NCOverhead
{
    private const string OverlayPath = "UI/Scenes/UI_PlayerOverlayHud";

    private const float HeadHeight = 2.15f; // 머리 위 기준점(발에서부터)
    private const float FaceHeight = 1.7f;
    private const float ChestHeight = 1f;
    private const float LowHpRatio = 0.3f;

    private static readonly Vector2 ThinBarSize = new Vector2(150f, 10f);
    private const float OverlayY = 44f;   // 프리팹 중심(=체력바 중심, 높이 35). 탄창 패널은 그 위에 있다
    private const float ReloadY = 17f;    // 체력바 바로 아래
    private const float DashY = 5f;

    private readonly int _slot;
    private readonly RectTransform _canvas;
    private readonly RectTransform _root;
    private readonly NCOverlayHudView _view;
    private readonly Color _hpColor;
    private readonly Color _ammoColor;
    private readonly Image _reloadFill;
    private readonly RectTransform _reloadBar;
    private readonly Image _dashFill;
    private readonly RectTransform _dashBar;

    // 값이 바뀔 때만 글자를 새로 만든다.
    private int _shownAmmo = int.MinValue;
    private int _shownMagazine = -1;

    public NCOverhead(RectTransform parent, int slot)
    {
        _slot = slot;
        _canvas = parent;
        _root = NCUiKit.NewRect("Overhead" + slot, parent);
        NCUiKit.Place(_root, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        _view = NCUiKit.InstantiateWidget<NCOverlayHudView>(OverlayPath, _root);
        if (_view != null)
        {
            RectTransform rect = (RectTransform)_view.transform;
            rect.anchoredPosition = new Vector2(0f, OverlayY);
            _view.HpBar.minValue = 0f;
            _view.HpBar.maxValue = 1f;
            _hpColor = _view.HpFill != null ? _view.HpFill.color : Color.white;
            _ammoColor = _view.RemainingCount != null ? _view.RemainingCount.color : Color.white;
        }

        _reloadFill = NCUiKit.NewBar("Reload", _root, NCStyle.Text, out _reloadBar);
        NCUiKit.Place(_reloadBar, new Vector2(0.5f, 0.5f), new Vector2(0f, ReloadY), ThinBarSize);

        // 대쉬 대기(대기 중에만)
        _dashFill = NCUiKit.NewBar("Dash", _root, NCStyle.Success, out _dashBar);
        NCUiKit.Place(_dashBar, new Vector2(0.5f, 0.5f), new Vector2(0f, DashY), ThinBarSize);
    }

    public void Tick()
    {
        NCPlayer player = NCPlayer.FindBySlot(_slot);
        Camera cam = Camera.main;

        bool show = player != null && player.Object != null && player.Object.IsValid && cam != null
                    && player.Health.IsDown == false;
        bool mine = show && player == NCPlayer.Local;

        if (show && mine == false)
        {
            show = IsVisible(cam.transform.position, player.transform.position);
        }

        if (Follow(_root, _canvas, cam, show, show ? player.transform.position + Vector3.up * HeadHeight : Vector3.zero) == false)
        {
            return;
        }

        ShowDash(player, mine);
        ShowHealth(player.Health);
        ShowAmmo(player.Gun, mine);
    }

    /// <summary>월드 지점의 화면 위치로 옮긴다. 보이지 않으면 숨기고 false.</summary>
    public static bool Follow(RectTransform root, RectTransform canvas, Camera cam, bool show, Vector3 world)
    {
        Vector3 screen = show ? cam.WorldToScreenPoint(world) : Vector3.zero;
        show = show && screen.z > 0f;

        if (root.gameObject.activeSelf != show)
        {
            root.gameObject.SetActive(show);
        }

        if (show)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out Vector2 local);
            root.anchoredPosition = local;
        }

        return show;
    }

    /// <summary>머리나 가슴이 벽에 가리지 않고 카메라에 보이는지.</summary>
    public static bool IsVisible(Vector3 eye, Vector3 feet)
    {
        return IsClear(eye, feet + Vector3.up * FaceHeight) || IsClear(eye, feet + Vector3.up * ChestHeight);
    }

    private static bool IsClear(Vector3 eye, Vector3 point)
    {
        Vector3 to = point - eye;
        float distance = to.magnitude;
        return NCBulletSystem.WallDistance(eye, to / distance, distance, 0f) >= distance;
    }

    private void ShowDash(NCPlayer player, bool mine)
    {
        float ratio = player.DashReadyRatio;
        bool waiting = mine && ratio < 1f;

        if (_dashBar.gameObject.activeSelf != waiting)
        {
            _dashBar.gameObject.SetActive(waiting);
        }

        if (waiting)
        {
            NCUiKit.SetBar(_dashFill, ratio);
        }
    }

    private void ShowHealth(NCHealth health)
    {
        if (_view == null)
        {
            return;
        }

        float ratio = health.Ratio;
        _view.HpBar.SetValueWithoutNotify(ratio);
        if (_view.HpFill != null)
        {
            _view.HpFill.color = ratio <= LowHpRatio ? NCStyle.Danger : _hpColor;
        }
    }

    private void ShowAmmo(NCGun gun, bool mine)
    {
        if (_view != null && _view.BulletPanel != null && _view.BulletPanel.activeSelf != mine)
        {
            _view.BulletPanel.SetActive(mine);
        }

        bool reloading = mine && gun.IsReloading;
        if (_reloadBar.gameObject.activeSelf != reloading)
        {
            _reloadBar.gameObject.SetActive(reloading);
        }

        if (mine == false)
        {
            return;
        }

        NCUiKit.SetBar(_reloadFill, gun.ReloadRatio);

        if (_view == null)
        {
            return;
        }

        // 과충전 중에는 탄이 줄지 않으므로 남은 탄 숫자 색으로만 알린다.
        bool unlimited = gun.IsOvercharged;
        int ammo = unlimited ? -100 : gun.Ammo;
        if (ammo == _shownAmmo && gun.MagazineSize == _shownMagazine)
        {
            return;
        }

        _shownAmmo = ammo;
        _shownMagazine = gun.MagazineSize;
        if (_view.RemainingCount != null)
        {
            _view.RemainingCount.text = gun.Ammo.ToString();
            _view.RemainingCount.color = unlimited ? NCStyle.ShotOvercharge : (gun.Ammo == 0 ? NCStyle.Danger : _ammoColor);
        }

        if (_view.MaxCount != null)
        {
            _view.MaxCount.text = gun.MagazineSize.ToString();
        }
    }
}
