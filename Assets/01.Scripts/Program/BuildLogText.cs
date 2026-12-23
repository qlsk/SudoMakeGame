using System;
using System.Collections.Generic;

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

    // AI가 할루시네이션을 일으킨 빌드에 끼어드는 엉뚱한 줄
    private static readonly string[] HallucinationLines =
    {
        "CC  feelings/love.o",
        "note: 물론입니다! 아주 좋은 코드예요.",
        "CC  kitchen/kimchi_stew.o",
        "note: 테스트 없이도 완벽하다고 확신합니다.",
        "LD  universe",
        "note: 존재하지 않는 함수 fix_everything()을 호출했습니다.",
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

    // 빌드가 끝날 때 남는 줄을 넣는다(막지 못한 치명 버그와 완료 표시)
    public static void AddResultLines(List<string> lines, BuildPlan plan)
    {
        foreach (Bug bug in plan.RemainingBugs)
        {
            if (bug.Severity == BugSeverity.Critical)
            {
                lines.Add($"{bug.Location}: Segmentation fault (core dumped)");
            }
        }

        lines.Add($"Build succeeded: {GetTarget(plan.Scale.Scale)}");
    }

    // 할루시네이션으로 나오는 index번째 엉뚱한 줄을 돌려준다
    public static string GetHallucinationLine(int index)
    {
        return HallucinationLines[index % HallucinationLines.Length];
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
