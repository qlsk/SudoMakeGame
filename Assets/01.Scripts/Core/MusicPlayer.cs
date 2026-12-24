using UnityEngine;

// 배경음악을 목록 순서대로 끊임없이 이어서 틀고, option의 배경음악 볼륨을 따르는 클래스
public class MusicPlayer : MonoBehaviour
{
    // 곡이 끝난 뒤 다음 곡을 틀기까지 쉬는 시간(초)
    private const float GapSeconds = 1f;

    // 배경음악만 내는 오디오 소스
    [SerializeField] private AudioSource _source;

    // 차례로 틀 곡(앞뒤가 서서히 커지고 작아지게 편집되어 있어 그대로 이어 틂)
    [SerializeField] private AudioClip[] _clips;

    // SoundManager가 저장하고 불러오는 설정(씬이 닫힐 때 먼저 없어져도 구독을 해제할 수 있게 보관)
    private OptionSettings _settings;

    // 지금 틀고 있는 곡의 순서
    private int _index;

    // 소리가 멈춘 채로 흐른 시간(초)
    private float _silentSeconds;

    private void Start()
    {
        // 저장된 볼륨을 맞춘 뒤 첫 곡부터 시작
        _settings = SoundManager.Instance.Settings;
        _settings.Changed += ApplyVolume;
        ApplyVolume();
        PlayCurrent();
    }

    private void Update()
    {
        // 창을 벗어났다 돌아온 순간처럼 잠깐 멈춘 것은 끝난 것으로 보지 않음
        _silentSeconds = _source.isPlaying ? 0f : _silentSeconds + Time.deltaTime;
        if (_silentSeconds >= GapSeconds)
        {
            _silentSeconds = 0f;
            _index = (_index + 1) % _clips.Length;
            PlayCurrent();
        }
    }

    private void OnDestroy()
    {
        if (_settings != null)
        {
            _settings.Changed -= ApplyVolume;
        }
    }

    private void PlayCurrent()
    {
        _source.clip = _clips[_index];
        _source.Play();
    }

    // 볼륨이 0이면 들리지 않게만 하고 곡은 계속 흐르게 둔다
    private void ApplyVolume()
    {
        _source.volume = (float)_settings.MusicVolume / OptionSettings.MaxVolume;
    }
}
