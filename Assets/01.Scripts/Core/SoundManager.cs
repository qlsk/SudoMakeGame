using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// option의 타건음 설정을 이 PC에 저장하고, 키를 누를 때마다, 그리고 누르고 있는 동안 타건음을 내는 클래스
[DefaultExecutionOrder(-80)]
public class SoundManager : SingletonBehaviour<SoundManager>
{
    private const string TypingSoundKey = "option.typingSound";
    private const string VolumeKey = "option.volume";

    // 타건음을 낼 오디오 소스
    [SerializeField] private AudioSource _audioSource;

    // 무작위로 고를 타건음 샘플(실제 키보드를 녹음한 소리)
    [SerializeField] private AudioClip[] _typingClips;

    // 키를 누르고 있을 때 타건음을 반복할 때를 정함
    private readonly KeyRepeater _soundRepeater = new();

    // 마지막으로 누른 뒤 아직 떼지 않은 키(없으면 None)
    private Key _heldKey;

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

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        // 이번 프레임에 실제 키를 하나라도 눌렀거나 누르고 있는 키가 반복될 때 한 번만 소리를 냄
        bool hasNewKey = HasNewKeyPress(keyboard);
        UpdateHeldKey(keyboard);
        bool isRepeated = _soundRepeater.Tick((int)_heldKey, Time.unscaledDeltaTime);
        if (hasNewKey || isRepeated)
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
    }

    // 설정을 따라 무작위 샘플로 타건음을 낸다(빨리 치면 앞 소리와 겹쳐서 남)
    private void PlayTypingSound()
    {
        if (!Settings.IsTypingSoundOn || Settings.Volume == 0)
        {
            return;
        }

        AudioClip clip = _typingClips[Random.Range(0, _typingClips.Length)];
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

    // 마지막으로 누른 키를 떼지 않았는지 확인한다(Shift, Ctrl 등은 누르고 있어도 반복하지 않음)
    private void UpdateHeldKey(Keyboard keyboard)
    {
        foreach (KeyControl key in keyboard.allKeys)
        {
            if (!key.synthetic && key.wasPressedThisFrame && !InputHandler.IsModifierKey(key.keyCode))
            {
                _heldKey = key.keyCode;
            }
        }

        // Ctrl 단축키는 한 번만 실행되므로 소리도 반복하지 않음
        if (_heldKey != Key.None && (!keyboard[_heldKey].isPressed || keyboard.ctrlKey.isPressed))
        {
            _heldKey = Key.None;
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
