using System;

// 버그의 심각도를 화면에 보일 글자로 바꾸는 클래스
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
}
