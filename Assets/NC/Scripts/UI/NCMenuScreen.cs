using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 인게임 설정창(Esc). 아트 프리팹 UI_Option, 나가기 확인은 UI_Popup(Resources/UI/Scenes).
///  - 멀티 게임이라 시간을 멈추지 않는다(Time.timeScale 변경 없음). 메뉴를 연 사람의 게임 입력만 막는다.
///  - [돌아가기] 닫기 / [나가기] → 팝업 [확인] 경기 나가기, [취소] 팝업만 닫기
///  - 배경음악·효과음 슬라이더 → NCAudioSettings(내 PC에 저장)
/// 열릴 때마다 프리팹의 Animator가 열림 애니메이션을 처음부터 재생한다(DisableAnimatorOnEnd).
/// </summary>
public class NCMenuScreen
{
    private const string OptionPath = "UI/Scenes/UI_Option";
    private const string PopupPath = "UI/Scenes/UI_Popup";

    private readonly GameObject _option;
    private readonly GameObject _popup;

    public bool IsOpen => _option != null && _option.activeSelf;
    public bool IsPopupOpen => _popup != null && _popup.activeSelf;

    public NCMenuScreen(RectTransform canvas)
    {
        NCOptionView option = NCUiKit.InstantiateView<NCOptionView>(OptionPath, canvas);
        if (option != null)
        {
            _option = option.gameObject;
            option.ContinueButton.onClick.AddListener(Close);
            option.ExitButton.onClick.AddListener(OpenPopup);
            BindVolume(option.BgmSlider, NCAudioSettings.Bgm, v => NCAudioSettings.Bgm = v);
            BindVolume(option.EffectSlider, NCAudioSettings.Effect, v => NCAudioSettings.Effect = v);
        }

        NCPopupView popup = NCUiKit.InstantiateView<NCPopupView>(PopupPath, canvas);
        if (popup != null)
        {
            _popup = popup.gameObject;
            popup.OkButton.onClick.AddListener(Leave);
            popup.CancelButton.onClick.AddListener(ClosePopup);
        }
    }

    /// <summary>음량 슬라이더를 NCAudioSettings에 연결한다(타이틀 설정창도 같이 쓴다).</summary>
    public static void BindVolume(Slider slider, float value, Action<float> set)
    {
        if (slider == null)
        {
            return;
        }

        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(v =>
        {
            set(v);
            NCAudioSettings.Save();
        });
    }

    public void Open()
    {
        if (_option == null)
        {
            return;
        }

        _option.SetActive(true);
        _option.transform.SetAsLastSibling();
    }

    /// <summary>설정창과 팝업을 모두 닫는다.</summary>
    public void Close()
    {
        ClosePopup();
        if (_option != null)
        {
            _option.SetActive(false);
        }
    }

    public void OpenPopup()
    {
        if (_popup == null)
        {
            return;
        }

        _popup.SetActive(true);
        _popup.transform.SetAsLastSibling(); // 설정창 위
    }

    public void ClosePopup()
    {
        if (_popup != null)
        {
            _popup.SetActive(false);
        }
    }

    private void Leave()
    {
        Close();
        NCLauncher.Instance?.Leave();
    }
}

/// <summary>
/// 확인 팝업(UI 기획서 18장: 나가기 확인 · 기본 선택은 취소 · 아래 화면 클릭 차단). 코드로 만든 모양.
/// 지금은 대기실 나가기가 쓴다(인게임 나가기는 NCMenuScreen의 UI_Popup).
/// </summary>
public class NCConfirmPopup
{
    private readonly GameObject _root;
    private readonly TextMeshProUGUI _message;
    private readonly TextMeshProUGUI _confirmLabel;
    private readonly Button _cancel;
    private Action _onConfirm;

    public bool IsOpen => _root.activeSelf;

    public NCConfirmPopup(RectTransform canvas)
    {
        RectTransform root = NCUiKit.NewRect("ConfirmPopup", canvas);
        NCUiKit.Stretch(root);
        _root = root.gameObject;

        Image dim = NCUiKit.NewImage("Dim", root, null, new Color(0f, 0f, 0f, 0.5f));
        NCUiKit.Stretch(dim.rectTransform);
        dim.raycastTarget = true; // 아래 화면 클릭 차단

        RectTransform panel = NCUiKit.NewPanel("Panel", root, deep: true);
        NCUiKit.Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 260f));
        panel.Find("Frame").GetComponent<Image>().color = NCStyle.Brass;

        _message = NCUiKit.NewText("Message", panel, "", NCStyle.FontGuide, NCStyle.Text);
        NCUiKit.Place(_message.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(500f, 100f));
        _message.textWrappingMode = TextWrappingModes.Normal;

        _cancel = NCUiKit.NewButton("Cancel", panel, "취소", true, Hide);
        NCUiKit.Place((RectTransform)_cancel.transform, new Vector2(0.5f, 0f), new Vector2(-120f, 30f), new Vector2(210f, 62f));

        Button confirm = NCUiKit.NewButton("Confirm", panel, "확인", false, Confirm);
        NCUiKit.Place((RectTransform)confirm.transform, new Vector2(0.5f, 0f), new Vector2(120f, 30f), new Vector2(210f, 62f));
        _confirmLabel = confirm.transform.Find("Label").GetComponent<TextMeshProUGUI>();

        _root.SetActive(false);
    }

    public void Show(string message, string confirmLabel, Action onConfirm)
    {
        _message.text = message;
        _confirmLabel.text = confirmLabel;
        _onConfirm = onConfirm;
        _root.SetActive(true);
        _root.transform.SetAsLastSibling();
        _cancel.Select(); // 기본 포커스는 취소
    }

    public void Hide()
    {
        _root.SetActive(false);
        _onConfirm = null;
    }

    private void Confirm()
    {
        Action action = _onConfirm;
        Hide();
        action?.Invoke();
    }
}
