using System;
using System.Collections.Generic;

// ai에서 Agent 현황과 업무 배치 표의 줄을 만드는 클래스
public class AiScreen
{
    // 테두리가 있는 표에서 명령어 이름, 배치 수, 하는 일이 시작하는 칸
    private const int CommandColumn = 12;
    private const int CountColumn = 22;
    private const int ActivityColumn = 29;

    // 좁은 화면에서 시작하는 칸(한글 이름 없이 명령어 이름만 보임)
    private const int CompactCountColumn = 8;
    private const int CompactActivityColumn = 13;

    // 현황에서 값이 시작하는 칸과 명령어 안내에서 설명이 시작하는 칸
    private const int ValueColumn = 17;
    private const int CompactValueColumn = 12;
    private const int GuideColumn = 24;
    private const int CompactGuideColumn = 20;

    // 맨 위에 그리는 ai 글자와 대표 색
    private const string TitleColor = "#BC8CFF";
    private static readonly string[] Art =
    {
        "       _",
        "  __ _(_)",
        " / _` | |",
        " \\__,_|_|",
    };

    private readonly ScreenFrame _frame = new(ProgramNames.Ai, Art, TitleColor);
    private readonly GameState _state;
    private readonly CostText _costText;

    public AiScreen(GameState state)
    {
        _state = state;
        _costText = new CostText(state);
    }

    // Agent 현황, 업무 배치 표, 명령어 안내를 넣는다(결과가 있으면 맨 아래에 보임)
    public void Build(List<string> lines, int columns, int rows, string message)
    {
        _frame.Begin(lines, columns, rows);
        _frame.AddBorder("현황");
        AddSummary();

        _frame.AddBorder("업무");
        AddRow("업무", "이름", "배치", "하는 일", CostText.DimColor);
        foreach (AgentTask task in Enum.GetValues(typeof(AgentTask)))
        {
            // 배치하지 않은 업무는 흐리게 표시
            int count = _state.Agents.GetAssigned(task);
            string color = count == 0 ? CostText.DimColor : string.Empty;
            AddRow(AgentText.GetName(task), AgentText.GetCommand(task), $"{count}", GetActivity(task, count), color);
        }

        _frame.AddBorder("명령어");
        AddGuide("buy", "Agent 구매");
        AddGuide("assign <이름> <수>", "업무 배치");
        _frame.AddBorder();
        if (message.Length > 0)
        {
            lines.Add(message);
        }

        _frame.InsertFittingHeader();
    }

    // 보유한 Agent와 가격, 유지비, 연산력, 할루시네이션 확률을 넣는다
    private void AddSummary()
    {
        AgentTeam agents = _state.Agents;
        AddValue("Agent", $"{agents.Count} / {agents.MaxCount} (대기 {agents.IdleCount})");

        // 좁은 화면에서는 가격이 길어지면 재화마다 줄을 나눔
        List<ColoredText> costs = _costText.CreateCosts(agents.GetCosts());
        if (_frame.IsCompact)
        {
            AddValue("가격", costs[0].ToString());
            for (int i = 1; i < costs.Count; i++)
            {
                AddValue(string.Empty, costs[i].ToString());
            }
        }
        else
        {
            AddValue("다음 가격", string.Join(CostText.Separator, costs));
        }

        // 배치된 Agent가 없으면 유지비와 속도는 의미가 없음
        string upkeep = $"초당 돈 {TerminalFormat.Number(agents.UpkeepPerSecond)}";
        if (agents.IsShortOfUpkeep)
        {
            upkeep = $"<color={CostText.ShortageColor}>{upkeep} (부족)</color>";
        }

        string compute = TerminalFormat.Number(_state.ComputePower);
        if (agents.AssignedCount > 0)
        {
            compute += $" (속도 ×{AgentText.FormatDecimal(agents.SpeedMultiplier)})";
        }

        AddValue("유지비", upkeep);
        AddValue("연산력", compute);
        AddValue("할루시네이션", $"{AgentText.FormatDecimal(_state.HallucinationChance * 100d)}%");
    }

    private string GetActivity(AgentTask task, int count)
    {
        if (count == 0)
        {
            return "-";
        }

        return _state.Agents.IsShortOfUpkeep ? "유지비 부족" : AgentText.GetActivity(_state, task);
    }

    private void AddValue(string name, string value)
    {
        _frame.AddFramed($"{name}{At(_frame.IsCompact ? CompactValueColumn : ValueColumn)}{value}");
    }

    // 명령어와 설명을 넣는다(<수>가 태그로 처리되지 않게 함)
    private void AddGuide(string command, string description)
    {
        string name = _frame.Accent($"<noparse>{command}</noparse>");
        _frame.AddFramed($"{name}{At(_frame.IsCompact ? CompactGuideColumn : GuideColumn)}{description}");
    }

    // 표의 한 줄을 폭에 맞는 칸에 놓는다
    private void AddRow(string name, string command, string count, string activity, string color)
    {
        string row = _frame.IsCompact
            ? $"{command}{At(CompactCountColumn)}{count}{At(CompactActivityColumn)}{activity}"
            : $"{name}{At(CommandColumn)}{command}{At(CountColumn)}{count}{At(ActivityColumn)}{activity}";
        _frame.AddFramed(ScreenFrame.Colorize(row, color));
    }

    private static string At(int column)
    {
        return TerminalColumns.At(column);
    }
}
