using System;

// 빌드하는 동안 출력할 가짜 컴파일 로그를 만드는 클래스
public static class BuildLogText
{
    // 폴더와 파일 이름을 조합해 서로 다른 소스 파일을 만듦
    private static readonly string[] Folders =
    {
        "core", "physics", "audio", "ui", "input", "render", "ai", "net", "save", "world",
    };

    private static readonly string[] Files =
    {
        "init", "update", "queue", "cache", "config", "loader", "math", "event", "pool", "state", "debug", "main",
    };

    // 로그와 make 대상에 쓰는 규모 이름
    public static string GetTarget(GameScale scale)
    {
        return scale switch
        {
            GameScale.Mini => "minigame",
            GameScale.Indie => "indie",
            GameScale.Medium => "midsize",
            GameScale.TripleA => "aaa",
            _ => throw new ArgumentOutOfRangeException(nameof(scale), scale, "이름이 없는 규모입니다."),
        };
    }

    // 규모별로 출력할 컴파일 줄 수(큰 게임일수록 많음)
    public static int GetLineCount(GameScale scale)
    {
        return scale switch
        {
            GameScale.Mini => 10,
            GameScale.Indie => 60,
            GameScale.Medium => 240,
            GameScale.TripleA => 600,
            _ => throw new ArgumentOutOfRangeException(nameof(scale), scale, "줄 수가 없는 규모입니다."),
        };
    }

    // 빌드가 끝날 때 남는 줄을 만든다
    public static string GetResultLine(GameScale scale)
    {
        return $"Build succeeded: {GetTarget(scale)}";
    }

    // index번째 컴파일 줄을 만든다(마지막 줄은 링크)
    public static string GetLine(GameScale scale, int index)
    {
        return GetLine(GetTarget(scale), GetLineCount(scale), index);
    }

    // lineCount줄짜리 로그의 index번째 컴파일 줄을 만든다(마지막 줄은 target 링크)
    public static string GetLine(string target, int lineCount, int index)
    {
        int percent = (index + 1) * 100 / lineCount;
        if (index == lineCount - 1)
        {
            return $"[{percent,3}%] LD  {target}";
        }

        // 폴더를 먼저 돌고, 조합을 다 쓰면 번호를 붙임
        string folder = Folders[index % Folders.Length];
        string file = Files[index / Folders.Length % Files.Length];
        int round = index / (Folders.Length * Files.Length);
        string suffix = round > 0 ? $"_{round + 1}" : string.Empty;
        return $"[{percent,3}%] CC  {folder}/{file}{suffix}.o";
    }
}
