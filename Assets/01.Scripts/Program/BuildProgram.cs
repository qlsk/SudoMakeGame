using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 규모와 재료를 번호로 골라 게임을 빌드하는 프로그램
// TODO: 저장을 만들면 게임을 꺼 둔 동안에도 빌드 진행
public class BuildProgram : IProgram
{
    // 화면에 남기는 최대 로그 줄 수
    private const int MaxLogLines = 60;

    private const string IdleStatus = "build";

    // 재료를 묻는 순서
    private static readonly ResourceType[] MaterialOrder =
    {
        ResourceType.Idea,
        ResourceType.Asset,
        ResourceType.Module,
    };

    private readonly GameState _state;
    private readonly UnlockRules _rules;
    private readonly BuildScreen _screen;

    // 고를 수 있는 규모와 화면 줄, 로그 줄, 이번에 새로 나온 로그 줄
    private readonly List<GameScaleBalance> _scales = new();
    private readonly List<string> _lines = new();
    private readonly List<string> _logLines = new();
    private readonly List<string> _newLogLines = new();

    // 재료별로 고른 개수(MaterialOrder 순서)
    private readonly int[] _materials = new int[MaterialOrder.Length];

    private TerminalSession _session;

    // 고른 규모(고르기 전에는 null)와 지금 묻는 재료의 순서
    private GameScaleBalance _scale;
    private int _materialIndex;

    // 재료를 묻는 화면 아래에 보이는 안내(없으면 빈 문자열)
    private string _materialMessage = string.Empty;

    // 규모 목록 아래에 보이는 결과나 안내(코드가 바뀌어 목록을 다시 그려도 남김)
    private readonly List<string> _scaleNotes = new();

    // 규모 목록에 표시 중인 보유 코드(소수점 버림)
    private double _shownCode;

    // 이 화면에서 시작한 빌드(없으면 null)와 출력한 로그 줄 수, 상태 줄에 표시 중인 값
    private BuildJob _job;
    private int _writtenLogLines;
    private string _shownStatus;

