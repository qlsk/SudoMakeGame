using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 규모를 번호로 골라 게임을 빌드하는 프로그램
public class BuildProgram : IProgram, IFlowProgram
{
    // 화면에 남기는 최대 로그 줄 수
    private const int MaxLogLines = 60;

    // 크리티컬이 터지면 결과를 보이기 전에 멈추는 시간과 패키지 수가 올라가는 시간(초)
    private const float CriticalPauseSeconds = 0.3f;
    private const float CriticalRollSeconds = 0.5f;

    // 결과가 뜰 때 화면이 흔들리는 거리와 데미지를 끝까지 키웠을 때 더해지는 거리, 시간(초)
    private const float ShakeDistance = 6f;
    private const float ShakeDistanceRange = 4f;
    private const float ShakeSeconds = 0.3f;

    private const string IdleStatus = "build";
    private const string ScalePrompt = "규모 번호:";

    // 규모 번호 대신 입력하면 CI를 켜고 끄는 글자
    private const string CiCommand = "c";

    private readonly GameState _state;
    private readonly UnlockRules _rules;
    private readonly BuildScreen _screen;

    // 고를 수 있는 규모와 화면 줄, 로그 줄, 이번에 새로 나온 로그 줄
    private readonly List<GameScaleBalance> _scales = new();
    private readonly List<string> _lines = new();
    private readonly List<string> _logLines = new();
    private readonly List<string> _newLogLines = new();

    // 규모 목록 아래에 보이는 결과나 안내(코드가 바뀌어 목록을 다시 그려도 남김)
    private readonly List<string> _notes = new();

    private TerminalSession _session;

    // 규모 목록에 표시 중인 보유 코드(소수점 버림)
    private double _shownCode;

    // 규모 목록에 표시 중인 CI 상태(다른 pane에서 배우거나 바꾸면 다시 그림)
    private bool _shownHasCi;
    private bool _shownCiEnabled;

    // 이 화면에서 시작한 빌드(없으면 null)와 출력한 로그 줄 수, 상태 줄에 표시 중인 값
    private BuildJob _job;
    private int _writtenLogLines;
    private string _shownStatus;

    // 빌드가 끝난 뒤 다시 번호를 받기까지 남은 시간(초)
    private double _inputDelay;

    // 결과를 보이기 전에 멈춰 있는 크리티컬 빌드(없으면 null)와 남은 시간(초)
    private BuildResult _pausedResult;
    private float _pauseSeconds;

    // 규모 목록 아래에 보이는 크리티컬 결과(없으면 null)와 패키지 수가 다 올라가기까지 남은 시간(초)
    private BuildResult _criticalResult;
    private float _rollSeconds;

    // 화면에 아직 그리지 않은 로그가 있는지 여부
    private bool _isLogChanged;

    // 빌드하는 동안 치는 키만 몰입을 채움
    public bool FillsFlow => _job != null;

    public BuildProgram(GameState state)
    {
        _state = state;
        _rules = new UnlockRules(state);
        _screen = new BuildScreen(state);
    }

    // 저장했다가 되살린 빌드를 이어서 보여 준다
    public BuildProgram(GameState state, BuildJob job) : this(state)
    {
        _job = job;
    }

    public void Start(TerminalSession session)
    {
        // 코드가 바뀌면 규모 목록의 보유 코드와 모자란 코드 표시를 다시 그림
        _session = session;
        _state.ResourceChanged += OnResourceChanged;

        // 이어서 할 빌드가 없으면 규모를 고르는 화면부터 시작
        if (_job == null)
        {
            ShowScales();
        }
        else
        {
            ResumeBuild();
        }
    }

    public void HandleKey(Key key)
    {
        // 빌드 중에 치는 키는 빌드를 앞당김(번호는 입력줄로 받고, 끝난 직후에 치던 키는 버림)
        if (_job != null && !_job.IsCompleted)
        {
            _job.Type();
            UpdateBuild();
        }
    }

    public void HandleLine(string line)
    {
        _criticalResult = null;
        _notes.Clear();
        SelectScale(line);
    }

    public void Tick(float deltaTime)
    {
        if (_job == null)
        {
            // 치던 키가 규모 번호로 들어가지 않게 잠깐 기다렸다가 입력줄을 켬
            if (_inputDelay > 0d)
            {
                _inputDelay -= deltaTime;
                if (_inputDelay <= 0d)
                {
                    _session.EnableLineInput(ScalePrompt);
                }
            }

            // 크리티컬이면 잠깐 멈췄다가 결과를 보임
            if (_pausedResult != null)
            {
                _pauseSeconds -= deltaTime;
                if (_pauseSeconds <= 0f)
                {
                    ShowCritical();
                }

                return;
            }

            // 크리티컬로 얻은 패키지 수가 올라가는 동안에는 계속 다시 그림
            bool isRolling = _rollSeconds > 0f;
            _rollSeconds = Math.Max(0f, _rollSeconds - deltaTime);

            // 규모 목록은 pane 크기나 CI 상태가 달라졌을 때만 다시 그림
            if (isRolling
                || !HasSameSize()
                || _state.HasSkill(SkillType.ContinuousIntegration) != _shownHasCi
                || _state.IsCiEnabled != _shownCiEnabled)
            {
                RenderScales();
            }

            return;
        }

        // 빌드 시간은 GameState가 흐르게 하고, 여기서는 진행한 만큼 로그와 상태 줄만 갱신
        UpdateBuild();
    }

