using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 유령 이벤트 알림(내 화면만, 네트워크 값만 읽는다).
///  - 패널: UI_Entry 안의 아트 패널. 예고 중 GhostWarningPanel("북동 방 | 12초", "탱커 1마리, 처치마다 지배율 +18%"),
///    무리가 남아 있는 동안 GhostSpawnPanel("북동 방에 유령 무리 등장 · 남은 1마리"). 켜질 때·테두리 깜빡임은 프리팹 Animator가 한다.
///  - 방향 표식: 내 캐릭터 둘레에서 이벤트 방 쪽을 가리키는 화살표와 방 이름·거리,
///    방이 화면에 충분히 보이면 그 방 위에 ▼ 표식, 그 방 안에 들어와 있으면 숨긴다. 카메라가 움직인 뒤(LateTick) 옮긴다.
/// NCHud가 만들고 Tick·LateTick을 부른다.
/// </summary>
public class NCGhostEventAlert
{
    // 방향 표식 배치 상수(판정과 무관)
    // 방향 표식은 화면 가장자리가 아니라 내 캐릭터 둘레(가로로 긴 타원, 캔버스 단위)를 돈다.
    // 가장자리에 붙이면 지배율 바·예고 패널·미니맵과 겹쳐서다.
    private const float OrbitRadiusX = 300f;      // 가로는 넓게: 대각선일 때 머리 위 체력·탄창 표시와 겹치지 않게
    private const float OrbitRadiusY = 230f;
    private const float TopReserve = 190f;        // 화면 위쪽 이만큼(캔버스 단위)은 시간·점령 상태 줄 자리라 표식을 그 아래로 내린다(2026-12-08)
    private const float ViewInset = 90f;          // 방 중심이 화면 가장자리에서 이만큼 안쪽에 보이면 방 위에 ▼ 표식
    private const float OnScreenLift = 70f;       // ▼ 표식을 방 중심보다 위로
    private const float FollowHeight = 1f;        // 캐릭터 기준점(가슴 높이)
    private const float PointerSize = 64f;
    private const float ArrowWidth = 26f;          // 원 바깥 화살표(가늘고 뾰족하게: 정삼각형이면 돌려도 방향이 안 보인다)
    private const float ArrowLength = 34f;
    private const float LabelSide = 100f;          // 방 이름·거리 글자는 원 옆(바깥쪽)에
    private const float OutlineWidth = 0.25f;

    private readonly RectTransform _canvas;
    private readonly NCGhostWarningPanelView _warningPanel; // 없으면 null(패널 없이 방향 표식만)
    private readonly NCGhostSpawnPanelView _spawnPanel;
    private readonly RectTransform _pointer;
    private readonly RectTransform _arrow;
    private readonly TextMeshProUGUI _pointerText;

    private NCGhostCamp _camp;          // 지금 알리는 캠프(없으면 숨김)
    private string _shownPointer = "";
    private int _seenKey = -1;          // 예고 순간을 한 번만 알리기 위한 (단계·캠프)

    // 값이 바뀔 때만 글자를 새로 넣는다.
    private int _shownWarningKey = -1;
    private int _shownSeconds = -1;
    private int _shownSpawnKey = -1;

