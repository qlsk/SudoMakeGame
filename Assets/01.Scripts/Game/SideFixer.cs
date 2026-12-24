using System;
using System.Collections.Generic;

// debug에서 고치던 버그를 code와 build에서 친 키로도 고치는 클래스(멀티태스킹 스킬)
public class SideFixer
{
    // 0.1을 열 번 더해도 1이 되지 않는 소수 오차의 허용치
    private const double KeyTolerance = 1e-9;

    private readonly GameState _state;
    private readonly BugFixer _fixer;

    // debug 화면마다 고치고 있는 버그(먼저 시작한 순서)
    private readonly List<Bug> _targets = new();

    // 아직 키 1번이 되지 않은 양
    private double _keys;

    public SideFixer(GameState state)
    {
        _state = state;
        _fixer = new BugFixer(state);
    }

    // debug에서 고치기 시작한 버그를 넣는다
    public void Add(Bug bug)
    {
        _targets.Add(bug);
    }

    // debug에서 그만 고치는 버그를 뺀다(여러 debug에서 함께 고치던 버그면 하나만 뺌)
    public void Remove(Bug bug)
    {
        _targets.Remove(bug);
    }

    // code나 build에서 친 키 1번을 스킬 비율만큼 모아 버그를 고친다
    public void Type()
    {
        // debug를 여러 개 띄워도 가장 먼저 시작한 버그 하나만 고침
        Bug bug = _targets.Find(item => item.State == BugState.Open);
        if (bug == null)
        {
            // 고치던 버그가 없는 동안에는 키를 모아 두지 않음
            _keys = 0d;
            return;
        }

        // 키 1번이 찰 때마다 직접 친 것처럼 고침
        _keys += _state.SideFixKeysPerKey;
        while (_keys >= 1d - KeyTolerance)
        {
            _keys = Math.Max(0d, _keys - 1d);
            if (_fixer.Advance(bug, out double reward))
            {
                bug.SideReward = reward;
            }
        }
    }

    // 고치던 버그와 모으던 키를 버린다
    public void Reset()
    {
        _targets.Clear();
        _keys = 0d;
    }
}
