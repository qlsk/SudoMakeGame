// 시간이 흐르는 만큼 오래된 버그부터 대신 고치는 클래스(자동 디버깅 스킬)
public class AutoDebugger
{
    private readonly GameState _state;
    private readonly BugFixer _fixer;

    // 아직 키 1번이 되지 않은 양
    private double _keys;

    public AutoDebugger(GameState state)
    {
        _state = state;
        _fixer = new BugFixer(state);
    }

    // 흐른 시간만큼 키를 모아 버그를 고친다
    public void Tick(double deltaTime)
    {
        // 고칠 버그가 없는 동안에는 키를 모아 두지 않음
        if (_state.Bugs.Items.Count == 0)
        {
            _keys = 0d;
            return;
        }

        // 키 1번이 찰 때마다 가장 오래된 버그를 고침
        _keys += _state.AutoFixKeysPerSecond * deltaTime;
        while (_keys >= 1d && _state.Bugs.Items.Count > 0)
        {
            _keys--;
            _fixer.Advance(_state.Bugs.Items[0], out _);
        }
    }

    // 모으던 키를 버린다
    public void Reset()
    {
        _keys = 0d;
    }
}