    public NCGhostEventAlert(RectTransform canvas, NCGhostWarningPanelView warningPanel, NCGhostSpawnPanelView spawnPanel)
    {
        _canvas = canvas;
        _warningPanel = warningPanel;
        _spawnPanel = spawnPanel;
        SetActive(_warningPanel, false);
        SetActive(_spawnPanel, false);

        // 방향 표식(어두운 원 + 빨간 화살표 + 방 이름·거리)
        _pointer = NCUiKit.NewRect("GhostEventPointer", canvas);
        NCUiKit.Place(_pointer, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * PointerSize);
        Image disc = NCUiKit.NewImage("Disc", _pointer, NCUiKit.CircleSprite, new Color(0f, 0f, 0f, 0.65f));
        NCUiKit.Stretch(disc.rectTransform);
        Image ring = NCUiKit.NewImage("Ring", _pointer, NCUiKit.Ring(6), NCStyle.GhostTelegraph);
        NCUiKit.Stretch(ring.rectTransform);
        TextMeshProUGUI mark = NCUiKit.NewText("Mark", _pointer, "!", 36f, NCStyle.GhostTelegraph, style: FontStyles.Bold);
        NCUiKit.Stretch(mark.rectTransform);

        // 화살표는 원 바깥에서 방향을 가리킨다(나침반 바늘처럼). 가운데 축을 돌리면 화살표가 원 둘레를 돈다.
        _arrow = NCUiKit.NewRect("ArrowPivot", _pointer);
        NCUiKit.Place(_arrow, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image arrow = NCUiKit.NewImage("Arrow", _arrow, TriangleSprite, NCStyle.GhostTelegraph);
        NCUiKit.Place(arrow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, PointerSize * 0.5f + ArrowLength * 0.5f - 2f),
            new Vector2(ArrowWidth, ArrowLength));

        _pointerText = NCUiKit.NewText("Label", _pointer, "", 20f, NCStyle.Text, style: FontStyles.Bold);
        NCUiKit.Place(_pointerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(LabelSide, 0f), new Vector2(180f, 50f));
        _pointerText.outlineWidth = OutlineWidth;
        _pointerText.outlineColor = Color.black;
        _pointer.gameObject.SetActive(false);
    }

    public void Tick(NCSession session, bool playing)
    {
        _camp = null;
        if (playing == false)
        {
            _seenKey = -1; // 다음 경기 첫 예고도 알리도록
        }

        NCGhostCamp camp = playing && NCBalance.Get.ghostEventMode ? session.EventCampObject : null;
        bool warning = camp != null && session.EventPhase == NCEventPhase.Warning;
        bool active = camp != null && session.EventPhase == NCEventPhase.Active && camp.IsActive;
        if (warning || active)
        {
            _camp = camp;
        }

        SetActive(_warningPanel, warning);
        SetActive(_spawnPanel, active);

        if (warning)
        {
            ShowWarning(session, camp);
            Announce(1000 + session.EventCamp, NCSfxKind.GhostWarn);
        }
        else if (active)
        {
            ShowSpawn(session, camp);
            Announce(2000 + session.EventCamp, NCSfxKind.GhostSpawn);
        }
    }

    private void ShowWarning(NCSession session, NCGhostCamp camp)
    {
        if (_warningPanel == null)
        {
            return;
        }

        int seconds = Mathf.CeilToInt(session.EventRemaining);
        if (seconds != _shownSeconds && _warningPanel.Countdown != null)
        {
            _shownSeconds = seconds;
            _warningPanel.Countdown.text = seconds.ToString();
        }

        int key = session.EventCamp * 8 + (int)camp.Type;
        if (key == _shownWarningKey)
        {
            return;
        }

        _shownWarningKey = key;
        SetText(_warningPanel.Location, camp.Label + " 방");
        SetText(_warningPanel.GhostType, NCHud.GhostLabel(camp.Type) + " ");
        SetText(_warningPanel.GhostCount, NCBalance.Get.GetGhost(camp.Type).count.ToString());
        SetText(_warningPanel.DominanceBonus, NCBalance.Get.possessSeconds.ToString("0")); // "마리 · 전멸시킨 팀 빙의 N초"(2026-12-08)
    }

    private void ShowSpawn(NCSession session, NCGhostCamp camp)
    {
        if (_spawnPanel == null)
        {
            return;
        }

        int key = (session.EventCamp * 8 + (int)camp.Type) * 100 + camp.AliveCount;
        if (key == _shownSpawnKey)
        {
            return;
        }

        _shownSpawnKey = key;
        SetText(_spawnPanel.Location, camp.Label + " 방");
        SetText(_spawnPanel.Message, $"에 유령 무리 · 정전! 남은 {camp.AliveCount}마리");
    }

    private static void SetActive(Component panel, bool active)
    {
        if (panel != null && panel.gameObject.activeSelf != active)
        {
            panel.gameObject.SetActive(active);
        }
    }

    private static void SetText(TextMeshProUGUI target, string text)
    {
        if (target != null)
        {
            target.text = text;
        }
    }

