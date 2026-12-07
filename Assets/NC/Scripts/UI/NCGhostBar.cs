using UnityEngine;

/// <summary>
/// 유령 머리 위 체력바(모든 화면). 아트 프리팹 UI_GhostOve0rlayHud(Resources/UI/Scenes)에 값만 채운다("현재 / 최대").
/// 벽에 가리면 숨긴다. 복귀 중에는 체력이 차오르므로 채움 색을 초록빛으로 섞는다.
/// </summary>
public class NCGhostBar
{
    private const string OverlayPath = "UI/Scenes/UI_GhostOve0rlayHud";
    private const float OverlayY = 14f;             // 머리 위 기준점에서 체력바 중심까지
    private const float ReturnTint = 0.6f;          // 복귀 중 초록 섞는 정도

    private readonly RectTransform _canvas;
    private readonly RectTransform _root;
    private readonly NCGhostOverlayHudView _view;
    private readonly Color _fillColor;
    private int _shownHp = -1;
    private int _shownMax = -1;

    public NCGhostBar(RectTransform parent)
    {
        _canvas = parent;
        _root = NCUiKit.NewRect("GhostBar", parent);
        _root.SetAsFirstSibling(); // 다른 HUD 뒤에 그린다.
        NCUiKit.Place(_root, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        _view = NCUiKit.InstantiateWidget<NCGhostOverlayHudView>(OverlayPath, _root);
        if (_view == null)
        {
            return;
        }

        ((RectTransform)_view.transform).anchoredPosition = new Vector2(0f, OverlayY);
        if (_view.HpBar != null)
        {
            _view.HpBar.minValue = 0f;
            _view.HpBar.maxValue = 1f;
        }

        _fillColor = _view.HpFill != null ? _view.HpFill.color : Color.white;
    }

    public void Tick(NCGhost ghost)
    {
        Camera cam = Camera.main;
        bool show = _view != null && ghost != null && ghost.Object != null && ghost.Object.IsValid && ghost.Hp > 0f && cam != null
                    && NCOverhead.IsVisible(cam.transform.position, ghost.transform.position);

        Vector3 top = show ? ghost.transform.position + Vector3.up * ghost.TopHeight : Vector3.zero;
        if (NCOverhead.Follow(_root, _canvas, cam, show, top) == false)
        {
            return;
        }

        if (_view.HpBar != null)
        {
            _view.HpBar.SetValueWithoutNotify(ghost.HpRatio);
        }

        if (_view.HpFill != null)
        {
            bool returning = ghost.State == NCGhostState.Return;
            _view.HpFill.color = returning ? Color.Lerp(_fillColor, NCStyle.Success, ReturnTint) : _fillColor;
        }

        int hp = Mathf.CeilToInt(ghost.Hp);
        if (hp != _shownHp && _view.CurrentHp != null)
        {
            _shownHp = hp;
            _view.CurrentHp.text = hp.ToString();
        }

        int max = Mathf.CeilToInt(ghost.MaxHp);
        if (max != _shownMax && _view.MaxHp != null)
        {
            _shownMax = max;
            _view.MaxHp.text = max.ToString();
        }
    }
}
