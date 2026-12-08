using UnityEngine;

/// <summary>
/// 정전(2026-12-08, 내 화면만): 유령 무리가 나와 있는 방은 불이 꺼진다. 방 위에 어둠 판(셰이더 NC/Darkness)을 깔고,
/// 우리 팀 손전등(조준 방향 원뿔)·몸 둘레·누구든 총을 쏜 자리(총구 불빛)만 뚫는다.
/// 어둠 속 적은 우리 손전등에 들어오거나 총을 쏘기 전까지 머리 위 표시도 숨긴다(NCOverhead가 IsConcealed로 묻는다).
/// 판정이 아니라 연출이다(서버는 모른다). NCHud가 LateTick을 부른다. 무리가 전멸하면 불이 다시 켜진다.
/// </summary>
public class NCBlackout
{
    private const string MaterialPath = "Fx/NC_Darkness"; // 셰이더가 빌드에서 빠지지 않게 Resources의 재질을 복제해 쓴다
    private const float PlaneHeight = 2.3f;  // 머리(1.6)보다 위, 벽(6.3)보다 아래
    private const float PlanePadding = 1f;   // 방 영역보다 이만큼 넓게 덮는다
    private const float FadeSpeed = 1.6f;    // 1초에 어둠이 차는 비율
    private const float AreaMargin = 0.5f;   // 이 안이면 어둠 속으로 본다

    private static readonly int LightPosId = Shader.PropertyToID("_NCLightPos");
    private static readonly int LightDirId = Shader.PropertyToID("_NCLightDir");
    private static readonly int LightParamsId = Shader.PropertyToID("_NCLightParams");
    private static readonly int RevealId = Shader.PropertyToID("_NCReveal");
    private static readonly int DarknessId = Shader.PropertyToID("_Darkness");

    // 총구 불빛(RPC가 알려 줌). 슬롯별 마지막 발사 위치·시각.
    private static readonly Vector3[] RevealPosition = new Vector3[NCSession.MaxPlayerSlots];
    private static readonly float[] RevealUntil = new float[NCSession.MaxPlayerSlots];

    private static NCGhostCamp _shownCamp;
    private static float _alpha;

    private readonly Vector4[] _lights = new Vector4[4];
    private readonly Vector4[] _dirs = new Vector4[4];
    private readonly Vector4[] _reveals = new Vector4[4];
    private Transform _plane;
    private Material _material;

    /// <summary>총을 쏜 순간(모든 화면, NCBulletSystem.RpcFire).</summary>
    public static void NotifyShot(int slot, Vector3 position)
    {
        if (slot >= 0 && slot < RevealUntil.Length)
        {
            RevealPosition[slot] = position;
            RevealUntil[slot] = Time.time + NCBalance.Get.muzzleRevealSeconds;
        }
    }

    /// <summary>이 지점이 지금 정전된 방 안인지(어둠이 반 이상 찼을 때).</summary>
    public static bool IsDark(Vector3 position)
    {
        return _shownCamp != null && _alpha > 0.5f && _shownCamp.Object != null && _shownCamp.Object.IsValid
               && _shownCamp.Contains(position, AreaMargin);
    }

    /// <summary>내 화면에서 이 적이 어둠에 숨어 있는지: 정전된 방 안 + 우리 팀 손전등·몸 둘레 밖 + 방금 쏘지 않음.</summary>
    public static bool IsConcealed(NCPlayer target)
    {
        if (target == null || IsDark(target.transform.position) == false)
        {
            return false;
        }

        return IsLitForMyTeam(target) == false;
    }

    private static bool IsLitForMyTeam(NCPlayer target)
    {
        NCBalance balance = NCBalance.Get;
        int myTeam = MyTeam();
        if (target.Team == myTeam || Time.time < RevealUntil[target.Slot])
        {
            return true;
        }

        float cosHalf = Mathf.Cos(balance.flashlightHalfAngle * Mathf.Deg2Rad);
        foreach (NCPlayer ally in NCPlayer.All)
        {
            if (ally.Team != myTeam || ally.Health.IsDown)
            {
                continue;
            }

            Vector3 to = NCMath.Flat(target.transform.position - ally.transform.position);
            float distance = to.magnitude;
            if (distance <= balance.flashlightAuraRadius)
            {
                return true;
            }

            if (distance <= balance.flashlightRange && Vector3.Dot(to / distance, NCMath.Flat(ally.transform.forward).normalized) >= cosHalf
                && NCBulletSystem.HasSight(ally.transform.position, target.transform.position))
            {
                return true;
            }
        }

        return false;
    }

