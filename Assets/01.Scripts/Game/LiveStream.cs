using System;

// 배포한 뒤 잠깐 동안 키를 칠 때마다 팬을 더 주는 라이브 방송을 진행하는 클래스(공식은 GDD 8.2)
public class LiveStream
{
    private readonly GameState _state;

    // 방송을 시작한 배포로 얻은 팬
    private double _releasedFans;

    // 방송이 끝나기까지 남은 시간(초)
    public double RemainingSeconds { get; private set; }
    public bool IsLive => RemainingSeconds > 0d;

    // 이번 방송으로 더 얻은 팬
    public double GainedFans { get; private set; }

    public LiveStream(GameState state)
    {
        _state = state;
    }

    // 배포로 얻은 팬을 기준으로 방송을 시작한다(방송 중이면 새 배포로 바꾸고 시간을 다시 셈)
    public void Start(double releasedFans)
    {
        if (_state.HasSkill(SkillType.LiveStream))
        {
            _releasedFans = releasedFans;
            GainedFans = 0d;
            RemainingSeconds = _state.Balance.LiveStreamSeconds;
        }
    }

    // 방송 중이면 키 1번만큼 팬을 얻는다
    public void Type()
    {
        if (IsLive)
        {
            double fans = _releasedFans * _state.LiveStreamFanRate;
            GainedFans += fans;
            _state.Add(ResourceType.Fans, fans);
        }
    }

    // 흐른 시간만큼 방송을 진행한다
    public void Tick(double deltaTime)
    {
        RemainingSeconds = Math.Max(0d, RemainingSeconds - deltaTime);
    }

    // 방송을 끈다
    public void Stop()
    {
        RemainingSeconds = 0d;
    }
}