    // 화면에 아직 그리지 않은 로그가 있는지 여부
    private bool _isLogChanged;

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
        // 번호는 입력줄로 받으므로 키 하나씩은 쓰지 않음
    }

    public void HandleLine(string line)
    {
        // 규모를 고르기 전이면 규모 번호, 고른 뒤에는 재료 개수
        if (_scale == null)
        {
            SelectScale(line);
        }
        else
        {
            SelectMaterial(line);
        }
    }

    public void Tick(float deltaTime)
    {
        if (_job == null)
        {
            // 고르는 화면은 pane 크기가 달라졌을 때만 다시 그림
            if (!HasSameSize())
            {
                RenderChoice();
            }

            return;
        }

        // 빌드 시간은 GameState가 흐르게 하고, 여기서는 진행한 만큼 로그와 상태 줄만 갱신
        WriteCompileLog();
        if (_job.IsCompleted)
        {
            FinishBuild();
            return;
        }

        ShowProgress();
    }

    public void Interrupt()
    {
        _state.ResourceChanged -= OnResourceChanged;
        if (_job == null)
        {
            return;
        }

        // 진행 중인 빌드를 멈추고 재료를 돌려받음
        _job.Cancel();
        _session.FileSystem.AppendBuildLog(new[] { "make: *** interrupted" });
        _session.AppendOutput("빌드를 중단했습니다. 코드와 재료를 돌려받았습니다.");
        _job = null;
    }

    // 규모 목록을 보이고 번호를 입력받는다(아래에 보일 결과나 안내를 먼저 _lines에 넣어 둠)
    private void ShowScales()
    {
        // 해금된 규모만 모음
        _scale = null;
        _scales.Clear();
        foreach (GameScaleBalance scale in _state.Balance.Scales)
        {
            if (_rules.IsScaleUnlocked(scale))
            {
                _scales.Add(scale);
            }
        }

        // 아래에 보일 결과나 안내를 남겨 두고 목록을 그림
        _scaleNotes.Clear();
        _scaleNotes.AddRange(_lines);
        SetStatus(IdleStatus);
        _session.EnableLineInput("규모 번호:");
        RenderScales();
    }

    // 규모 목록과 결과나 안내를 그린다(입력 중인 번호는 지우지 않음)
    private void RenderScales()
    {
        _shownCode = Math.Floor(_state.GetAmount(ResourceType.Code));
        _screen.BuildScales(_lines, _session.Columns, _session.Rows, _scales, _scaleNotes);
        _session.SetScreen(_lines);
        _lines.Clear();
    }

    // 규모를 고르는 중에 보유 코드가 바뀌면 목록을 다시 그린다
    private void OnResourceChanged(ResourceType type)
    {
        bool isChoosingScale = _job == null && _scale == null;
        if (isChoosingScale && type == ResourceType.Code
            && Math.Floor(_state.GetAmount(ResourceType.Code)) != _shownCode)
        {
            RenderScales();
        }
    }

    // 입력한 번호의 규모를 고르고 재료를 묻기 시작한다
    private void SelectScale(string line)
    {
        if (!TryParseNumber(line, 1, _scales.Count, out int number))
        {
            _lines.Add($"1부터 {_scales.Count} 사이의 번호를 입력하세요.");
            ShowScales();
            return;
        }

        // 에셋을 최대로 넣어도 코드가 모자라면 재료를 묻지 않음
        _scale = _scales[number - 1];
        Array.Clear(_materials, 0, _materials.Length);
        BuildMaterials cheapest = new(0, GetMaxMaterial(ResourceType.Asset), 0);
        if (!_state.CanAfford(new BuildPlan(_state, _scale, cheapest).Costs))
        {
            ShowNotEnoughCode(new BuildPlan(_state, _scale, cheapest));
            return;
        }

        _materialIndex = 0;
        AskNextMaterial();
    }

    // 입력한 개수만큼 재료를 고르고 다음으로 넘어간다(빈 줄은 0개)
    private void SelectMaterial(string line)
    {
        int max = GetMaxMaterial(MaterialOrder[_materialIndex]);
        int count = 0;
        if (!string.IsNullOrWhiteSpace(line) && !TryParseNumber(line, 0, max, out count))
        {
            ShowMaterialQuestion($"0부터 {max} 사이의 숫자를 입력하세요.");
            return;
        }

        _materials[_materialIndex] = count;
        _materialIndex++;
        AskNextMaterial();
    }

    // 넣을 수 있는 다음 재료를 묻고, 더 없으면 빌드를 시작한다
    private void AskNextMaterial()
    {
        // 가진 것이 없는 재료는 건너뜀
        while (_materialIndex < MaterialOrder.Length && GetMaxMaterial(MaterialOrder[_materialIndex]) == 0)
        {
            _materialIndex++;
        }

        if (_materialIndex < MaterialOrder.Length)
        {
            ShowMaterialQuestion(string.Empty);
            return;
        }

        StartBuild();
    }

    // 지금까지 고른 계획을 보이고 재료 개수를 입력받는다
    private void ShowMaterialQuestion(string message)
    {
        ResourceType type = MaterialOrder[_materialIndex];
        _materialMessage = message;
        _session.EnableLineInput($"{GetMaterialName(type)} (0~{GetMaxMaterial(type)}):");
        RenderMaterialQuestion();
    }

    // 지금까지 고른 계획과 묻는 재료의 설명을 그린다(입력 중인 개수는 지우지 않음)
    private void RenderMaterialQuestion()
    {
        string hint = GetMaterialHint(MaterialOrder[_materialIndex]);
        _screen.BuildPlanChoice(_lines, _session.Columns, _session.Rows, CreatePlan(), hint, _materialMessage);
        _session.SetScreen(_lines);
        _lines.Clear();
    }

    // 규모나 재료를 고르는 화면을 다시 그린다
    private void RenderChoice()
    {
        if (_scale == null)
        {
            RenderScales();
        }
        else
        {
            RenderMaterialQuestion();
        }
    }

    private bool HasSameSize()
    {
        return _screen.HasSameSize(_session.Columns, _session.Rows);
    }

    // 코드와 재료를 내고 빌드를 시작한다
    private void StartBuild()
    {
        // 고르는 동안 코드가 줄었거나 에셋을 덜 넣어 모자랄 수 있음
        BuildPlan plan = CreatePlan();
        if (!BuildJob.TryStart(_state, plan, out _job))
        {
            ShowNotEnoughCode(plan);
            return;
        }

        // 입력줄을 끄고 로그 화면으로 전환
        _writtenLogLines = 0;
        _logLines.Clear();
        _session.DisableLineInput();
        WriteLog($"make {BuildLogText.GetTarget(plan.Scale.Scale)}");
        ShowProgress();
    }

    // 저장하기 전까지 나온 로그를 다시 보인다(build.log에는 이미 있으므로 화면에만 그림)
    private void ResumeBuild()
    {
        GameScale scale = _job.Plan.Scale.Scale;
        _writtenLogLines = (int)(_job.Progress * BuildLogText.GetLineCount(scale));
        _logLines.Add($"make {BuildLogText.GetTarget(scale)}");
        for (int i = Math.Max(0, _writtenLogLines - MaxLogLines); i < _writtenLogLines; i++)
        {
            _logLines.Add(BuildLogText.GetLine(scale, i));
        }

        _isLogChanged = true;
        ShowProgress();
    }

    // 끝난 빌드의 결과를 규모 목록 아래에 보인다
    private void FinishBuild()
    {
        // 막지 못한 치명 버그와 완료 표시를 로그에 남김
        _newLogLines.Clear();
        BuildLogText.AddResultLines(_newLogLines, _job.Plan);
        FlushLog();
        _screen.AddResult(_lines, _job);
        _job = null;
        ShowScales();
    }

    // 모자란 코드를 알리고 규모 목록으로 돌아간다
    private void ShowNotEnoughCode(BuildPlan plan)
    {
        string required = TerminalFormat.Number(plan.RequiredCode);
        string owned = TerminalFormat.Number(_state.GetAmount(ResourceType.Code));
        _lines.Add($"코드나 재료가 부족합니다. (필요 코드 {required} / 보유 {owned})");
        ShowScales();
    }

    // 진행률에 맞는 줄까지 컴파일 로그를 출력한다
    private void WriteCompileLog()
    {
        GameScale scale = _job.Plan.Scale.Scale;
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
        _lines.Clear();
    }

    // 진행률과 남은 시간을 상태 줄에 표시하고, 달라진 것이 있으면 화면도 다시 그린다
    private void ShowProgress()
    {
        string name = BuildScreen.GetScaleName(_job.Plan.Scale.Scale);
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

    private BuildPlan CreatePlan()
    {
        return new BuildPlan(_state, _scale, new BuildMaterials(_materials[0], _materials[1], _materials[2]));
    }

    // 가진 양과 빌드당 최대 개수 중 작은 값을 구한다
    private int GetMaxMaterial(ResourceType type)
    {
        int max = type switch
        {
            ResourceType.Idea => _state.Balance.MaxIdeasPerBuild,
            ResourceType.Asset => _state.Balance.MaxAssetsPerBuild,
            ResourceType.Module => _state.Balance.MaxModulesPerBuild,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "빌드에 넣을 수 없는 재화입니다."),
        };
        return Math.Min(max, (int)_state.GetAmount(type));
    }

    private static string GetMaterialName(ResourceType type)
    {
        return type switch
        {
            ResourceType.Idea => "아이디어",
            ResourceType.Asset => "에셋",
            _ => "모듈",
        };
    }

    private static string GetMaterialHint(ResourceType type)
    {
        return type switch
        {
            ResourceType.Idea => "아이디어: 품질 상승",
            ResourceType.Asset => "에셋: 필요 코드 감소, 품질 상승",
            _ => "모듈: 빌드 시간 감소, 끝나면 기술 부채 감소",
        };
    }

    // 입력한 글자가 범위 안의 정수인지 확인한다
    private static bool TryParseNumber(string text, int min, int max, out int number)
    {
        return int.TryParse(text.Trim(), out number) && number >= min && number <= max;
    }
}
