using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// option의 소리와 화면 설정을 이 PC에 저장하고, 키를 누를 때마다, 그리고 누르고 있는 동안 타건음을, 게임에서 일이 생기면 효과음을 내는 클래스
[DefaultExecutionOrder(-80)]
public class SoundManager : SingletonBehaviour<SoundManager>
{
    private const string TypingSoundKey = "option.typingSound";
    private const string VolumeKey = "option.volume";
    private const string MusicVolumeKey = "option.musicVolume";
    private const string ScreenShakeKey = "option.screenShake";

    // 데미지를 키우지 않은 크리티컬의 크기와, 끝까지 키웠을 때 높아지는 정도
    private const float MinCriticalVolume = 0.75f;
    private const float CriticalPitchRange = 0.25f;

    // 빌드 크리티컬은 결과가 뜨는 때와 어긋나지 않게 크기만 바꿈
    private const float MinBuildCriticalVolume = 0.8f;

    // 몰입 폭발처럼 크리티컬이 이어질 때 효과음이 뭉치지 않게 두는 최소 간격(초)
    private const float CriticalInterval = 0.08f;

    // 몰입 단계가 하나 오를 때마다 타건음이 높아지는 정도
    private const float PitchPerFlowStage = 0.04f;

    // 타건음과 효과음을 낼 오디오 소스(높낮이가 서로 번지지 않게 타건음, 크리티컬, 나머지를 나눔)
    [SerializeField] private AudioSource _audioSource;
    [SerializeField] private AudioSource _criticalSource;
    [SerializeField] private AudioSource _effectSource;

    // 무작위로 고를 타건음 샘플(실제 키보드를 녹음한 소리)
    [SerializeField] private AudioClip[] _typingClips;

    // 코드 크리티컬, 빌드 완료, 빌드 크리티컬, 배포, 스킬 구매 효과음
    [SerializeField] private AudioClip _criticalClip;
    [SerializeField] private AudioClip _buildCompleteClip;
    [SerializeField] private AudioClip _buildCriticalClip;
    [SerializeField] private AudioClip _releaseClip;
    [SerializeField] private AudioClip _purchaseClip;

    // 키를 누르고 있을 때 타건음을 반복할 때를 정함
    private readonly KeyRepeater _soundRepeater = new();

    // 마지막으로 누른 뒤 아직 떼지 않은 키(없으면 None)
    private Key _heldKey;

    // 효과음을 낼 일을 알려 주는 게임 상태(씬이 닫힐 때 먼저 없어져도 구독을 해제할 수 있게 보관)
    private GameState _state;

    // 마지막으로 크리티컬 효과음을 낸 때(초)
    private float _lastCriticalTime = float.MinValue;

    // 타건음, 볼륨, 배경음악 볼륨, 화면 흔들림(진행 데이터와 따로 PC에 남음)
    public OptionSettings Settings { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        if (Instance != this)
        {
            return;
        }

        // 저장된 설정이 없으면 기본값(켜짐, 볼륨 70, 배경음악 50)
        bool isTypingSoundOn = PlayerPrefs.GetInt(TypingSoundKey, 1) == 1;
        int volume = PlayerPrefs.GetInt(VolumeKey, OptionSettings.DefaultVolume);
        int musicVolume = PlayerPrefs.GetInt(MusicVolumeKey, OptionSettings.DefaultMusicVolume);
        bool isScreenShakeOn = PlayerPrefs.GetInt(ScreenShakeKey, 1) == 1;
        Settings = new OptionSettings(isTypingSoundOn, volume, isScreenShakeOn, musicVolume);
        Settings.Changed += SaveSettings;

        // GameManager가 먼저 만든 게임 상태에서 효과음을 낼 일을 받음
        _state = GameManager.Instance.State;
        _state.EffectOccurred += PlayEffect;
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

        if (_state != null)
        {
            _state.EffectOccurred -= PlayEffect;
        }
    }

    // 설정을 따라 무작위 샘플로 타건음을 낸다(빨리 치면 앞 소리와 겹쳐서 남)
    private void PlayTypingSound()
    {
        if (Settings.IsTypingSoundOn)
        {
            _audioSource.pitch = 1f + _state.FlowStage * PitchPerFlowStage;
            Play(_audioSource, _typingClips[UnityEngine.Random.Range(0, _typingClips.Length)]);
        }
    }

    // 게임에서 생긴 일에 맞는 효과음을 낸다(타건음을 꺼도 나고 볼륨만 따름)
    private void PlayEffect(GameEffect effect)
    {
        if (effect == GameEffect.Critical)
        {
            // 너무 빨리 이어진 크리티컬은 건너뜀
            if (Time.unscaledTime - _lastCriticalTime < CriticalInterval)
            {
                return;
            }

            _lastCriticalTime = Time.unscaledTime;
            PlayCodeCritical();
            return;
        }

        if (effect == GameEffect.BuildCritical)
        {
            Play(_effectSource, _buildCriticalClip, Mathf.Lerp(MinBuildCriticalVolume, 1f, _state.BuildCriticalStrength));
            return;
        }

        Play(_effectSource, GetClip(effect));
    }

    // 데미지를 키운 만큼 크고 높은 코드 크리티컬 소리를 낸다
    private void PlayCodeCritical()
    {
        float strength = _state.CodeCriticalStrength;
        _criticalSource.pitch = 1f + strength * CriticalPitchRange;
        Play(_criticalSource, _criticalClip, Mathf.Lerp(MinCriticalVolume, 1f, strength));
    }

    private AudioClip GetClip(GameEffect effect)
    {
        return effect switch
        {
            GameEffect.BuildComplete => _buildCompleteClip,
            GameEffect.Release => _releaseClip,
            GameEffect.Purchase => _purchaseClip,
            _ => throw new ArgumentOutOfRangeException(nameof(effect), effect, "효과음이 없는 일입니다."),
        };
    }

    // option의 볼륨으로 소리를 한 번 낸다
    private void Play(AudioSource source, AudioClip clip, float volume = 1f)
    {
        if (Settings.Volume > 0)
        {
            source.PlayOneShot(clip, volume * Settings.Volume / OptionSettings.MaxVolume);
        }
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
        PlayerPrefs.SetInt(MusicVolumeKey, Settings.MusicVolume);
        PlayerPrefs.SetInt(ScreenShakeKey, Settings.IsScreenShakeOn ? 1 : 0);
        PlayerPrefs.Save();
    }
}
