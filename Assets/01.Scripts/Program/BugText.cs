using System;
using System.Collections.Generic;
using System.Globalization;

// 버그의 심각도와 개수를 화면에 보일 글자로 바꾸는 클래스
public static class BugText
{
    public static string GetSeverityName(BugSeverity severity)
    {
        return severity switch
        {
            BugSeverity.Minor => "경미",
            BugSeverity.Normal => "보통",
            BugSeverity.Critical => "치명",
            _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, "이름이 없는 심각도입니다."),
        };
    }

    // 팬에 곱하는 배율을 줄어드는 비율로 표시한다(예: -6.9%)
    public static string FormatFanLoss(double multiplier)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0:0.#}%", (multiplier - 1d) * 100d);
    }

    // 심각도별 개수를 심각한 것부터 표시한다(예: 치명 1, 경미 3)
    public static string FormatCounts(IReadOnlyList<Bug> bugs)
    {
        // 심각도별로 셈
        int[] counts = new int[Enum.GetValues(typeof(BugSeverity)).Length];
        foreach (Bug bug in bugs)
        {
            counts[(int)bug.Severity]++;
        }

        // 하나도 없는 심각도는 생략
        List<string> parts = new();
        for (int i = counts.Length - 1; i >= 0; i--)
        {
            if (counts[i] > 0)
            {
                parts.Add($"{GetSeverityName((BugSeverity)i)} {counts[i]}");
            }
        }

        return string.Join(", ", parts);
    }
}