    /// <summary>카메라가 움직인 뒤 방향 표식을 옮긴다.</summary>
    public void LateTick()
    {
        Camera cam = Camera.main;
        Transform from = NCCameraRig.Followed;
        // 그 방에 이미 들어와 있으면 가리킬 필요가 없다(나가면 다시 뜬다). 배너·미니맵은 그대로.
        bool hide = _camp == null || cam == null || _camp.Object == null || _camp.Object.IsValid == false
            || (from != null && _camp.Contains(from.position));
        _pointer.gameObject.SetActive(hide == false);
        if (hide)
        {
            return;
        }

        Vector3 world = _camp.AreaBounds.center;
        world.y = 0.5f;
        Rect full = _canvas.rect;

        bool targetVisible = ToCanvas(cam, world, out Vector2 target);
        Vector2 origin = from != null && ToCanvas(cam, from.position + Vector3.up * FollowHeight, out Vector2 me) ? me : full.center;

        Rect view = Rect.MinMaxRect(full.xMin + ViewInset, full.yMin + ViewInset, full.xMax - ViewInset, full.yMax - ViewInset);
        Vector2 offset = target - origin;
        Vector2 dir = offset.sqrMagnitude > 0.01f ? offset.normalized : Vector2.up;

        Vector2 position;
        float angle;
        if (targetVisible && view.Contains(target) && offset.magnitude > OrbitRadiusX)
        {
            position = target + Vector2.up * OnScreenLift; // 방이 화면에 보이면 그 위에서 ▼
            angle = 180f;
        }
        else
        {
            position = origin + new Vector2(dir.x * OrbitRadiusX, dir.y * OrbitRadiusY);       // 아니면 내 캐릭터 둘레에서 방 쪽을 가리킨다
            angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
        }

        position.y = Mathf.Min(position.y, full.yMax - TopReserve);

        // 표식 기준점이 캔버스 가운데라 그 기준 위치로 바꿔 넣는다.
        _pointer.anchoredPosition = position - full.center;
        _arrow.localRotation = Quaternion.Euler(0f, 0f, angle);
        // 글자는 원 옆 바깥쪽(캐릭터 반대쪽)에. 위·아래를 가리킬 때는 오른쪽.
        float side = dir.x < -0.2f ? -1f : 1f;
        _pointerText.rectTransform.anchoredPosition = new Vector2(side * LabelSide, 0f);

        string text = _camp.Label + " 방";
        if (from != null)
        {
            text += $"\n{Mathf.RoundToInt(NCMath.FlatDistance(from.position, world))}m";
        }

        SetText(_pointerText, ref _shownPointer, text);
    }

    /// <summary>월드 위치를 캔버스 좌표로. 카메라 뒤면 방향만 맞도록 뒤집고 false.</summary>
    private bool ToCanvas(Camera cam, Vector3 world, out Vector2 local)
    {
        Vector3 screen = cam.WorldToScreenPoint(world);
        bool front = screen.z > 0f;
        if (front == false)
        {
            screen = new Vector3(Screen.width - screen.x, Screen.height - screen.y, 0f);
        }

        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, screen, null, out local);
        return front;
    }

    /// <summary>예고·등장 순간에 한 번 소리를 낸다.</summary>
    private void Announce(int key, NCSfxKind sound)
    {
        if (key == _seenKey)
        {
            return;
        }

        _seenKey = key;
        NCSfx.Play(sound);
    }

    private static Sprite _triangle;

    /// <summary>위를 가리키는 삼각형(코드로 한 번 만든다. 폰트 글자 ▲는 폰트마다 모양·방향이 달라 쓰지 않는다).</summary>
    private static Sprite TriangleSprite
    {
        get
        {
            if (_triangle != null)
            {
                return _triangle;
            }

            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "NC_Triangle", wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float halfWidth = (size - 1 - y) * 0.5f; // 아래가 넓고 위가 뾰족
                for (int x = 0; x < size; x++)
                {
                    float d = halfWidth - Mathf.Abs(x + 0.5f - size * 0.5f);
                    byte a = (byte)(Mathf.Clamp01(d + 0.5f) * 255f); // 가장자리 1픽셀 부드럽게
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            _triangle = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _triangle;
        }
    }

    private static void SetText(TextMeshProUGUI target, ref string shown, string text)
    {
        if (text != shown)
        {
            shown = text;
            target.text = text;
        }
    }
}
