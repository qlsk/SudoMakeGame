using System.Collections.Generic;
using UnityEngine.InputSystem;

// 재화와 능력치를 htop처럼 실시간으로 보여 주는 프로그램
public class StatsProgram : IProgram
{
    // 화면을 다시 그리는 간격(초)
    private const float RefreshSeconds = 0.2f;

    // 재화가 올라가는 동안 다시 그리는 간격(초)
    private const float RollRefreshSeconds = 0.05f;

    private const string StatusText = "stats";

    private readonly GameState _state;
    private readonly StatsScreen _screen;

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

    private TerminalSession _session;

    // 마지막으로 그린 뒤 흐른 시간
    private float _elapsedSeconds;

    public StatsProgram(GameState state)
    {
        _state = state;
        _screen = new StatsScreen(state);
    }

    public void Start(TerminalSession session)
    {
        // 처음 실행하면 build가 열림
        _state.MarkStatsRun();

        // 첫 화면과 상태 줄 표시
        _session = session;
        _session.SetStatus(StatusText);
        Render();
    }

    public void HandleKey(Key key)
    {
        // 보여 주기만 하는 프로그램이라 받을 키가 없음
    }

    public void HandleLine(string line)
    {
        // 입력줄을 켜지 않으므로 받을 줄이 없음
    }

    public void Tick(float deltaTime)
    {
        // 정해진 간격마다 최신 값으로 다시 그림(재화가 올라가는 동안에는 더 자주)
        _elapsedSeconds += deltaTime;
        bool isRolling = _screen.TickAmounts(deltaTime);
        if (_elapsedSeconds >= (isRolling ? RollRefreshSeconds : RefreshSeconds))
        {
            Render();
        }
    }

    public void Interrupt()
    {
        // 정리할 것이 없음
    }

    // 현재 값으로 화면을 그린다
    private void Render()
    {
        _elapsedSeconds = 0f;
        _screen.Build(_session.Columns, _session.Rows, _lines);
        _session.SetScreen(_lines);
    }
}
