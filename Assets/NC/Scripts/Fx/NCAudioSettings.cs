using UnityEngine;

/// <summary>
/// 내 PC의 음량 설정(설정창 슬라이더). PlayerPrefs에 저장해 다음 실행에도 남는다. 네트워크와 무관.
///  - Bgm: 배경음악(NCMusic) + 대기실·결과 알림음(NCUi.PlaySound의 bgm_* 소리)
///  - Effect: 사격·명중·피격 등 효과음(NCSfx)
/// </summary>
public static class NCAudioSettings
{
    private const string BgmKey = "NC.Volume.Bgm";
    private const string EffectKey = "NC.Volume.Effect";
    private const float DefaultVolume = 1f;

    public static float Bgm
    {
        get => PlayerPrefs.GetFloat(BgmKey, DefaultVolume);
        set => PlayerPrefs.SetFloat(BgmKey, Mathf.Clamp01(value));
    }

    public static float Effect
    {
        get => PlayerPrefs.GetFloat(EffectKey, DefaultVolume);
        set => PlayerPrefs.SetFloat(EffectKey, Mathf.Clamp01(value));
    }

    /// <summary>슬라이더를 놓았을 때 디스크에 쓴다.</summary>
    public static void Save() => PlayerPrefs.Save();
}
