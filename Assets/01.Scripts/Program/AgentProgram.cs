using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 배치된 AI Agent가 일하는 모습을 보여 주는 관찰 전용 화면(업무마다 이어받아 내용을 채움)
public abstract class AgentProgram : IProgram
{
    // 화면을 다시 그리는 간격(초)
    private const float RefreshSeconds = 0.1f;

    // 화면에 남기는 최대 줄 수
    private const int MaxLines = 60;

    protected const string WarningColor = "#F85149";
    protected const string SuccessColor = "#3FB950";

    // 화면에 쌓이는 줄
    private readonly List<string> _lines = new();

    // 마지막으로 그린 뒤 흐른 시간과 새로 그릴 것이 있는지 여부, 상태 줄에 표시 중인 값
    private float _elapsedSeconds;
    private bool _isChanged;
    private string _shownStatus;

    protected GameState State { get; }
    protected AgentWork Work => State.AgentWork;
    protected TerminalSession Session { get; private set; }

    // 화면에 그릴 줄
    protected virtual IReadOnlyList<string> Lines => _lines;

    // 보여 줄 업무
    protected abstract AgentTask Task { get; }

    protected AgentProgram(GameState state)
    {
        State = state;
    }

    // 업무에 맞는 화면을 만든다
    public static AgentProgram Create(GameState state, AgentTask task)
    {
        return task switch
        {
            AgentTask.Coding => new AgentCodeProgram(state),
            AgentTask.Build => new AgentBuildProgram(state),
            AgentTask.Release => new AgentReleaseProgram(state),
            AgentTask.Debugging => new AgentDebugProgram(state),
            _ => throw new ArgumentOutOfRangeException(nameof(task), task, "화면이 없는 업무입니다."),
        };
    }

    public void Start(TerminalSession session)
    {
        // 업무 소식을 받기 시작하고 첫 화면을 그림
        Session = session;
        Subscribe();
        Render();
    }

    public void HandleKey(Key key)
    {
        // 관찰 전용이라 키를 받지 않음
    }

    public void HandleLine(string line)
    {
        // 입력줄을 켜지 않으므로 받을 줄이 없음
    }

    public void Tick(float deltaTime)
    {
        // 정해진 간격마다 달라진 내용만 다시 그림
        _elapsedSeconds += deltaTime;
        if (_elapsedSeconds >= RefreshSeconds)
        {
            Advance(_elapsedSeconds);
            Render();
        }
    }

    public void Interrupt()
    {
        // 화면을 닫으면 더 이상 소식을 받지 않음
        Unsubscribe();
    }

    // 업무 소식을 받기 시작하고 그만 받는다
    protected virtual void Subscribe()
    {
    }

    protected virtual void Unsubscribe()
    {
    }

    // 다시 그리기 전에 흐른 시간만큼 화면 내용을 바꾼다
    protected virtual void Advance(float seconds)
    {
    }

    // 상태 줄에 보일 지금 하는 일을 만든다
    protected abstract string GetActivity();

    // 화면에 한 줄을 넣는다(다음에 그릴 때 보임)
    protected void Log(string line)
    {
        _lines.Add(line);
        if (_lines.Count > MaxLines)
        {
            _lines.RemoveAt(0);
        }

        MarkChanged();
    }

    protected void ClearLog()
    {
        _lines.Clear();
        MarkChanged();
    }

    protected void MarkChanged()
    {
        _isChanged = true;
    }

    // 달라진 화면과 상태 줄을 그린다
    private void Render()
    {
        _elapsedSeconds = 0f;
        if (_isChanged)
        {
            _isChanged = false;
            Session.SetScreen(Lines);
        }

        string activity = State.Agents.IsShortOfUpkeep ? "유지비 부족" : GetActivity();
        string status = $"AI {AgentText.GetName(Task)} {State.Agents.GetAssigned(Task)}명  {activity}";
        if (status != _shownStatus)
        {
            _shownStatus = status;
            Session.SetStatus(status);
        }
    }
}
