using System;
using System.Collections.Generic;

// 게임을 꺼 둔 동안의 진행 결과를 셸에 보일 줄로 바꾸는 클래스
public static class OfflineReportText
{
    // 이보다 짧게 꺼 두었으면 알리지 않음(초)
    private const double MinSeconds = 60d;

    private const string Indent = "  ";
    private const string LimitText = "MAX";

    // 결과를 줄로 만든다(알릴 것이 없으면 빈 목록)
    public static List<string> GetLines(GameState state, OfflineReport report)
    {
        List<string> lines = new();
        if (report == null || report.Seconds < MinSeconds)
        {
            return lines;
        }

        // 지난 시간('초'로 끝나면 받침이 없으므로 '가')
        string duration = TerminalFormat.Duration(report.Seconds);
        string particle = duration.EndsWith("초", StringComparison.Ordinal) ? "가" : "이";
        lines.Add($"자리를 비운 동안 {duration}{particle} 지났습니다.");

        // 빌드, 배포, 버그
        if (report.CompletedBuilds > 0)
        {
            lines.Add($"{Indent}빌드 완료 {report.CompletedBuilds}회");
        }

        if (report.Releases > 0)
        {
            lines.Add($"{Indent}배포 {report.Releases}회");
        }

        if (report.BugChange != 0)
        {
            lines.Add($"{Indent}버그 {FormatSigned(report.BugChange, 0)}");
        }

        // 바뀐 재화(표시하면 0이 되는 작은 변화는 뺌)
        foreach (ResourceAmount change in report.Changes)
        {
            ResourceBalance resource = state.GetResource(change.Type);
            string amount = FormatSigned(change.Amount, resource.Decimals);
            if (amount.Length == 0)
            {
                continue;
            }

            bool isAtLimit = state.GetAmount(change.Type) >= state.GetLimit(change.Type);
            string limit = isAtLimit && change.Amount > 0d ? $" {LimitText}" : string.Empty;
            lines.Add($"{Indent}{resource.DisplayName} {amount}{limit}");
        }

        if (lines.Count == 1)
        {
            lines.Add($"{Indent}바뀐 것이 없습니다.");
        }

        return lines;
    }

    // 부호를 붙여 표시한다(표시하면 0이면 빈 문자열)
    private static string FormatSigned(double value, int decimals)
    {
        string number = TerminalFormat.Number(Math.Abs(value), decimals);
        if (TerminalFormat.Number(0d, decimals) == number)
        {
            return string.Empty;
        }

        return value > 0d ? $"+{number}" : $"-{number}";
    }
}
