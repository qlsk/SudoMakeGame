using System.Collections.Generic;
using System.Text;

// debug에서 버그 목록과 수정 화면의 줄을 만드는 클래스
public class DebugScreen
{
    // 테두리가 있을 때 버그 한 줄에서 심각도, 위치, 설명이 시작하는 칸
    private const int SeverityColumn = 8;
    private const int LocationColumn = 15;
    private const int DescriptionColumn = 36;

    // 좁은 화면에서 시작하는 칸(설명은 다음 줄)
    private const int CompactSeverityColumn = 6;
    private const int CompactLocationColumn = 13;
    private const int CompactDescriptionColumn = 2;

    // 명령어 안내에서 설명이 시작하는 칸
    private const int GuideColumn = 17;
    private const int CompactGuideColumn = 15;

    private const int BarLength = 20;

    private const string MinorColor = "#8B949E";
    private const string NormalColor = "#E3B341";
    private const string CriticalColor = "#F85149";
    private const string SuccessColor = "#3FB950";

    // 맨 위에 그리는 debug 글자와 대표 색
    private const string TitleColor = "#FF7B72";
    private static readonly string[] Art =
    {
        "    _     _",
        " __| |___| |__ _  _ __ _",
        "/ _` / -_) '_ \\ || / _` |",
        "\\__,_\\___|_.__/\\_,_\\__, |",
        "                   |___/",
    };

    private readonly ScreenFrame _frame = new(ProgramNames.Debug, Art, TitleColor);
    private readonly GameState _state;

    // 버그 목록 상자를 만들 때 재사용하는 목록과 틀
    private readonly List<string> _bugLines = new();
    private readonly ScreenFrame _bugFrame = new(ProgramNames.Debug, Art, TitleColor);

    public DebugScreen(GameState state)
    {
        _state = state;
    }

    // 마지막으로 그린 뒤 pane의 크기가 그대로인지 확인한다
    public bool HasSameSize(int columns, int rows)
    {
        return _frame.HasSameSize(columns, rows);
    }

    // 명령어 안내와 지금까지의 명령어 결과를 넣는다(wontfix는 배운 뒤에만 안내)
    public void BuildPrompt(List<string> lines, int columns, int rows, IReadOnlyList<string> log)
    {
        _frame.Begin(lines, columns, rows);
        _frame.AddBorder("명령어");
        AddGuide("info bugs", "버그 목록");
        AddGuide("fix <id>", "타이핑해서 고치기");
        if (_state.HasKnowledge(KnowledgeType.IssueTracker))
        {
            AddGuide("wontfix <id>", "기능이라고 하기");
        }

        _frame.AddBorder();
        lines.AddRange(log);
        _frame.InsertFittingHeader();
    }

    // 고치는 버그와 진행 막대, 안내를 넣는다
    public void BuildFix(List<string> lines, int columns, int rows, Bug bug, string message)
    {
        _frame.Begin(lines, columns, rows);
        _frame.AddBorder("고치는 버그");
        AddBug(_frame, bug);
        _frame.AddBorder("진행");
        double amount = bug.Balance.FixAmount;
        _frame.AddFramed($"{_frame.BuildBar(bug.FixProgress / amount, BarLength)}"
            + $" {TerminalFormat.Number(bug.FixProgress)} / {TerminalFormat.Number(amount)}");
        _frame.AddBorder();
        lines.Add(message);
        _frame.InsertFittingHeader();
    }

    // 버그 목록을 상자 하나로 만들어 명령어 결과에 이어 넣는다
    public void AddBugs(List<string> log, IReadOnlyList<Bug> bugs, int columns)
    {
        _bugFrame.Begin(_bugLines, columns, 0);
        _bugFrame.AddBorder($"버그 {bugs.Count}개");
        foreach (Bug bug in bugs)
        {
            AddBug(_bugFrame, bug);
        }

        _bugFrame.AddBorder();
        log.AddRange(_bugLines);
    }

    // 버그의 ID, 심각도, 위치, 설명을 넣는다
    private static void AddBug(ScreenFrame frame, Bug bug)
    {
        string severity = $"<color={GetColor(bug.Severity)}>[{BugText.GetSeverityName(bug.Severity)}]</color>";
        if (frame.IsCompact)
        {
            frame.AddFramed($"#{bug.Id}{At(CompactSeverityColumn)}{severity}{At(CompactLocationColumn)}{bug.Location}");
            frame.AddFramed($"{At(CompactDescriptionColumn)}{bug.Description}");
            return;
        }

        frame.AddFramed($"#{bug.Id}{At(SeverityColumn)}{severity}"
            + $"{At(LocationColumn)}{bug.Location}{At(DescriptionColumn)}{bug.Description}");
    }

    // 명령어와 설명을 넣는다(<id>가 태그로 처리되지 않게 함)
    private void AddGuide(string command, string description)
    {
        string name = _frame.Accent($"<noparse>{command}</noparse>");
        _frame.AddFramed($"{name}{At(_frame.IsCompact ? CompactGuideColumn : GuideColumn)}{description}");
    }

    // 수정 결과와 받은 보상을 한 줄로 만든다
    public static string FormatFixed(GameState state, Bug bug, IReadOnlyList<ResourceAmount> rewards)
    {
        StringBuilder text = new();
        text.Append($"<color={SuccessColor}>#{bug.Id} 수정 완료</color>");
        foreach (ResourceAmount reward in rewards)
        {
            text.Append("  ").Append(ResourceText.FormatReward(state.GetResource(reward.Type), reward.Amount));
        }

        return text.ToString();
    }

    private static string GetColor(BugSeverity severity)
    {
        return severity switch
        {
            BugSeverity.Critical => CriticalColor,
            BugSeverity.Normal => NormalColor,
            _ => MinorColor,
        };
    }

    private static string At(int column)
    {
        return TerminalColumns.At(column);
    }
}
