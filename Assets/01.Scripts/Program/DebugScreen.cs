using System.Collections.Generic;
using System.Globalization;
using System.Text;

// debug에서 버그 목록과 수정 화면의 줄을 만드는 클래스
public static class DebugScreen
{
    // 버그 한 줄에서 ID, 심각도, 위치, 설명이 시작하는 칸
    private const int IdColumn = 1;
    private const int SeverityColumn = 7;
    private const int LocationColumn = 15;
    private const int DescriptionColumn = 38;

    // 한 줄로 보일 수 있는 최소 폭과, 그보다 좁을 때 시작하는 칸(설명은 다음 줄)
    private const int FullColumns = 70;
    private const int CompactSeverityColumn = 6;
    private const int CompactLocationColumn = 13;
    private const int CompactDescriptionColumn = 2;

    private const int BarLength = 20;

    private const string MinorColor = "#8B949E";
    private const string NormalColor = "#E3B341";
    private const string CriticalColor = "#F85149";
    private const string SuccessColor = "#3FB950";

    // 버그의 ID, 심각도, 위치, 설명을 넣는다
    public static void AddBug(List<string> lines, Bug bug, int columns)
    {
        string severity = $"<color={GetColor(bug.Severity)}>[{BugText.GetSeverityName(bug.Severity)}]</color>";
        if (columns < FullColumns)
        {
            lines.Add($"#{bug.Id}{At(CompactSeverityColumn)}{severity}{At(CompactLocationColumn)}{bug.Location}");
            lines.Add($"{At(CompactDescriptionColumn)}{bug.Description}");
            return;
        }

        lines.Add($"{At(IdColumn)}#{bug.Id}{At(SeverityColumn)}{severity}"
            + $"{At(LocationColumn)}{bug.Location}{At(DescriptionColumn)}{bug.Description}");
    }

    // 고치는 버그와 진행 막대를 넣는다
    public static void AddProgress(List<string> lines, Bug bug, int columns)
    {
        AddBug(lines, bug, columns);
        lines.Add(string.Empty);

        // 진행한 만큼 #으로 채움
        int filled = (int)(bug.FixProgress / bug.Balance.FixAmount * BarLength);
        string bar = $"[{new string('#', filled)}{new string('-', BarLength - filled)}]";
        lines.Add($"{bar} {TerminalFormat.Number(bug.FixProgress)} / {TerminalFormat.Number(bug.Balance.FixAmount)}");
        lines.Add(string.Empty);
    }

    // 수정 결과와 받은 보상을 한 줄로 만든다
    public static string FormatFixed(Bug bug, IReadOnlyList<ResourceAmount> rewards)
    {
        StringBuilder text = new();
        text.Append($"<color={SuccessColor}>#{bug.Id} 수정 완료</color>");
        foreach (ResourceAmount reward in rewards)
        {
            text.Append("  ").Append(FormatReward(reward.Type, reward.Amount));
        }

        return text.ToString();
    }

    // 받은 양을 이름과 함께 표시한다(한계치라 받지 못했으면 +0)
    public static string FormatReward(ResourceType type, double amount)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0} +{1:#,0.##}", ResourceText.GetName(type), amount);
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
