using UnityEngine;

/// <summary>
/// 조준선(내 화면만): 총구 앞에서 조준점까지 탄이 날아갈 길을 선으로 보여 준다.
/// 탄은 몸 중심(총구 높이)에서 조준점 쪽 수평으로 나가므로(NCBulletSystem.ServerFire) 선도 그 길을 따른다.
/// 끝은 조준점·사거리·벽 중 가장 가까운 곳. 벽에 막히면 벽에서 끊겨 "여기서 막힘"이 보인다.
/// 끝점 높이는 조준점 평면(발 + 1m)이라 화면에서 선 끝이 조준점 원에 닿는다.
/// 상대의 조준 방향이 드러나지 않게 내 캐릭터 것만 그린다. NCHud가 조준점과 같은 조건으로 부른다.
/// </summary>
public class NCAimLine
{
    // 연출 상수
    private const float Width = 0.06f;
    private const float StartAlpha = 0.55f;
    private const float EndAlpha = 0.15f;
    private const float BlockedAlphaScale = 0.4f; // 재장전 중·탄 없음: 지금은 쏠 수 없음
    private const float MinLength = 0.05f;

    private readonly LineRenderer _line;
    private int _shownTone = -1;

    public NCAimLine()
    {
        GameObject lineObject = new GameObject("NC_AimLine");
        _line = lineObject.AddComponent<LineRenderer>();
        _line.positionCount = 2;
        _line.useWorldSpace = true;
        _line.widthMultiplier = Width;
        _line.numCapVertices = 2;
        _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _line.receiveShadows = false;
        _line.material = new Material(Shader.Find("Sprites/Default"));
        _line.enabled = false;
    }

    public void Hide()
    {
        if (_line != null)
        {
            _line.enabled = false;
        }
    }

    /// <summary>show: 조준점이 보이는 조건(내 캐릭터 생존·경기 중·메뉴 닫힘). 카메라가 움직인 뒤 부른다.</summary>
    public void LateTick(bool show)
    {
        NCPlayer me = NCPlayer.Local;
        NCLauncher launcher = NCLauncher.Instance;
        if (_line == null || show == false || me == null || launcher == null)
        {
            Hide();
            return;
        }

        NCBalance balance = NCBalance.Get;
        Vector3 aim = launcher.ReadAimPoint();
        Vector3 muzzle = me.MuzzlePosition;
        Vector3 body = me.transform.position;
        body.y = muzzle.y;

        Vector3 flat = NCMath.Flat(aim - body);
        float aimDistance = flat.magnitude;
        float start = NCMath.FlatDistance(body, muzzle);
        if (aimDistance <= start + MinLength)
        {
            Hide(); // 조준점이 총구 안쪽: 그릴 길이가 없다
            return;
        }

        Vector3 direction = flat / aimDistance;
        float end = Mathf.Min(aimDistance, balance.RangeOf(me.Role) + start);
        end = Mathf.Min(end, NCBulletSystem.WallDistance(body, direction, end, balance.bulletRadius));
        if (end <= start + MinLength)
        {
            Hide(); // 총구 바로 앞이 벽
            return;
        }

        // 수평 경로는 탄과 같고, 높이는 총구 → 조준점 평면으로 조금씩 올려 선 끝이 조준점 원에 닿게 한다.
        float t = end / aimDistance;
        Vector3 from = body + direction * start;
        Vector3 to = body + direction * end;
        to.y = Mathf.Lerp(muzzle.y, aim.y, t);

        _line.SetPosition(0, from);
        _line.SetPosition(1, to);
        _line.enabled = true;

        NCGun gun = me.Gun;
        bool blocked = gun.IsOvercharged == false && (gun.IsReloading || gun.Ammo <= 0);
        int tone = gun.IsOvercharged ? 2 : blocked ? 1 : 0;
        if (tone != _shownTone)
        {
            _shownTone = tone;
            ApplyTone(tone);
        }
    }

    /// <summary>0 평소(흰색) · 1 쏠 수 없음(옅게) · 2 과충전(청록).</summary>
    private void ApplyTone(int tone)
    {
        Color color = tone == 2 ? NCStyle.ShotOvercharge : Color.white;
        float scale = tone == 1 ? BlockedAlphaScale : 1f;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(StartAlpha * scale, 0f), new GradientAlphaKey(EndAlpha * scale, 1f) });
        _line.colorGradient = gradient;
    }
}
