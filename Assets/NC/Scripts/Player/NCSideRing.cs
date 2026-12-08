using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 발밑 원(연출 전용): 그 플레이어 팀의 색(1팀 파랑·2팀 노랑, NCStyle.SideColor)으로 점령지·탄과 같은 규칙.
/// 나와 아군은 같은 색이라 내 원만 굵고 불투명하게 그린다(NCPlayer.SideOf, 내 화면 기준).
/// 경기(카운트다운 포함) 중에만, 쓰러져 있으면 숨긴다.
/// 공용 Sprites/Default 재질의 고리 메시라 깊이 테스트로 벽 뒤에서는 가려진다(벽 너머 적 위치를 드러내지 않음).
/// 정식 아트가 오면 이 원만 바꾸면 된다. NC_Player 프리팹 루트에 붙는다.
/// </summary>
[RequireComponent(typeof(NCPlayer))]
public class NCSideRing : MonoBehaviour
{
    private const int Segments = 48;

    [Tooltip("원 바깥 반지름(유닛)")]
    [SerializeField] private float outerRadius = 0.55f;
    [Tooltip("원 두께(유닛)")]
    [SerializeField] private float thickness = 0.07f;
    [Tooltip("내 원 두께 배율(나와 아군이 같은 팀 색이라 굵기로 구분)")]
    [SerializeField] private float selfThicknessScale = 2f;
    [Tooltip("발에서 띄우는 높이. 중앙홀 바닥(y 0.044)·카펫보다 위")]
    [SerializeField] private float height = 0.06f;
    [Tooltip("다른 플레이어 원의 불투명도(내 원은 1)")]
    [Range(0f, 1f)]
    [SerializeField] private float alpha = 0.75f;

    // 두께별 고리 메시(모든 플레이어가 함께 쓴다)
    private static readonly Dictionary<Vector2, Mesh> Meshes = new Dictionary<Vector2, Mesh>();

    private NCPlayer _player;
    private MeshRenderer _ring;
    private MeshFilter _filter;
    private Color _shownColor = new Color(-1f, 0f, 0f, 0f);

    private void Awake()
    {
        _player = GetComponent<NCPlayer>();
    }

    private void LateUpdate()
    {
        bool show = ShouldShow();
        if (_ring == null)
        {
            if (show == false)
            {
                return;
            }

            _ring = NCFx.NewShape(RingMesh(outerRadius, thickness), "SideRing");
            _filter = _ring.GetComponent<MeshFilter>();
        }

        if (_ring.gameObject.activeSelf != show)
        {
            _ring.gameObject.SetActive(show);
        }

        if (show == false)
        {
            return;
        }

        // 캐릭터 자식으로 두지 않는다(몸이 조준 방향으로 돌아도 원은 그대로, 크기 영향 없음).
        _ring.transform.SetPositionAndRotation(transform.position + Vector3.up * height, Quaternion.identity);

        bool self = NCPlayer.SideOf(_player.Slot) == NCSide.Self;
        Mesh mesh = RingMesh(outerRadius, self ? thickness * selfThicknessScale : thickness);
        if (_filter.sharedMesh != mesh)
        {
            _filter.sharedMesh = mesh;
        }

        Color color = NCStyle.SideColor(_player.Slot);
        color.a = self ? 1f : alpha;
        if (color != _shownColor)
        {
            _shownColor = color;
            NCFx.SetColor(_ring, color);
        }
    }

    private bool ShouldShow()
    {
        NCSession session = NCSession.Instance;
        if (_player == null || _player.Object == null || _player.Object.IsValid == false
            || session == null || session.Object == null || session.Object.IsValid == false)
        {
            return false;
        }

        bool inMatch = session.Phase == NCPhase.Countdown || session.Phase == NCPhase.Playing;
        // 정전된 방의 어둠 속 적은 원도 숨긴다(원이 어둠 위에 그려져 위치가 드러남, NCBlackout).
        return inMatch && _player.Health != null && _player.Health.IsDown == false && NCBlackout.IsConcealed(_player) == false;
    }

    private void OnDestroy()
    {
        if (_ring != null)
        {
            Destroy(_ring.gameObject);
        }
    }

    /// <summary>바닥에 눕힌 고리 메시(위에서 보이는 면). 같은 크기는 한 번만 만든다.</summary>
    private static Mesh RingMesh(float outer, float width)
    {
        Vector2 key = new Vector2(outer, width);
        if (Meshes.TryGetValue(key, out Mesh cached) && cached != null)
        {
            return cached;
        }

        float inner = Mathf.Max(0f, outer - width);
        Vector3[] vertices = new Vector3[Segments * 2];
        int[] triangles = new int[Segments * 6];

        for (int i = 0; i < Segments; i++)
        {
            float angle = i * Mathf.PI * 2f / Segments;
            Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            vertices[i * 2] = dir * outer;
            vertices[i * 2 + 1] = dir * inner;

            int next = (i + 1) % Segments;
            int t = i * 6;
            // 위(+y)에서 보이도록 시계 방향
            triangles[t] = i * 2;
            triangles[t + 1] = i * 2 + 1;
            triangles[t + 2] = next * 2;
            triangles[t + 3] = next * 2;
            triangles[t + 4] = i * 2 + 1;
            triangles[t + 5] = next * 2 + 1;
        }

        Mesh mesh = new Mesh { name = "NC_SideRing", vertices = vertices, triangles = triangles };
        mesh.RecalculateBounds();
        mesh.RecalculateNormals();
        Meshes[key] = mesh;
        return mesh;
    }
}