    public void Interrupt()
    {
        _state.ResourceChanged -= OnResourceChanged;
        if (_job == null)
        {
            return;
        }

        // 진행 중인 빌드를 멈추고 코드를 돌려받음(화면에 반영하기 전에 끝난 빌드는 그대로 둠)
        if (!_job.IsCompleted)
        {
            _job.Cancel();
            _session.FileSystem.AppendBuildLog(new[] { "make: *** interrupted" });
            _session.AppendOutput("빌드를 중단했습니다. 코드를 돌려받았습니다.");
        }

        _job = null;
    }

    // 규모 목록을 보이고 번호를 입력받는다(아래에 보일 결과나 안내는 먼저 _notes에 넣어 둠)
    private void ShowScales()
    {
        // 해금된 규모만 모음
        _scales.Clear();
        foreach (GameScaleBalance scale in _state.Balance.Scales)
        {
            if (_rules.IsScaleUnlocked(scale))
            {
                _scales.Add(scale);
            }
        }

        SetStatus(IdleStatus);
        if (_inputDelay <= 0d)
        {
            _session.EnableLineInput(ScalePrompt);
        }

        RenderScales();
    }

    // 규모 목록과 결과나 안내를 그린다(입력 중인 번호는 지우지 않음)
    private void RenderScales()
    {
        _shownCode = Math.Floor(_state.GetAmount(ResourceType.Code));
        _shownHasCi = _state.HasSkill(SkillType.ContinuousIntegration);
        _shownCiEnabled = _state.IsCiEnabled;
        if (_criticalResult != null)
        {
            // 올라가는 숫자와 pane 크기에 맞춰 결과를 다시 만듦
            _notes.Clear();
            double ratio = 1d - _rollSeconds / CriticalRollSeconds;
            BuildScreen.AddCriticalResult(_notes, _criticalResult, _session.Columns, _session.Rows, ratio);
        }

        _screen.BuildScales(_lines, _session.Columns, _session.Rows, _scales, _notes);
        _session.SetScreen(_lines);
    }

    // 규모를 고르는 중에 보유 코드가 바뀌면 목록을 다시 그린다
    private void OnResourceChanged(ResourceType type)
    {
        if (_job == null && _pausedResult == null && type == ResourceType.Code
            && Math.Floor(_state.GetAmount(ResourceType.Code)) != _shownCode)
        {
            RenderScales();
        }
    }

    // 입력한 번호의 규모를 바로 빌드한다(CI를 배웠으면 C로 켜고 끔)
    private void SelectScale(string line)
    {
        if (_state.HasSkill(SkillType.ContinuousIntegration)
            && line.Trim().Equals(CiCommand, StringComparison.OrdinalIgnoreCase))
        {
            _state.ToggleCi();
            ShowScales();
            return;
        }

        if (!int.TryParse(line.Trim(), out int number) || number < 1 || number > _scales.Count)
        {
            _notes.Add($"1부터 {_scales.Count} 사이의 번호를 입력하세요.");
            ShowScales();
            return;
        }

        StartBuild(_scales[number - 1]);
    }

    // 코드를 내고 빌드를 시작한다(코드가 모자라면 알리고 규모 목록으로 돌아감)
    private void StartBuild(GameScaleBalance scale)
    {
        // 다른 pane에서 빌드하는 중이면 코드를 쓰지 않고 알림
        if (_state.CurrentBuild != null)
        {
            _notes.Add("이미 빌드 중입니다.");
            ShowScales();
            return;
        }

        if (!BuildJob.TryStart(_state, scale, out _job))
        {
            string required = TerminalFormat.Number(scale.RequiredCode);
            string owned = TerminalFormat.Number(_state.GetAmount(ResourceType.Code));
            _notes.Add($"코드가 부족합니다. (필요 {required} / 보유 {owned})");
            ShowScales();
            return;
        }

        // 입력줄을 끄고 로그 화면으로 전환(CI로 이어졌으면 앞 빌드의 결과를 로그 위에 남김)
        _writtenLogLines = 0;
        _logLines.Clear();
        _logLines.AddRange(_notes);
        _notes.Clear();
        _session.DisableLineInput();
        WriteLog($"make {BuildLogText.GetTarget(scale.Scale)}");
        ShowProgress();
    }

