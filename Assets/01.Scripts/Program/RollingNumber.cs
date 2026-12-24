// 늘어난 값을 한 번에 바꾸지 않고 잠깐 동안 올라가며 보이게 하는 숫자
public class RollingNumber
{
    // 새 값까지 올라가는 시간(초)
    public const float RollSeconds = 0.3f;

    // 이보다 적게 늘면 올라가는 모습이 보이지 않으므로 바로 바꿈
    private const double MinRollAmount = 10d;

    private double _target;
    private float _remainingSeconds;

    // 지금 화면에 보일 값(실제 값보다 커지지 않음)
    public double Value { get; private set; }

    public bool IsRolling => _remainingSeconds > 0f;

    public RollingNumber(double value)
    {
        Value = value;
        _target = value;
    }

    // 보일 값을 정한다(쓴 재화가 남아 보이지 않도록 줄어든 값은 바로 보임)
    public void SetTarget(double target)
    {
        if (target == _target)
        {
            return;
        }

        _target = target;
        if (target - Value < MinRollAmount)
        {
            Value = target;
            _remainingSeconds = 0f;
        }
        else
        {
            _remainingSeconds = RollSeconds;
        }
    }

    // 흐른 시간만큼 새 값에 다가간다
    public void Tick(float deltaTime)
    {
        if (!IsRolling)
        {
            return;
        }

        // 남은 시간이 다 되면 소수 오차 없이 새 값에 맞춤
        if (deltaTime >= _remainingSeconds)
        {
            Value = _target;
            _remainingSeconds = 0f;
            return;
        }

        Value += (_target - Value) * (deltaTime / _remainingSeconds);
        _remainingSeconds -= deltaTime;
    }
}
