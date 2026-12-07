using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 미니맵(오른쪽 상단, 위 = 북쪽). 맵 윤곽 위에 유령 캠프·내 위치만 표시한다.
/// 상대 위치와 점령 상태·범위는 표시하지 않는다(점령 상태는 HUD 상태 줄과 바닥 원이 보여 준다).
/// 화면을 가리지 않게 평소엔 숨기고 Tab을 누르고 있는 동안만 화면 중앙에 크게 보인다(2026-12-07). 계산은 늘 해 두어 누르는 즉시 최신 상태가 나온다.
/// 안쪽 배치는 기준 크기(MaxWidth×MaxHeight)로 계산하고 패널 전체를 ShownScale배로 키운다(칸·글자 비율 유지, TMP라 선명).
/// </summary>
public class NCMinimap
{
    private const float MaxWidth = 380f;
    private const float MaxHeight = 230f;
    private const float ShownScale = 2.4f; // 화면에 보이는 배율(지도 약 912×552)
    private const UnityEngine.InputSystem.Key ShowKey = UnityEngine.InputSystem.Key.Tab; // 누르고 있는 동안 표시

    private readonly RectTransform _panel;
    private readonly CanvasGroup _group;
    private readonly RectTransform _content;
    private readonly RawImage _map;
    private readonly List<CampMark> _camps = new List<CampMark>();
    private Image _me;
    private Image _meDot;
    private Bounds _bounds;
    private bool _ready;

    public NCMinimap(RectTransform root)
    {
        _panel = NCUiKit.NewPanel("Minimap", root, deep: true);
        NCUiKit.Place(_panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MaxWidth + 16f, MaxHeight + 16f));
        _panel.pivot = new Vector2(0.5f, 0.5f);
        _panel.localScale = Vector3.one * ShownScale;
        Image back = _panel.GetComponent<Image>();
        Color opaque = back.color;
        opaque.a = 1f; // 화면 중앙에 크게 띄울 때 뒤의 머리 위 표시·화살표가 비치지 않게
        back.color = opaque;
        _panel.Find("Frame").GetComponent<Image>().color = NCStyle.Brass;
        _group = _panel.gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;