    // 저장하기 전까지 나온 로그를 다시 보인다(build.log에는 이미 있으므로 화면에만 그림)
    private void ResumeBuild()
    {
        GameScale scale = _job.Scale.Scale;
        _writtenLogLines = (int)(_job.Progress * BuildLogText.GetLineCount(scale));
        _logLines.Add($"make {BuildLogText.GetTarget(scale)}");
        for (int i = Math.Max(0, _writtenLogLines - MaxLogLines); i < _writtenLogLines; i++)
        {
            _logLines.Add(BuildLogText.GetLine(scale, i));
        }

        _isLogChanged = true;
        ShowProgress();
    }

    // 진행한 만큼 로그와 상태 줄을 갱신하고, 끝났으면 결과를 보인다
    private void UpdateBuild()
    {
        WriteCompileLog();
        if (_job.IsCompleted)
        {
            FinishBuild();
        }
        else
        {
            ShowProgress();
        }
    }

    // 끝난 빌드의 결과를 보인다(크리티컬이면 다 찬 진행 막대에서 잠깐 멈춤)
    private void FinishBuild()
    {
        // 완료 표시를 로그에 남김
        WriteLog(BuildLogText.GetResultLine(_job.Scale.Scale));
        _inputDelay = _state.Balance.BuildInputDelay;
        BuildResult result = _job.Result;
        if (result.IsCritical)
        {
            RenderLog();
            _pausedResult = result;
            _pauseSeconds = CriticalPauseSeconds;
            _job = null;
            return;
        }

        _job = null;
        _notes.Clear();
        BuildScreen.AddResult(_notes, result);
        ContinueAfter(result);
    }

    // 멈춰 있던 크리티컬 빌드의 결과를 화면을 흔들며 보인다
    private void ShowCritical()
    {
        BuildResult result = _pausedResult;
        _pausedResult = null;
        _notes.Clear();
        if (IsCiRunning())
        {
            // 바로 다음 빌드의 로그 위에 남으므로 숫자는 올리지 않음
            BuildScreen.AddCriticalResult(_notes, result, _session.Columns, _session.Rows);
        }
        else
        {
            _criticalResult = result;
            _rollSeconds = CriticalRollSeconds;
        }

        ContinueAfter(result);
        _session.Shake(ShakeDistance + _state.BuildCriticalStrength * ShakeDistanceRange, ShakeSeconds);
    }

    // CI가 켜져 있으면 같은 규모로 다시 시작하고, 아니면 규모 목록으로 돌아간다
    private void ContinueAfter(BuildResult result)
    {
        if (IsCiRunning())
        {
            StartBuild(result.Scale);
        }
        else
        {
            ShowScales();
        }
    }

    private bool IsCiRunning()
    {
        return _state.HasSkill(SkillType.ContinuousIntegration) && _state.IsCiEnabled;
    }

    // 진행률에 맞는 줄까지 컴파일 로그를 출력한다
    private void WriteCompileLog()
    {
        GameScale scale = _job.Scale.Scale;
        int target = (int)(_job.Progress * BuildLogText.GetLineCount(scale));
        if (target <= _writtenLogLines)
        {
            return;
        }

        _newLogLines.Clear();
        while (_writtenLogLines < target)
        {
            _newLogLines.Add(BuildLogText.GetLine(scale, _writtenLogLines));
            _writtenLogLines++;
        }

        FlushLog();
    }

    // 로그 한 줄을 출력한다
    private void WriteLog(string line)
    {
        _newLogLines.Clear();
        _newLogLines.Add(line);
        FlushLog();
    }

    // 새 로그 줄을 build.log에 쓰고, 화면에는 다음에 진행률을 그릴 때 함께 보인다
    private void FlushLog()
    {
        _logLines.AddRange(_newLogLines);
        _isLogChanged = true;
        _session.FileSystem.AppendBuildLog(_newLogLines);
    }

    // 진행 막대와 로그의 마지막 줄들을 화면에 그린다
    private void RenderLog()
    {
        _isLogChanged = false;
        if (_logLines.Count > MaxLogLines)
        {
            _logLines.RemoveRange(0, _logLines.Count - MaxLogLines);
        }

        _screen.BuildLog(_lines, _session.Columns, _session.Rows, _job, _logLines);
        _session.SetScreen(_lines);
    }

    // 진행률과 남은 시간을 상태 줄에 표시하고, 달라진 것이 있으면 화면도 다시 그린다
    private void ShowProgress()
    {
        string name = BuildScreen.GetScaleName(_job.Scale.Scale);
        int percent = (int)(_job.Progress * 100d);
        string status = $"{name} {percent}%  {TerminalFormat.Duration(_job.RemainingSeconds)}";
        if (status != _shownStatus || _isLogChanged || !HasSameSize())
        {
            RenderLog();
        }

        SetStatus(status);
    }

    // 내용이 바뀌었을 때만 상태 줄을 다시 그린다
    private void SetStatus(string text)
    {
        if (text != _shownStatus)
        {
            _shownStatus = text;
            _session.SetStatus(text);
        }
    }

    private bool HasSameSize()
    {
        return _screen.HasSameSize(_session.Columns, _session.Rows);
    }
}