    private static int MyTeam()
    {
        NCPlayer me = NCPlayer.Local;
        return me != null && me.Object != null && me.Object.IsValid ? me.Team : 0;
    }

    /// <summary>매 프레임(카메라 이동 뒤). 정전할 방을 고르고 어둠을 서서히 채우거나 걷는다.</summary>
    public void LateTick(NCSession session, bool playing)
    {
        NCBalance balance = NCBalance.Get;
        NCGhostCamp wanted = null;
        if (playing && balance.blackoutEnabled && balance.ghostEventMode && session.EventPhase == NCEventPhase.Active)
        {
            NCGhostCamp camp = session.EventCampObject;
            wanted = camp != null && camp.Object != null && camp.Object.IsValid && camp.IsActive ? camp : null;
        }

        // 다른 방으로 바뀌면 먼저 걷고 나서 옮긴다.
        float target = wanted != null && wanted == _shownCamp ? 1f : 0f;
        _alpha = Mathf.MoveTowards(_alpha, target, Time.deltaTime * FadeSpeed);
        if (_alpha <= 0f)
        {
            _shownCamp = wanted;
        }

        if (_shownCamp == null || _alpha <= 0f)
        {
            Hide();
            return;
        }

        if (EnsurePlane() == false)
        {
            return;
        }

        Bounds area = _shownCamp.AreaBounds;
        _plane.gameObject.SetActive(true);
        _plane.position = new Vector3(area.center.x, PlaneHeight, area.center.z);
        _plane.localScale = new Vector3(area.size.x + PlanePadding * 2f, 1f, area.size.z + PlanePadding * 2f);
        _material.SetFloat(DarknessId, balance.blackoutDarkness * Mathf.SmoothStep(0f, 1f, _alpha));
        PushLights(balance);
    }

    private void PushLights(NCBalance balance)
    {
        int myTeam = MyTeam();
        int count = 0;
        foreach (NCPlayer player in NCPlayer.All)
        {
            if (count >= _lights.Length || player.Team != myTeam || player.Health.IsDown)
            {
                continue;
            }

            Vector3 position = player.transform.position;
            Vector3 forward = NCMath.Flat(player.transform.forward).normalized;
            _lights[count] = new Vector4(position.x, position.y, position.z, 1f);
            _dirs[count] = new Vector4(forward.x, forward.z, 0f, 0f);
            count++;
        }

        for (int i = count; i < _lights.Length; i++)
        {
            _lights[i] = Vector4.zero;
        }

        for (int slot = 0; slot < _reveals.Length; slot++)
        {
            float left = RevealUntil[slot] - Time.time;
            _reveals[slot] = left > 0f
                ? new Vector4(RevealPosition[slot].x, RevealPosition[slot].y, RevealPosition[slot].z,
                    balance.muzzleRevealRadius * Mathf.Clamp01(left / Mathf.Max(0.01f, balance.muzzleRevealSeconds) + 0.3f))
                : Vector4.zero;
        }

        Shader.SetGlobalVectorArray(LightPosId, _lights);
        Shader.SetGlobalVectorArray(LightDirId, _dirs);
        Shader.SetGlobalVectorArray(RevealId, _reveals);
        Shader.SetGlobalVector(LightParamsId, new Vector4(balance.flashlightRange,
            Mathf.Cos(balance.flashlightHalfAngle * Mathf.Deg2Rad), balance.flashlightAuraRadius, 0f));
    }

    private bool EnsurePlane()
    {
        if (_plane != null)
        {
            return true;
        }

        Material source = Resources.Load<Material>(MaterialPath);
        if (source == null)
        {
            Debug.LogError($"[NCBlackout] Resources/{MaterialPath}.mat 이 없어 정전 연출을 끕니다.");
            NCBalance.Get.blackoutEnabled = false; // 복사본만 바뀐다
            return false;
        }

        _material = new Material(source);
        GameObject plane = new GameObject("NC_Blackout");
        plane.AddComponent<MeshFilter>().sharedMesh = BuildQuad();
        MeshRenderer renderer = plane.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = _material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        _plane = plane.transform;
        return true;
    }

    /// <summary>XZ 평면의 1×1 판(가운데 원점).</summary>
    private static Mesh BuildQuad()
    {
        Mesh mesh = new Mesh { name = "NC_BlackoutQuad" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
            new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f),
        };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateBounds();
        return mesh;
    }

    public void Hide()
    {
        if (_plane != null && _plane.gameObject.activeSelf)
        {
            _plane.gameObject.SetActive(false);
        }
    }
}
