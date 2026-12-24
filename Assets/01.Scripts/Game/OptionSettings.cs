using System;

// option에서 정하는 타건음 켜기/끄기, 볼륨, 배경음악 볼륨, 화면 흔들림(진행 데이터가 아니라 PC에 저장, GDD 3.7)
public class OptionSettings
{
    public const int DefaultVolume = 70;
    public const int DefaultMusicVolume = 50;
    public const int MaxVolume = 100;

    // 볼륨을 맞추고 한 번에 조절하는 단위(예: 74 → 70)
    public const int VolumeStep = 10;

    // 설정이 바뀌었을 때 알림(저장과 다른 pane의 화면 갱신)
    public event Action Changed;

    // 키를 누를 때 타건음을 낼지 여부
    public bool IsTypingSoundOn { get; private set; }

    // 타건음과 효과음 볼륨(0~100, 10 단위)
    public int Volume { get; private set; }

    // 배경음악 볼륨(0~100, 10 단위, 0이면 들리지 않음)
    public int MusicVolume { get; private set; }

    // 크리티컬이 터질 때 화면을 흔들지 여부
    public bool IsScreenShakeOn { get; private set; }

    public OptionSettings(
        bool isTypingSoundOn = true,
        int volume = DefaultVolume,
        bool isScreenShakeOn = true,
        int musicVolume = DefaultMusicVolume)
    {
        IsScreenShakeOn = isScreenShakeOn;
        IsTypingSoundOn = isTypingSoundOn;
        Volume = RoundVolume(volume);
        MusicVolume = RoundVolume(musicVolume);
    }

    // 타건음을 켜거나 끈다
    public void ToggleTypingSound()
    {
        IsTypingSoundOn = !IsTypingSoundOn;
        Changed?.Invoke();
    }

    // 화면 흔들림을 켜거나 끈다
    public void ToggleScreenShake()
    {
        IsScreenShakeOn = !IsScreenShakeOn;
        Changed?.Invoke();
    }

    // 볼륨을 0~100 안에서 10 단위로 내려 맞춘다
    public void SetVolume(int volume)
    {
        Volume = RoundVolume(volume);
        Changed?.Invoke();
    }

    // 배경음악 볼륨을 0~100 안에서 10 단위로 내려 맞춘다
    public void SetMusicVolume(int volume)
    {
        MusicVolume = RoundVolume(volume);
        Changed?.Invoke();
    }

    // 0~100으로 자른 뒤 10 단위로 내린다
    private static int RoundVolume(int volume)
    {
        return Math.Clamp(volume, 0, MaxVolume) / VolumeStep * VolumeStep;
    }
}
