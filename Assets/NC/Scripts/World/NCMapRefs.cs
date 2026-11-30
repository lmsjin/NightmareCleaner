using UnityEngine;

/// <summary>
/// 맵 구성 요소 연결(씬의 Map 루트에 붙인다). 코드가 오브젝트 이름으로 맵을 찾지 않도록 Inspector에서 연결한다.
/// 맵을 바꾸면 여기 연결만 새 맵으로 바꾸면 된다(원형 투시 NCWallFade가 읽는다).
/// </summary>
public class NCMapRefs : MonoBehaviour
{
    public static NCMapRefs Instance { get; private set; }

    [Tooltip("벽 모델 루트. 아래 렌더러는 바닥(floorNameMarker)을 빼고 모두 원형 투시 대상")]
    public Transform walls;
    [Tooltip("벽 모델 안에서 이 글자가 이름에 들어간 렌더러는 바닥으로 보고 투시하지 않는다")]
    public string floorNameMarker = "_Plan";
    [Tooltip("가구 루트. 키 큰 가구만 원형 투시 대상")]
    public Transform furniture;

    private void Awake()
    {
        Instance = this;
        if (walls == null)
        {
            Debug.LogError("[NCMapRefs] 벽 루트(walls)가 연결되지 않았습니다. 원형 투시가 꺼집니다.", this);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
