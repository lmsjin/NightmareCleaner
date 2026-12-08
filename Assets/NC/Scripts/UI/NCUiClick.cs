using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 모든 UI 버튼의 클릭음(내 화면만). 버튼마다 연결하지 않고, 마우스 왼쪽을 누른 순간 커서 아래 맨 위 UI가
/// 누를 수 있는 버튼이면 소리를 낸다. 타이틀·게임 씬, 프리팹·코드로 만든 버튼 모두 해당한다.
/// 음량은 설정창 효과음(NCAudioSettings.Effect).
/// </summary>
public class NCUiClick : MonoBehaviour
{
    private const string ClipPath = "Audio/bgm_uiclick";
    private const float Volume = 0.6f;

    private readonly List<RaycastResult> _hits = new List<RaycastResult>();
    private AudioSource _audio;
    private AudioClip _clip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        var go = new GameObject("NCUiClick");
        DontDestroyOnLoad(go);
        go.AddComponent<NCUiClick>();
    }

    private void Awake()
    {
        _audio = gameObject.AddComponent<AudioSource>();
        _audio.playOnAwake = false;
        _clip = Resources.Load<AudioClip>(ClipPath);
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        EventSystem events = EventSystem.current;
        if (mouse == null || events == null || _clip == null || mouse.leftButton.wasPressedThisFrame == false)
        {
            return;
        }

        var pointer = new PointerEventData(events) { position = mouse.position.ReadValue() };
        _hits.Clear();
        events.RaycastAll(pointer, _hits);
        if (_hits.Count == 0)
        {
            return;
        }

        // 맨 위 UI가 버튼(또는 버튼의 글자·그림)일 때만
        Button button = _hits[0].gameObject.GetComponentInParent<Button>();
        if (button != null && button.IsInteractable())
        {
            _audio.PlayOneShot(_clip, Volume * NCAudioSettings.Effect);
        }
    }
}
