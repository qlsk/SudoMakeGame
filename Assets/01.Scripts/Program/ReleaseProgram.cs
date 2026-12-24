using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 지금 배포하면 받을 값을 실시간으로 보여 주고, Enter를 누를 때마다 가진 패키지를 모두 배포하는 프로그램
public class ReleaseProgram : IProgram
{
    // 미리보기를 다시 그리는 간격(초)
    private const float RefreshSeconds = 0.2f;

    // 배포 결과가 0에서 끝까지 올라가는 시간과 그동안 다시 그리는 간격(초)
    private const float RollSeconds = 0.6f;
    private const float RollRefreshSeconds = 0.05f;

    private const string StatusText = "release  Enter 배포";

    private readonly GameState _state;
    private readonly ReleaseScreen _screen = new();

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

    // 다음 배포 전까지 아래에 남기는 마지막 결과(없으면 null)와 안내
    private ReleaseResult _lastResult;
    private string _message = string.Empty;

    private TerminalSession _session;

    // 마지막으로 그린 뒤 흐른 시간
    private float _elapsedSeconds;

    // 마지막 결과가 끝까지 올라가기까지 남은 시간(초)
    private float _rollSeconds;

    public ReleaseProgram(GameState state)
    {
        _state = state;
    }

    public void Start(TerminalSession session)
    {
        // 미리보기와 상태 줄 표시
        _session = session;
        _session.SetStatus(StatusText);
        Render();
    }

    public void HandleKey(Key key)
    {
        // Enter만 배포로 받음
        if (key is Key.Enter or Key.NumpadEnter)
        {
            Release();
        }
    }

    public void HandleLine(string line)
    {
        // 입력줄을 켜지 않으므로 받을 줄이 없음
    }

    public void Tick(float deltaTime)
    {
        // 다른 pane의 빌드나 시간이 바꾼 값을 정해진 간격마다 반영
        // 결과가 올라가는 동안에는 더 자주 그림
        _elapsedSeconds += deltaTime;
        bool isRolling = _rollSeconds > 0f;
        _rollSeconds = Math.Max(0f, _rollSeconds - deltaTime);
        bool isRollFinished = isRolling && _rollSeconds <= 0f;
        if (isRollFinished || _elapsedSeconds >= (isRolling ? RollRefreshSeconds : RefreshSeconds))
        {
            Render();
        }
    }

    public void Interrupt()
    {
        // 정리할 것이 없음
    }

    // 가진 패키지를 모두 배포하고 결과 표를 아래에 남긴다
    private void Release()
    {
        // 남은 패키지가 다음 빌드를 기다리는 동안에는 지난 결과를 그대로 둠(이유는 화면에 항상 보임)
        if (_state.IsReleaseLocked)
        {
            return;
        }

        _message = ReleaseResult.TryRelease(_state, out _lastResult)
            ? string.Empty
            : "배포할 패키지가 없습니다. 먼저 build로 빌드하세요.";
        _rollSeconds = _lastResult != null ? RollSeconds : 0f;
        Render();
    }

    // 미리보기 아래에 마지막 결과를 붙여 화면을 그린다
    private void Render()
    {
        _elapsedSeconds = 0f;
        _screen.Build(
            _lines,
            _session.Columns,
            _session.Rows,
            ReleaseResult.Preview(_state),
            _lastResult,
            1d - _rollSeconds / RollSeconds,
            _state.LiveStream,
            _state.IsReleaseLocked,
            _message);
        _session.SetScreen(_lines);
    }
}
