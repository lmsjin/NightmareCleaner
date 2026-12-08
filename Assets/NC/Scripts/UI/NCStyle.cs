using UnityEngine;

/// <summary>
/// 화면 스타일 수치(UI 기획서 19장). 기획 수치(NCBalance)와 분리해 둔다.
/// 저택 분위기: 남색 반투명 패널 + 얇은 황동 테두리 + 아이보리 글자.
/// </summary>
public static class NCStyle
{
    public static readonly Color Panel = Hex("172536", 0.84f);
    public static readonly Color PanelDeep = Hex("0E1824", 0.92f);
    public static readonly Color Brass = Hex("B6955E");
    public static readonly Color BrassDim = Hex("B6955E", 0.45f);
    public static readonly Color Text = Hex("F4F1E7");
    public static readonly Color TextDim = Hex("F4F1E7", 0.6f);
    public static readonly Color P1 = Hex("58B8EA");
    public static readonly Color P2 = Hex("F2C34E");
    public static readonly Color Danger = Hex("E5484D");
    public static readonly Color Success = Hex("6FCF97");
    public static readonly Color BarBack = Hex("0A111A", 0.85f);
    public static readonly Color Dim = new Color(0f, 0f, 0f, 0.55f);

    public static readonly Color GhostBasic = Hex("C9B6F2");
    public static readonly Color GhostFast = Hex("9EE6F0");
    public static readonly Color GhostTank = Hex("D98A6A");
    public static readonly Color ShotNormal = Hex("FFF1C2");
    public static readonly Color ShotOvercharge = Hex("2FE6C8");
    public static readonly Color Crosshair = Hex("FF2D2D"); // 조준점·조준선
    public static readonly Color GhostTelegraph = Hex("FF5A6E");

    // 글자 크기(기준 해상도 1920×1080)
    public const float FontBody = 24f;
    public const float FontGuide = 28f;

    // 여백
    public const float Margin = 32f;

    public static Color TeamColor(int team) => team == 0 ? P1 : P2;

    // 편 구분: 발밑 원·총알도 점령지·지배율 바·캐릭터 틴트와 같은 팀 색(1팀 파랑·2팀 노랑, 모든 화면 같음).
    // 나와 아군은 같은 색이라 내 원만 굵게 그린다(NCSideRing).

    /// <summary>발밑 원 색: 그 슬롯 팀의 색.</summary>
    public static Color SideColor(int slot) => TeamColor(NCPlayer.TeamOf(slot));

    /// <summary>총알 색: 쏜 사람 팀의 색(적이 점령할 때 깔리는 색과 같음).</summary>
    public static Color ShotColor(int slot) => TeamColor(NCPlayer.TeamOf(slot));

    /// <summary>편 이름: 1:1이면 "1P"·"2P", 2:2면 "1팀"·"2팀".</summary>
    public static string TeamName(int team) => NCBalance.Get.teamSize > 1 ? $"{team + 1}팀" : $"{team + 1}P";

    /// <summary>주어 꼴: "1팀이" / "1P가"(1:1의 "P"는 받침이 없어 "가").</summary>
    public static string TeamSubject(int team) => NCBalance.Get.teamSize > 1 ? $"{team + 1}팀이" : $"{team + 1}P가";

    public static Color Hex(string hex, float alpha = 1f)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color color);
        color.a = alpha;
        return color;
    }
}
