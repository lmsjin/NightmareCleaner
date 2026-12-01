using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 유령 이벤트 알림(내 화면만, 네트워크 값만 읽는다).
///  - 배너: 시간 칸 아래 어두운 상자. 예고 중 "유령 예고 · 북동 방 · 12초" / 등장 중 "북동 방 · 탱커 1마리".
///  - 방향 표식: 내 캐릭터 둘레에서 이벤트 방 쪽을 가리키는 화살표와 방 이름·거리,
///    방이 화면에 충분히 보이면 그 방 위에 ▼ 표식, 그 방 안에 들어와 있으면 숨긴다. 카메라가 움직인 뒤(LateTick) 옮긴다.
/// NCHud가 만들고 Tick·LateTick을 부른다.
/// </summary>
public class NCGhostEventAlert
{
    // 배치·연출 상수(판정과 무관)
    private const float BannerY = -138f;
    private static readonly Vector2 BannerSize = new Vector2(640f, 82f);
    private const float TitleSize = 30f;
    private const float DetailSize = 20f;
    private const float PulseSpeed = 1.6f;        // 예고 중 테두리 맥박(초당)
    private const float UrgentPulseSpeed = 4.5f;  // 남은 시간이 적을 때
    private const float UrgentSeconds = 5f;
    private const float PopScale = 1.12f;         // 예고·등장 순간 잠깐 커지는 정도
    private const float PopSeconds = 0.35f;
    // 방향 표식은 화면 가장자리가 아니라 내 캐릭터 둘레(가로로 긴 타원, 캔버스 단위)를 돈다.
    // 가장자리에 붙이면 지배율 바·배너·미니맵·과충전 아이콘과 겹쳐서다. 반지름은 위쪽 배너(가운데에서 약 320)에 닿지 않게.
    private const float OrbitRadiusX = 300f;      // 가로는 넓게: 대각선일 때 머리 위 체력·탄창 표시와 겹치지 않게
    private const float OrbitRadiusY = 230f;
    private const float ViewInset = 90f;          // 방 중심이 화면 가장자리에서 이만큼 안쪽에 보이면 방 위에 ▼ 표식
    private const float OnScreenLift = 70f;       // ▼ 표식을 방 중심보다 위로
    private const float FollowHeight = 1f;        // 캐릭터 기준점(가슴 높이)
    private const float PointerSize = 64f;
    private const float ArrowWidth = 26f;          // 원 바깥 화살표(가늘고 뾰족하게: 정삼각형이면 돌려도 방향이 안 보인다)
    private const float ArrowLength = 34f;
    private const float LabelSide = 100f;          // 방 이름·거리 글자는 원 옆(바깥쪽)에
    private const float OutlineWidth = 0.25f;

    private readonly RectTransform _canvas;
    private readonly RectTransform _banner;
    private readonly Image _bannerFrame;
    private readonly TextMeshProUGUI _title;
    private readonly TextMeshProUGUI _detail;
    private readonly RectTransform _pointer;
    private readonly RectTransform _arrow;
    private readonly TextMeshProUGUI _pointerText;

    private NCGhostCamp _camp;          // 지금 알리는 캠프(없으면 숨김)
    private bool _warning;              // 예고 중인지(아니면 등장 중)
    private float _remaining;
    private string _shownTitle = "";
    private string _shownDetail = "";
    private string _shownPointer = "";
    private int _seenKey = -1;          // 예고·등장 순간을 한 번만 알리기 위한 (단계·캠프)
    private float _popUntil;

    public NCGhostEventAlert(RectTransform canvas)
    {
        _canvas = canvas;

        // 배너
        _banner = NCUiKit.NewPanel("GhostEventBanner", canvas, deep: true);
        NCUiKit.Place(_banner, new Vector2(0.5f, 1f), new Vector2(0f, BannerY), BannerSize);
        _bannerFrame = _banner.Find("Frame").GetComponent<Image>();
        Image accent = NCUiKit.NewImage("Accent", _banner, NCUiKit.RoundSprite, NCStyle.GhostTelegraph);
        NCUiKit.Place(accent.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(8f, BannerSize.y - 22f));
        _title = NCUiKit.NewText("Title", _banner, "", TitleSize, NCStyle.Text, style: FontStyles.Bold);
        NCUiKit.Place(_title.rectTransform, new Vector2(0.5f, 1f), new Vector2(8f, -8f), new Vector2(BannerSize.x - 48f, 38f));
        _detail = NCUiKit.NewText("Detail", _banner, "", DetailSize, NCStyle.GhostTelegraph, style: FontStyles.Bold);
        NCUiKit.Place(_detail.rectTransform, new Vector2(0.5f, 0f), new Vector2(8f, 8f), new Vector2(BannerSize.x - 48f, 28f));
        _banner.gameObject.SetActive(false);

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
        string title = "";
        string detail = "";

        if (camp != null && session.EventPhase == NCEventPhase.Warning)
        {
            _camp = camp;
            _warning = true;
            _remaining = session.EventRemaining;
            int seconds = Mathf.CeilToInt(_remaining);
            int count = NCBalance.Get.GetGhost(camp.Type).count;
            title = $"유령 예고 · {camp.Label} 방 · {seconds}초";
            detail = $"{NCHud.GhostLabel(camp.Type)} {count}마리 · 처치마다 +{camp.PointsPerKill:0.#}%";
            Announce(1000 + session.EventCamp, playSound: true);
        }
        else if (camp != null && session.EventPhase == NCEventPhase.Active && camp.IsActive)
        {
            _camp = camp;
            _warning = false;
            title = $"{camp.Label} 방 · {NCHud.GhostLabel(camp.Type)} {camp.AliveCount}마리";
            detail = $"처치마다 +{camp.PointsPerKill:0.#}% · 점령지 밖에서";
            Announce(2000 + session.EventCamp, playSound: false);
        }

        _banner.gameObject.SetActive(_camp != null);
        if (_camp == null)
        {
            return;
        }

        SetText(_title, ref _shownTitle, title);
        SetText(_detail, ref _shownDetail, detail);

        // 테두리 맥박(예고 중, 끝이 가까우면 빠르게). 글자는 투명하게 하지 않는다.
        Color frame = NCStyle.GhostTelegraph;
        if (_warning)
        {
            float speed = _remaining <= UrgentSeconds ? UrgentPulseSpeed : PulseSpeed;
            frame.a = 0.35f + 0.65f * Mathf.PingPong(Time.time * speed, 1f);
        }

        _bannerFrame.color = frame;

        float pop = Time.time < _popUntil ? Mathf.Lerp(1f, PopScale, (_popUntil - Time.time) / PopSeconds) : 1f;
        _banner.localScale = Vector3.one * pop;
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

    private void Announce(int key, bool playSound)
    {
        if (key == _seenKey)
        {
            return;
        }

        _seenKey = key;
        _popUntil = Time.time + PopSeconds;
        if (playSound)
        {
            NCUi.PlaySound(NCSound.Tick);
        }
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
