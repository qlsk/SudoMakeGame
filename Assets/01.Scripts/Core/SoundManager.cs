using UnityEngine;

// option의 타건음 설정을 이 PC에 저장하고 불러오는 클래스
[DefaultExecutionOrder(-80)]
public class SoundManager : SingletonBehaviour<SoundManager>
{
    private const string TypingSoundKey = "option.typingSound";
    private const string VolumeKey = "option.volume";

    // 타건음 켜기/끄기와 볼륨(진행 데이터와 따로 PC에 남음)
    public OptionSettings Settings { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        if (Instance != this)
        {
            return;
        }

        // 저장된 설정이 없으면 기본값(켜짐, 70)
        bool isTypingSoundOn = PlayerPrefs.GetInt(TypingSoundKey, 1) == 1;
        int volume = PlayerPrefs.GetInt(VolumeKey, OptionSettings.DefaultVolume);
        Settings = new OptionSettings(isTypingSoundOn, volume);
        Settings.Changed += SaveSettings;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (Settings != null)
        {
            Settings.Changed -= SaveSettings;
        }
    }

    // 바뀐 설정을 바로 PC에 남긴다
    private void SaveSettings()
    {
        PlayerPrefs.SetInt(TypingSoundKey, Settings.IsTypingSoundOn ? 1 : 0);
        PlayerPrefs.SetInt(VolumeKey, Settings.Volume);
        PlayerPrefs.Save();
    }
}
