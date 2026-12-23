using System;
using System.Collections.Generic;

// ai에서 Agent 현황과 업무 배치 표의 줄을 만드는 클래스
public class AiScreen
{
    // 표에서 명령어 이름, 배치 수, 하는 일이 시작하는 칸
    private const int CommandColumn = 10;
    private const int CountColumn = 20;
    private const int ActivityColumn = 27;

    // 한글 이름까지 보일 수 있는 최소 폭과, 그보다 좁을 때 시작하는 칸(명령어 이름만 보임)
    private const int FullColumns = 60;
    private const int CompactCountColumn = 8;
    private const int CompactActivityColumn = 13;

    // 현황에서 값이 시작하는 칸
    private const int ValueColumn = 15;
    private const int CompactValueColumn = 12;

    private readonly GameState _state;
    private readonly CostText _costText;

    public AiScreen(GameState state)
    {
        _state = state;
        _costText = new CostText(state);
    }

    // Agent 현황, 업무 배치 표, 명령어 안내를 넣는다
    public void Build(List<string> lines, int columns)
    {
        lines.Clear();
        bool isCompact = columns < FullColumns;
        AddSummary(lines, isCompact);
        lines.Add(string.Empty);

        lines.Add(FormatRow(isCompact, "업무", "이름", "배치", "하는 일"));
        foreach (AgentTask task in Enum.GetValues(typeof(AgentTask)))
        {
            int count = _state.Agents.GetAssigned(task);
            string activity = GetActivity(task, count);
            lines.Add(FormatRow(isCompact, AgentText.GetName(task), AgentText.GetCommand(task), $"{count}", activity));
        }

        lines.Add(string.Empty);
        lines.Add("buy  Agent 구매");
        lines.Add("<noparse>assign <이름> <수>  업무 배치</noparse>");
    }

    // 보유한 Agent와 가격, 유지비, 연산력, 할루시네이션 확률을 넣는다
    private void AddSummary(List<string> lines, bool isCompact)
    {
        AgentTeam agents = _state.Agents;
        AddValue(lines, isCompact, "Agent", $"{agents.Count} / {agents.MaxCount} (대기 {agents.IdleCount})");

        // 좁은 화면에서는 가격이 길어지면 재화마다 줄을 나눔
        List<ColoredText> costs = _costText.CreateCosts(agents.GetCosts());
        if (isCompact)
        {
            AddValue(lines, true, "가격", costs[0].ToString());
            for (int i = 1; i < costs.Count; i++)
            {
                AddValue(lines, true, string.Empty, costs[i].ToString());
            }
        }
        else
        {
            AddValue(lines, false, "다음 가격", string.Join(CostText.Separator, costs));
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

        AddValue(lines, isCompact, "유지비", upkeep);
        AddValue(lines, isCompact, "연산력", compute);
        AddValue(lines, isCompact, "할루시네이션", $"{AgentText.FormatDecimal(_state.HallucinationChance * 100d)}%");
    }

    private string GetActivity(AgentTask task, int count)
    {
        if (count == 0)
        {
            return "-";
        }

        return _state.Agents.IsShortOfUpkeep ? "유지비 부족" : AgentText.GetActivity(_state, task);
    }

    private static void AddValue(List<string> lines, bool isCompact, string name, string value)
    {
        lines.Add($"{name}{TerminalColumns.At(isCompact ? CompactValueColumn : ValueColumn)}{value}");
    }

    // 표의 한 줄을 폭에 맞는 칸에 놓는다
    private static string FormatRow(bool isCompact, string name, string command, string count, string activity)
    {
        if (isCompact)
        {
            return $"{command}{TerminalColumns.At(CompactCountColumn)}{count}"
                + $"{TerminalColumns.At(CompactActivityColumn)}{activity}";
        }

        return $"{name}{TerminalColumns.At(CommandColumn)}{command}"
            + $"{TerminalColumns.At(CountColumn)}{count}{TerminalColumns.At(ActivityColumn)}{activity}";
    }
}
