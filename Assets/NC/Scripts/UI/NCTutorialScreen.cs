using System;
using UnityEngine;

/// <summary>
/// 튜토리얼 창의 장 넘기기. NCTutorialView와 같은 오브젝트(UI_Tutorial 루트)에 붙인다.
///  - 창이 켜질 때마다 1장부터 보여 준다.
///  - [이전]·[다음]으로 장을 바꾸고, 첫 장에선 [이전]을, 마지막 장에선 [다음]을 숨긴다.
/// 장 내용(그림·제목·설명)은 코드가 아니라 Inspector의 Pages 목록에서 고친다.
/// 창 열기·닫기는 NCMainScreen이 맡는다.
/// </summary>
[RequireComponent(typeof(NCTutorialView))]
public class NCTutorialScreen : MonoBehaviour
{
    [Serializable]
    public class Page
    {
        [Tooltip("플레이 장면 그림")]
        public Sprite image;
        [Tooltip("장 제목")]
        public string title;
        [Tooltip("장 설명")]
        [TextArea(2, 5)]
        public string description;
    }

    [Tooltip("튜토리얼 장 목록(위에서부터 1장, 2장, …)")]
    [SerializeField] private Page[] _pages = Array.Empty<Page>();

    private NCTutorialView _view;
    private int _index; // 지금 보이는 장 번호(0부터)

    private void Awake()
    {
        _view = GetComponent<NCTutorialView>();
    }

    private void OnEnable()
    {
        if (_view.PrevButton != null) _view.PrevButton.onClick.AddListener(OnPrev);
        if (_view.NextButton != null) _view.NextButton.onClick.AddListener(OnNext);
        Show(0); // 열 때마다 처음부터
    }

    private void OnDisable()
    {
        // 이벤트 구독 해제 (규칙: += 하면 반드시 -=)
        if (_view.PrevButton != null) _view.PrevButton.onClick.RemoveListener(OnPrev);
        if (_view.NextButton != null) _view.NextButton.onClick.RemoveListener(OnNext);
    }

    private void OnPrev() => Show(_index - 1);

    private void OnNext() => Show(_index + 1);

    /// <summary>index 장을 화면에 채운다. 범위를 벗어나면 가장 가까운 장으로 맞춘다.</summary>
    private void Show(int index)
    {
        if (_pages.Length == 0)
        {
            return;
        }

        _index = Mathf.Clamp(index, 0, _pages.Length - 1);
        Page page = _pages[_index];

        if (_view.SceneImage != null) _view.SceneImage.sprite = page.image;
        if (_view.TitleText != null) _view.TitleText.text = page.title;
        if (_view.DescriptionText != null) _view.DescriptionText.text = page.description;

        // 더 갈 곳이 없는 쪽 버튼은 숨긴다
        if (_view.PrevButton != null) _view.PrevButton.gameObject.SetActive(_index > 0);
        if (_view.NextButton != null) _view.NextButton.gameObject.SetActive(_index < _pages.Length - 1);
    }
}
