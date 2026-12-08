using UnityEngine;

/// <summary>
/// 정전(2026-12-08, 내 화면만): 유령 무리가 나와 있는 방은 불이 꺼진다. 방 크기의 어둠 상자(셰이더 NC/Darkness, 깊이로 실제 표면을 찾아 상자 안만 어둡게)를 씌우고,
/// 우리 팀 손전등(조준 방향 원뿔)·몸 둘레·누구든 총을 쏜 자리(총구 불빛)만 뚫는다.
/// 어둠 속 적은 우리 손전등에 들어오거나 총을 쏘기 전까지 머리 위 표시도 숨긴다(NCOverhead가 IsConcealed로 묻는다).
/// 판정이 아니라 연출이다(서버는 모른다). NCHud가 LateTick을 부른다. 무리가 전멸하면 불이 다시 켜진다.
/// </summary>
public class NCBlackout
{
    private const string MaterialPath = "Fx/NC_Darkness"; // 셰이더가 빌드에서 빠지지 않게 Resources의 재질을 복제해 쓴다
    private const float BoxTop = 6.0f;       // 벽 꼭대기(6.2)보다 아래 → 벽 윗면은 밝게 남아 방 윤곽이 보인다
    private const float BoxPadding = 2.5f;   // 방 바닥 중 캠프 영역에서 이만큼까지만 어둡게(바닥 메시가 복도로 이어진 방이 있어 자른다)
    private const float MaskPixelsPerMeter = 4f; // 방 바닥 모양 마스크 해상도
    private const float FadeSpeed = 1.6f;    // 1초에 어둠이 차는 비율

    private static readonly int LightPosId = Shader.PropertyToID("_NCLightPos");
    private static readonly int LightDirId = Shader.PropertyToID("_NCLightDir");
    private static readonly int LightParamsId = Shader.PropertyToID("_NCLightParams");
    private static readonly int RevealId = Shader.PropertyToID("_NCReveal");
    private static readonly int DarknessId = Shader.PropertyToID("_Darkness");
    private static readonly int BoxMinId = Shader.PropertyToID("_BoxMin");
    private static readonly int BoxMaxId = Shader.PropertyToID("_BoxMax");
    private static readonly int MaskId = Shader.PropertyToID("_Mask");

    // 캠프별 방 바닥 모양 마스크(처음 정전될 때 한 번 만든다). 씬 오브젝트라 캠프가 사라지면 같이 버린다.
    private static readonly System.Collections.Generic.Dictionary<NCGhostCamp, RoomMask> Masks = new System.Collections.Generic.Dictionary<NCGhostCamp, RoomMask>();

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
               && Masks.TryGetValue(_shownCamp, out RoomMask mask) && mask.Sample(position) > 0.5f;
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

        if (Masks.TryGetValue(_shownCamp, out RoomMask mask) == false)
        {
            DropDestroyedMasks();
            mask = new RoomMask(_shownCamp.AreaBounds, BoxPadding, MaskPixelsPerMeter);
            Masks[_shownCamp] = mask;
        }

