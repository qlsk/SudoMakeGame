using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// option의 타건음 설정을 이 PC에 저장하고, 키를 누를 때마다 타건음을 내는 클래스
[DefaultExecutionOrder(-80)]
public class SoundManager : SingletonBehaviour<SoundManager>
{
    private const string TypingSoundKey = "option.typingSound";
    private const string VolumeKey = "option.volume";

    // 미리 만들어 둘 타건음 샘플 수와 샘플링 주파수
    private const int TypingClipCount = 6;
    private const int SampleRate = 44100;

    // 같은 샘플이 반복돼도 단조롭지 않게 바꿀 음높이 범위
    private const float MinPitch = 0.92f;
    private const float MaxPitch = 1.08f;

    // 타건음을 낼 오디오 소스
    [SerializeField] private AudioSource _audioSource;

    // 무작위로 고를 타건음 샘플
    private AudioClip[] _typingClips;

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
        CreateTypingClips();
    }

    private void Update()
    {
        // 이번 프레임에 실제 키를 하나라도 눌렀으면 한 번만 소리를 냄
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && HasNewKeyPress(keyboard))
        {
            PlayTypingSound();
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (Settings != null)
        {
            Settings.Changed -= SaveSettings;
        }

        // 코드로 만든 샘플은 직접 지움
        if (_typingClips != null)
        {
            foreach (AudioClip clip in _typingClips)
            {
                Destroy(clip);
            }
        }
    }

    // 설정을 따라 무작위 샘플과 음높이로 타건음을 낸다
    private void PlayTypingSound()
    {
        if (!Settings.IsTypingSoundOn || Settings.Volume == 0)
        {
            return;
        }

        AudioClip clip = _typingClips[Random.Range(0, _typingClips.Length)];
        _audioSource.pitch = Random.Range(MinPitch, MaxPitch);
        _audioSource.PlayOneShot(clip, (float)Settings.Volume / OptionSettings.MaxVolume);
    }

    // 실제 키(IME 상태 값 제외) 중 이번 프레임에 새로 누른 것이 있는지 확인한다
    private static bool HasNewKeyPress(Keyboard keyboard)
    {
        foreach (KeyControl key in keyboard.allKeys)
        {
            if (!key.synthetic && key.wasPressedThisFrame)
            {
                return true;
            }
        }

        return false;
    }

    // 조금씩 다른 타건음 샘플을 만든다
    private void CreateTypingClips()
    {
        _typingClips = new AudioClip[TypingClipCount];
        for (int i = 0; i < TypingClipCount; i++)
        {
            float[] samples = TypingSoundSynth.Create(i, SampleRate);
            AudioClip clip = AudioClip.Create($"Typing{i}", samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            _typingClips[i] = clip;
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
