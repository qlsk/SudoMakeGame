using System;
using System.Globalization;

// AI 업무의 이름과 지금 하는 일을 화면에 보일 글자로 바꾸는 클래스
public static class AgentText
{
    // 화면에 보일 업무 이름을 돌려준다
    public static string GetName(AgentTask task)
    {
        return task switch
        {
            AgentTask.Coding => "코딩",
            AgentTask.Build => "빌드",
            AgentTask.Release => "배포",
            AgentTask.Debugging => "디버깅",
            _ => throw new ArgumentOutOfRangeException(nameof(task), task, "이름이 없는 업무입니다."),
        };
    }

    // assign에 입력하는 업무 이름을 돌려준다(같은 일을 하는 프로그램 이름과 같음)
    public static string GetCommand(AgentTask task)
    {
        return task switch
        {
            AgentTask.Coding => ProgramNames.Code,
            AgentTask.Build => ProgramNames.Build,
            AgentTask.Release => ProgramNames.Release,
            AgentTask.Debugging => ProgramNames.Debug,
            _ => throw new ArgumentOutOfRangeException(nameof(task), task, "이름이 없는 업무입니다."),
        };
    }

    // 배치된 업무가 지금 하는 일을 짧게 만든다
    public static string GetActivity(GameState state, AgentTask task)
    {
        return task switch
        {
            AgentTask.Coding => $"초당 코드 +{FormatDecimal(state.AgentCodePerSecond)}",
            AgentTask.Build => GetBuildActivity(state.AgentWork),
            AgentTask.Release => $"{TerminalFormat.Duration(state.AgentWork.SecondsToRelease)} 뒤 배포",
            AgentTask.Debugging => GetDebugActivity(state.AgentWork),
            _ => throw new ArgumentOutOfRangeException(nameof(task), task, "이름이 없는 업무입니다."),
        };
    }

    // 소수는 두 자리까지만 표시한다
    public static string FormatDecimal(double value)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0:#,0.##}", value);
    }

    private static string GetBuildActivity(AgentWork work)
    {
        BuildJob job = work.CurrentBuild;
        if (job == null)
        {
            return "코드 부족";
        }

        string name = BuildScreen.GetScaleName(job.Plan.Scale.Scale);
        return $"{name} {(int)(job.Progress * 100d)}% {TerminalFormat.Duration(work.SecondsToBuild)}";
    }

    private static string GetDebugActivity(AgentWork work)
    {
        Bug bug = work.CurrentBug;
        if (bug == null)
        {
            return "버그 없음";
        }

        return $"#{bug.Id} {TerminalFormat.Number(bug.FixProgress)} / {TerminalFormat.Number(bug.Balance.FixAmount)}";
    }
}
