using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 원형 투시(내 화면만, 네트워크와 무관): 화면에서 대상 둘레 원 안에 있고 대상보다 카메라 쪽에 있는
/// 벽·키 큰 가구를 디더로 비쳐 보이게 한다. 벽 모양·방향(대각선 포함)과 상관없이 일정하다.
///  - 처음 한 번: NCMapRefs에 연결된 벽(바닥 제외)과 가구 중 키 큰 것의 재질을
///    같은 색·텍스처의 NC/SeeThrough 재질(Resources/Fx/NC_SeeThrough 복제)로 바꿔 끼운다(실행 중에만).
///  - 매 프레임: 대상 0 = 내 캐릭터(관전 중이면 따라가는 캐릭터), 대상 1 = 화면 안에 있고 바닥 기준으로
///    벽에 가리지 않은 상대(벽 너머 상대는 원래 숨기므로 열지 않음). 위치를 셰이더 전역 값으로 넘긴다.
/// NCCameraRig.LateUpdate가 카메라를 옮긴 뒤 부른다.
/// </summary>
public static class NCWallFade
{
    // 연출 상수(판정과 무관)
    private const float Radius = 0.16f;        // 원 반지름(화면 높이 대비)
    private const float Soft = 0.07f;          // 가장자리 부드러운 폭
    private const float Strength = 0.85f;      // 가운데 비침 정도(1이면 완전히 뚫림)
    private const float DepthMargin = 0.6f;    // 대상보다 이만큼 카메라 쪽인 벽만 비친다(대상 뒤·옆 벽은 그대로)
    private const float OpenSpeed = 3f;        // 상대 원이 열리고 닫히는 속도(초당)
    private const float TargetHeight = 1f;     // 원 중심(캐릭터 가슴 높이)
    private const float TallFurniture = 1.8f;  // 이보다 높은 가구만 비친다

    private static readonly int See0Id = Shader.PropertyToID("_NCSee0");
    private static readonly int See1Id = Shader.PropertyToID("_NCSee1");
    private static readonly int RadiusId = Shader.PropertyToID("_NCSeeRadius");
    private static readonly int SoftId = Shader.PropertyToID("_NCSeeSoft");
    private static readonly int StrengthId = Shader.PropertyToID("_NCSeeStrength");
    private static readonly int MarginId = Shader.PropertyToID("_NCSeeDepthMargin");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    private static readonly int MetallicId = Shader.PropertyToID("_Metallic");

    private static readonly Dictionary<Material, Material> Converted = new Dictionary<Material, Material>();
    private static bool _applied;
    private static float _open1; // 대상 1(상대) 원의 열림 정도

    public static void Tick(Transform camera, Transform followed)
    {
        if (_applied == false)
        {
            _applied = ApplyMaterials();
        }

        Shader.SetGlobalFloat(RadiusId, Radius);
        Shader.SetGlobalFloat(SoftId, Soft);
        Shader.SetGlobalFloat(MarginId, DepthMargin);

        // 대상 0: 내 캐릭터(관전 중이면 따라가는 캐릭터)
        Shader.SetGlobalFloat(StrengthId, Strength);
        Shader.SetGlobalVector(See0Id, followed != null
            ? (Vector4)(followed.position + Vector3.up * TargetHeight) + new Vector4(0f, 0f, 0f, 1f)
            : Vector4.zero);

        // 대상 1: 화면 안의, 벽에 가리지 않은 상대
        NCPlayer opponent = VisibleOpponent(camera, followed);
        _open1 = Mathf.MoveTowards(_open1, opponent != null ? 1f : 0f, OpenSpeed * Time.deltaTime);
        Shader.SetGlobalVector(See1Id, opponent != null && _open1 > 0.01f
            ? (Vector4)(opponent.transform.position + Vector3.up * TargetHeight) + new Vector4(0f, 0f, 0f, 1f)
            : Vector4.zero);
    }