        _content = NCUiKit.NewRect("Content", _panel);
        NCUiKit.Place(_content, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MaxWidth, MaxHeight));

        GameObject mapObject = new GameObject("Map", typeof(RectTransform));
        mapObject.transform.SetParent(_content, false);
        _map = mapObject.AddComponent<RawImage>();
        _map.raycastTarget = false;
        _map.color = new Color(1f, 0.92f, 0.82f, 1f); // 불투명: 화면 중앙에 크게 띄울 때 뒤의 표시가 비치지 않게
        NCUiKit.Stretch(_map.rectTransform);
    }

    private void TryInit(NCSession session)
    {
        if (_ready || NCMapSnapshot.IsReady == false || session == null)
        {
            return;
        }

        _ready = true;
        _bounds = NCMapSnapshot.Bounds;
        _map.texture = NCMapSnapshot.Texture;

        float aspect = _bounds.size.x / Mathf.Max(0.01f, _bounds.size.z);
        Vector2 size = aspect >= MaxWidth / MaxHeight
            ? new Vector2(MaxWidth, MaxWidth / aspect)
            : new Vector2(MaxHeight * aspect, MaxHeight);

        _content.sizeDelta = size;
        _panel.sizeDelta = size + new Vector2(16f, 16f);

        foreach (NCGhostCamp camp in NCGhostCamp.All)
        {
            _camps.Add(new CampMark(_content, camp, this));
        }

        _me = NCUiKit.NewImage("Me", _content, NCUiKit.CircleSprite, Color.white);
        NCUiKit.Place(_me.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 14f);
        _meDot = NCUiKit.NewImage("Dot", _me.rectTransform, NCUiKit.CircleSprite, NCStyle.P1);
        NCUiKit.Place(_meDot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 10f);
    }

    private Vector2 ToMap(Vector3 world)
    {
        Vector2 size = _content.rect.size;
        float u = (world.x - _bounds.min.x) / Mathf.Max(0.01f, _bounds.size.x);
        float v = (world.z - _bounds.min.z) / Mathf.Max(0.01f, _bounds.size.z);
        return new Vector2((u - 0.5f) * size.x, (v - 0.5f) * size.y);
    }

    private Vector2 ToMapSize(Vector3 worldSize)
    {
        Vector2 size = _content.rect.size;
        return new Vector2(worldSize.x / _bounds.size.x * size.x, worldSize.z / _bounds.size.z * size.y);
    }

    public void Tick(NCPlayer me, NCSession session)
    {
        UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
        bool show = keyboard != null && keyboard[ShowKey].isPressed && NCUi.InputBlocked == false;
        _group.alpha = show ? 1f : 0f;

        TryInit(session);
        if (_ready == false)
        {
            return;
        }

        bool sessionValid = session != null && session.Object != null && session.Object.IsValid && session.IsPlaying;
        NCGhostCamp eventCamp = sessionValid && NCBalance.Get.ghostEventMode ? session.EventCampObject : null;
        bool warning = eventCamp != null && session.EventPhase == NCEventPhase.Warning;
        int seconds = warning ? Mathf.CeilToInt(session.EventRemaining) : 0;

        foreach (CampMark camp in _camps)
        {
            camp.Tick(eventCamp, warning, seconds);
        }

        bool valid = me != null && me.Object != null && me.Object.IsValid;
        _me.gameObject.SetActive(valid);

        if (valid)
        {
            _me.rectTransform.anchoredPosition = ToMap(me.transform.position);
            _meDot.color = me.SlotColor;
        }
    }

    private class CampMark
    {
        // 연출 상수
        private const float TextSize = 16f;
        private const float OutlineWidth = 0.3f;
        private const float WarnFillMin = 0.35f;   // 예고 중 빨간 면 맥박(투명도)
        private const float WarnFillMax = 0.75f;
        private const float WarnPulseSpeed = 2.2f;
        private const float ActiveFill = 0.5f;     // 등장 중 빨간 면

        private readonly NCGhostCamp _camp;
        private readonly Image _fill;
        private readonly Image _frame;
        private readonly TextMeshProUGUI _text;
        private string _shown;

        public CampMark(RectTransform parent, NCGhostCamp camp, NCMinimap map)
        {
            _camp = camp;
            Bounds b = camp.AreaBounds;
            RectTransform rect = NCUiKit.NewRect("Camp", parent);
            NCUiKit.Place(rect, new Vector2(0.5f, 0.5f), map.ToMap(b.center), map.ToMapSize(b.size));
            _fill = NCUiKit.NewImage("Fill", rect, NCUiKit.RoundSprite, Color.clear);
            NCUiKit.Stretch(_fill.rectTransform);
            _frame = NCUiKit.NewImage("Frame", rect, NCUiKit.FrameSprite, NCStyle.BrassDim);
            NCUiKit.Stretch(_frame.rectTransform);
            _text = NCUiKit.NewText("Text", rect, "", TextSize, NCStyle.Text, style: FontStyles.Bold);
            _text.outlineWidth = OutlineWidth;
            _text.outlineColor = Color.black;
            NCUiKit.Stretch(_text.rectTransform);
        }

        /// <summary>eventCamp: 유령 이벤트 중인 캠프. 예고 중이면 빨간 면이 맥박치며 방 이름·남은 초, 등장 중이면 방 이름·종류·마리.</summary>
        public void Tick(NCGhostCamp eventCamp, bool warning, int seconds)
        {
            if (_camp == null || _camp.Object == null || _camp.Object.IsValid == false)
            {
                return;
            }

            bool isEvent = eventCamp == _camp;
            bool warned = isEvent && warning && _camp.IsActive == false;
            bool active = _camp.IsActive;
            string type = NCHud.GhostLabel(_camp.Type).Replace(" 유령", "");

            string text = warned ? $"{_camp.Label}\n{seconds}초"
                : active ? $"{_camp.Label}\n{type} {_camp.AliveCount}"
                : "";
            if (text != _shown)
            {
                _shown = text;
                _text.text = text;
            }

            Color fill = NCStyle.GhostTelegraph;
            if (warned)
            {
                fill.a = Mathf.Lerp(WarnFillMin, WarnFillMax, Mathf.PingPong(Time.time * WarnPulseSpeed, 1f));
            }
            else
            {
                fill.a = active ? ActiveFill : 0f;
            }

            _fill.color = fill;
            _frame.color = warned || active ? NCStyle.GhostTelegraph : NCStyle.BrassDim;
        }
    }
}