        Vector3 min = new Vector3(mask.Min.x, 0f, mask.Min.y);
        Vector3 max = new Vector3(mask.Max.x, BoxTop, mask.Max.y);
        _plane.gameObject.SetActive(true);
        _plane.position = (min + max) * 0.5f;
        _plane.localScale = max - min;
        _material.SetVector(BoxMinId, min);
        _material.SetVector(BoxMaxId, max);
        _material.SetTexture(MaskId, mask.Texture);
        _material.SetFloat(DarknessId, balance.blackoutDarkness * Mathf.SmoothStep(0f, 1f, _alpha));
        PushLights(balance);
    }

    /// <summary>씬이 바뀌어 사라진 캠프의 마스크를 버린다.</summary>
    private static void DropDestroyedMasks()
    {
        System.Collections.Generic.List<NCGhostCamp> gone = null;
        foreach (NCGhostCamp camp in Masks.Keys)
        {
            if (camp == null) (gone ??= new System.Collections.Generic.List<NCGhostCamp>()).Add(camp);
        }

        if (gone == null) return;
        foreach (NCGhostCamp camp in gone)
        {
            Object.Destroy(Masks[camp].Texture);
            Masks.Remove(camp);
        }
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
        plane.AddComponent<MeshFilter>().sharedMesh = BuildCube();
        MeshRenderer renderer = plane.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = _material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        _plane = plane.transform;
        return true;
    }

    /// <summary>1×1×1 상자(가운데 원점, 바깥을 향한 면). 셰이더가 뒷면만 그린다.</summary>
    private static Mesh BuildCube()
    {
        Mesh mesh = new Mesh { name = "NC_BlackoutBox" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f),
            new Vector3(0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f, -0.5f),
            new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f),
            new Vector3(0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f),
        };
        mesh.triangles = new[]
        {
            0, 2, 1, 0, 3, 2, // -z
            4, 5, 6, 4, 6, 7, // +z
            0, 1, 5, 0, 5, 4, // -y
            3, 7, 6, 3, 6, 2, // +y
            0, 4, 7, 0, 7, 3, // -x
            1, 2, 6, 1, 6, 5, // +x
        };
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// 방 바닥 모양(위에서 본 xz)을 캠프 영역 + padding 안에서 작은 텍스처로 만든다. 바닥은 캠프 가운데 아래의 가장 낮은 메시 충돌체.
    /// 0.25m 넓혀 방 쪽 벽 안쪽 면도 어둡게 하고, 두 번 흐려 문간이 부드럽게 옅어진다. 바닥을 못 찾으면 영역 사각형.
    /// </summary>
    private sealed class RoomMask
    {
        public readonly Vector2 Min;
        public readonly Vector2 Max;
        public readonly Texture2D Texture;
        private readonly float[] _values;
        private readonly int _w;
        private readonly int _h;

        public RoomMask(Bounds area, float padding, float pixelsPerMeter)
        {
            Min = new Vector2(area.min.x - padding, area.min.z - padding);
            Max = new Vector2(area.max.x + padding, area.max.z + padding);
            _w = Mathf.CeilToInt((Max.x - Min.x) * pixelsPerMeter);
            _h = Mathf.CeilToInt((Max.y - Min.y) * pixelsPerMeter);
            _values = new float[_w * _h];

            if (Rasterize(FindFloor(area)) == false)
            {
                FillRect(area);
            }

            Grow();
            Blur();
            Blur();
            for (int x = 0; x < _w; x++) { _values[x] = 0f; _values[(_h - 1) * _w + x] = 0f; } // 가장자리는 늘 밝게
            for (int y = 0; y < _h; y++) { _values[y * _w] = 0f; _values[y * _w + _w - 1] = 0f; }

            Texture = new Texture2D(_w, _h, TextureFormat.R8, false, true)
            {
                name = "NC_BlackoutMask",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            Color32[] pixels = new Color32[_values.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte v = (byte)Mathf.RoundToInt(Mathf.Clamp01(_values[i]) * 255f);
                pixels[i] = new Color32(v, v, v, 255);
            }
            Texture.SetPixels32(pixels);
            Texture.Apply(false, true);
        }

        public float Sample(Vector3 position)
        {
            int x = Mathf.FloorToInt((position.x - Min.x) / (Max.x - Min.x) * _w);
            int y = Mathf.FloorToInt((position.z - Min.y) / (Max.y - Min.y) * _h);
            return x >= 0 && y >= 0 && x < _w && y < _h ? _values[y * _w + x] : 0f;
        }

        private static MeshFilter FindFloor(Bounds area)
        {
            MeshFilter best = null;
            float lowest = float.MaxValue;
            foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(area.center.x, 10f, area.center.z), Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore))
            {
                MeshFilter filter = hit.collider.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null && filter.sharedMesh.isReadable && hit.point.y < lowest)
                {
                    lowest = hit.point.y;
                    best = filter;
                }
            }

            return best;
        }

        private bool Rasterize(MeshFilter floor)
        {
            if (floor == null)
            {
                return false;
            }

            Vector3[] vertices = floor.sharedMesh.vertices;
            int[] triangles = floor.sharedMesh.triangles;
            Transform tr = floor.transform;
            float sx = _w / (Max.x - Min.x);
            float sy = _h / (Max.y - Min.y);
            bool any = false;

            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                Vector2 a = ToPixel(tr.TransformPoint(vertices[triangles[i]]), sx, sy);
                Vector2 b = ToPixel(tr.TransformPoint(vertices[triangles[i + 1]]), sx, sy);
                Vector2 c = ToPixel(tr.TransformPoint(vertices[triangles[i + 2]]), sx, sy);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
                int x1 = Mathf.Min(_w - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
                int y1 = Mathf.Min(_h - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));

                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                        float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
                        bool neg = d1 < 0f || d2 < 0f || d3 < 0f;
                        bool pos = d1 > 0f || d2 > 0f || d3 > 0f;
                        if ((neg && pos) == false)
                        {
                            _values[y * _w + x] = 1f;
                            any = true;
                        }
                    }
                }
            }

            return any;
        }

        private Vector2 ToPixel(Vector3 world, float sx, float sy) => new Vector2((world.x - Min.x) * sx, (world.z - Min.y) * sy);

        private static float Cross(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);

        private void FillRect(Bounds area)
        {
            for (int y = 0; y < _h; y++)
            {
                for (int x = 0; x < _w; x++)
                {
                    Vector3 world = new Vector3(Min.x + (x + 0.5f) / _w * (Max.x - Min.x), area.center.y, Min.y + (y + 0.5f) / _h * (Max.y - Min.y));
                    _values[y * _w + x] = area.Contains(world) ? 1f : 0f;
                }
            }
        }

        /// <summary>한 칸(0.25m) 넓힌다.</summary>
        private void Grow()
        {
            float[] copy = (float[])_values.Clone();
            for (int y = 0; y < _h; y++)
            {
                for (int x = 0; x < _w; x++)
                {
                    float v = 0f;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx >= 0 && ny >= 0 && nx < _w && ny < _h) v = Mathf.Max(v, copy[ny * _w + nx]);
                        }
                    }
                    _values[y * _w + x] = v;
                }
            }
        }

        /// <summary>3×3 평균으로 흐린다.</summary>
        private void Blur()
        {
            float[] copy = (float[])_values.Clone();
            for (int y = 0; y < _h; y++)
            {
                for (int x = 0; x < _w; x++)
                {
                    float sum = 0f;
                    int n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx >= 0 && ny >= 0 && nx < _w && ny < _h) { sum += copy[ny * _w + nx]; n++; }
                        }
                    }
                    _values[y * _w + x] = sum / n;
                }
            }
        }
    }

    public void Hide()
    {
        if (_plane != null && _plane.gameObject.activeSelf)
        {
            _plane.gameObject.SetActive(false);
        }
    }
}