    private static NCPlayer VisibleOpponent(Transform camera, Transform followed)
    {
        NCPlayer me = NCPlayer.Local;
        if (me == null || me.Object == null || me.Object.IsValid == false)
        {
            return null;
        }

        Camera view = camera.GetComponent<Camera>();
        foreach (NCPlayer player in NCPlayer.All)
        {
            if (player == me || player.transform == followed || player.Health.IsDown || player.IsAllyOf(me))
            {
                continue;
            }

            Vector3 p = view != null ? view.WorldToViewportPoint(player.transform.position + Vector3.up) : new Vector3(0.5f, 0.5f, 1f);
            bool onScreen = p.z > 0f && p.x > -0.05f && p.x < 1.05f && p.y > -0.05f && p.y < 1.05f;
            if (onScreen && NCBulletSystem.HasSight(me.transform.position, player.transform.position))
            {
                return player;
            }
        }

        return null;
    }

    /// <summary>벽·키 큰 가구 재질을 원형 투시 재질로 바꾼다. 맵이 아직 없으면 false(다음 프레임에 다시).</summary>
    private static bool ApplyMaterials()
    {
        NCMapRefs refs = NCMapRefs.Instance;
        if (refs == null)
        {
            return false; // 씬의 맵이 아직 깨어나지 않음
        }

        if (refs.walls == null)
        {
            return true; // NCMapRefs가 오류를 이미 알림
        }

        Material template = Resources.Load<Material>("Fx/NC_SeeThrough");
        if (template == null)
        {
            Debug.LogWarning("[NCWallFade] Resources/Fx/NC_SeeThrough 재질이 없어 원형 투시를 쓰지 않습니다.");
            return true;
        }

        int count = 0;
        string floor = refs.floorNameMarker;
        foreach (Renderer renderer in refs.walls.GetComponentsInChildren<Renderer>())
        {
            if (string.IsNullOrEmpty(floor) || renderer.name.Contains(floor) == false) // 바닥 제외
            {
                Convert(renderer, template);
                count++;
            }
        }

        if (refs.furniture != null)
        {
            foreach (Renderer renderer in refs.furniture.GetComponentsInChildren<Renderer>())
            {
                if (renderer.bounds.size.y >= TallFurniture)
                {
                    Convert(renderer, template);
                    count++;
                }
            }
        }

        Debug.Log($"[NCWallFade] 원형 투시 재질 적용 {count}개");
        return true;
    }

    private static void Convert(Renderer renderer, Material template)
    {
        Material[] materials = renderer.sharedMaterials;
        for (int i = 0; i < materials.Length; i++)
        {
            Material source = materials[i];
            if (source == null || source.shader == template.shader)
            {
                continue;
            }

            if (Converted.TryGetValue(source, out Material converted) == false || converted == null)
            {
                converted = new Material(template) { name = source.name + "_SeeThrough" };
                if (source.HasProperty(BaseColorId)) converted.SetColor(BaseColorId, source.GetColor(BaseColorId));
                if (source.HasProperty(BaseMapId))
                {
                    converted.SetTexture(BaseMapId, source.GetTexture(BaseMapId));
                    converted.SetTextureScale(BaseMapId, source.GetTextureScale(BaseMapId));
                    converted.SetTextureOffset(BaseMapId, source.GetTextureOffset(BaseMapId));
                }
                if (source.HasProperty(SmoothnessId)) converted.SetFloat(SmoothnessId, source.GetFloat(SmoothnessId));
                if (source.HasProperty(MetallicId)) converted.SetFloat(MetallicId, source.GetFloat(MetallicId));
                Converted[source] = converted;
            }

            materials[i] = converted;
        }

        renderer.sharedMaterials = materials;
    }

    /// <summary>씬을 다시 불렀을 때 처음부터 다시 적용한다.</summary>
    public static void Clear()
    {
        _applied = false;
        _open1 = 0f;
        Converted.Clear();
        Shader.SetGlobalVector(See0Id, Vector4.zero);
        Shader.SetGlobalVector(See1Id, Vector4.zero);
    }
}
