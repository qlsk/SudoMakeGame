// 방향키를 누르고 있는 동안 반복할 때를 정하는 클래스(처음 누른 입력은 세지 않음)
public class KeyRepeater
{
    // 누른 뒤 반복을 시작하기까지의 시간과 반복 간격(초)
    private const float DelaySeconds = 0.4f;
    private const float IntervalSeconds = 0.05f;

    private int _direction;
    private float _remainingSeconds;

    // 누르고 있는 방향(위 -1, 아래 1, 없으면 0)과 흐른 시간을 받아 이번에 반복할지 돌려준다
    public bool Tick(int direction, float deltaTime)
    {
        // 새로 누르거나 방향이 바뀌면 처음부터 다시 기다림
        if (direction != _direction)
        {
            _direction = direction;
            _remainingSeconds = DelaySeconds;
            return false;
        }

        if (direction == 0)
        {
            return false;
        }

        _remainingSeconds -= deltaTime;
        if (_remainingSeconds > 0f)
        {
            return false;
        }

        // 화면이 잠깐 멈췄어도 한꺼번에 여러 칸을 움직이지 않음
        _remainingSeconds = IntervalSeconds;
        return true;
    }
}
