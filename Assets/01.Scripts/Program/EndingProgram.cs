using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 관리자 암호를 맞히면 거대한 빌드 로그, 플레이 통계, 크레딧을 차례로 보이고 터미널로 돌아가는 프로그램
public class EndingProgram : IProgram
{
    private const string Status = "make game";

    // 빌드 로그가 올라가는 속도(초당 줄)와 단계마다 머무는 시간(초)
    private const float LogLinesPerSecond = 60f;
    private const float SuccessHoldSeconds = 2f;
    private const float StatsHoldSeconds = 6f;
    private const float CreditLineSeconds = 0.6f;
    private const float CreditsHoldSeconds = 4f;

    // 화면에 남기는 빌드 로그 줄 수
    private const int MaxLogLines = 200;

    // 엔딩의 단계
    private enum Stage
    {
        BuildLog,
        Stats,
        Credits,
    }

    private readonly EndingScreen _screen;

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

    private TerminalSession _session;
    private Stage _stage;

    // 지금 단계에서 흐른 시간과 지금까지 보인 줄 수
    private float _elapsedSeconds;
    private int _shownLines;

    public EndingProgram(GameState state)
    {
        _screen = new EndingScreen(state);
    }

    public void Start(TerminalSession session)
    {
        // 빈 화면에서 빌드 로그부터 시작
        _session = session;
        _session.SetStatus(Status);
        _session.SetScreen(_lines);
    }

    public void HandleKey(Key key)
    {
        // 엔딩은 시간에 따라 흘러가므로 키를 받지 않음(Ctrl+X로 건너뛸 수 있음)
    }

    public void HandleLine(string line)
    {
        // 입력줄을 켜지 않으므로 받을 줄이 없음
    }

    public void Tick(float deltaTime)
    {
        _elapsedSeconds += deltaTime;
        switch (_stage)
        {
            case Stage.BuildLog:
                TickBuildLog();
                break;
            case Stage.Stats:
                TickStats();
                break;
            case Stage.Credits:
                TickCredits();
                break;
        }
    }

    public void Interrupt()
    {
        // 건너뛰어도 빌드는 끝난 것으로 셸에 남김
        LeaveSuccess();
    }

    // 빌드 로그를 시간에 맞게 올리고, 다 올리면 성공 줄을 보인 뒤 통계로 넘어간다
    private void TickBuildLog()
    {
        float logSeconds = EndingScreen.LogLineCount / LogLinesPerSecond;
        if (_shownLines < EndingScreen.LogLineCount)
        {
            int target = Math.Min(EndingScreen.LogLineCount, (int)(_elapsedSeconds * LogLinesPerSecond));
            if (target <= _shownLines)
            {
                return;
            }

            // 새 줄을 붙이고 오래된 줄은 화면에서 지움
            while (_shownLines < target)
            {
                _lines.Add(EndingScreen.GetLogLine(_shownLines));
                _shownLines++;
            }

            if (_shownLines == EndingScreen.LogLineCount)
            {
                EndingScreen.AddSuccess(_lines);
            }

            if (_lines.Count > MaxLogLines)
            {
                _lines.RemoveRange(0, _lines.Count - MaxLogLines);
            }

            _session.SetScreen(_lines);
            return;
        }

        // 성공 줄을 잠깐 보인 뒤 통계로 넘어감
        if (_elapsedSeconds >= logSeconds + SuccessHoldSeconds)
        {
            ChangeStage(Stage.Stats);
            _screen.BuildStats(_lines);
            _session.SetScreen(_lines);
        }
    }

    // 통계를 보인 뒤 크레딧으로 넘어간다
    private void TickStats()
    {
        if (_elapsedSeconds >= StatsHoldSeconds)
        {
            ChangeStage(Stage.Credits);
            _lines.Clear();
            _session.SetScreen(_lines);
        }
    }

    // 크레딧을 한 줄씩 보이고, 다 보인 뒤 터미널로 돌아간다
    private void TickCredits()
    {
        int count = (int)(_elapsedSeconds / CreditLineSeconds);
        if (count > _shownLines && _shownLines < EndingScreen.CreditLineCount)
        {
            _shownLines = Math.Min(count, EndingScreen.CreditLineCount);
            EndingScreen.BuildCredits(_lines, _shownLines);
            _session.SetScreen(_lines);
            return;
        }

        float creditsSeconds = EndingScreen.CreditLineCount * CreditLineSeconds;
        if (_elapsedSeconds >= creditsSeconds + CreditsHoldSeconds)
        {
            LeaveSuccess();
            _session.ExitProgram();
        }
    }

    // 다음 단계로 넘어가며 시간과 줄 수를 처음으로 되돌린다
    private void ChangeStage(Stage stage)
    {
        _stage = stage;
        _elapsedSeconds = 0f;
        _shownLines = 0;
    }

    // 셸로 돌아간 뒤에도 보이도록 성공 줄을 남긴다
    private void LeaveSuccess()
    {
        _lines.Clear();
        EndingScreen.AddSuccess(_lines);
        _session.AppendOutputLines(_lines);
    }
}
