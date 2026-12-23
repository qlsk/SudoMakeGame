using System.Collections.Generic;

// AI Agent가 빌드하는 로그를 보여 주고 결과를 build.log에 남기는 화면
public class AgentBuildProgram : AgentProgram
{
    // 할루시네이션이 났을 때 엉뚱한 출력이 끼어드는 간격(컴파일 줄 수)
    private const int HallucinationInterval = 4;

    // 결과와 새 로그를 만들 때 재사용하는 목록
    private readonly List<string> _results = new();

    private readonly BuildScreen _screen;

    // 지금까지 출력한 컴파일 줄 수
    private int _writtenLines;

    protected override AgentTask Task => AgentTask.Build;

    public AgentBuildProgram(GameState state) : base(state)
    {
        _screen = new BuildScreen(state);
    }

    protected override void Subscribe()
    {
        Work.BuildStarted += OnBuildStarted;
        Work.BuildCompleted += OnBuildCompleted;
        Work.BuildCanceled += OnBuildCanceled;
    }

    protected override void Unsubscribe()
    {
        Work.BuildStarted -= OnBuildStarted;
        Work.BuildCompleted -= OnBuildCompleted;
        Work.BuildCanceled -= OnBuildCanceled;
    }

    protected override void Advance(float seconds)
    {
        if (Work.CurrentBuild != null)
        {
            WriteCompileLog(Work.CurrentBuild);
        }
    }

    protected override string GetActivity()
    {
        return AgentText.GetActivity(State, Task);
    }

    private void OnBuildStarted(BuildJob job)
    {
        // 이전 빌드의 결과 아래에 이어서 출력
        _writtenLines = 0;
        Log($"make {BuildLogText.GetTarget(job.Plan.Scale.Scale)}");
        if (job.Plan.IsHallucinationBlocked)
        {
            Log($"<color={SuccessColor}>테스트 케이스로 할루시네이션을 막았습니다.</color>");
        }
    }

    // 진행률에 맞는 줄까지 컴파일 로그를 출력한다
    private void WriteCompileLog(BuildJob job)
    {
        GameScale scale = job.Plan.Scale.Scale;
        int target = (int)(job.Progress * BuildLogText.GetLineCount(scale));
        while (_writtenLines < target)
        {
            // 막지 못한 할루시네이션은 엉뚱한 출력으로 드러남
            bool isHallucinated = job.Plan.IsHallucinating && !job.Plan.IsHallucinationBlocked;
            if (isHallucinated && _writtenLines % HallucinationInterval == HallucinationInterval - 1)
            {
                Log(BuildLogText.GetHallucinationLine(_writtenLines / HallucinationInterval));
            }

            Log(BuildLogText.GetLine(scale, _writtenLines));
            _writtenLines++;
        }
    }

    private void OnBuildCompleted(BuildJob job)
    {
        // 남은 줄을 마저 출력하고 결과를 보임
        WriteCompileLog(job);
        _results.Clear();
        BuildLogText.AddResultLines(_results, job.Plan);
        foreach (string line in _results)
        {
            Log(line);
        }

        // 쉬지 않고 빌드하므로 build.log에는 컴파일 줄 없이 시작과 결과만 남김
        _results.Insert(0, $"make {BuildLogText.GetTarget(job.Plan.Scale.Scale)}");
        Session.FileSystem.AppendBuildLog(_results);

        _results.Clear();
        _screen.AddResult(_results, job);
        foreach (string line in _results)
        {
            Log(line);
        }

        Log(string.Empty);
    }

    private void OnBuildCanceled(BuildJob job)
    {
        // 곧 화면이 닫히므로 파일에만 남김
        Session.FileSystem.AppendBuildLog(new[]
        {
            $"make {BuildLogText.GetTarget(job.Plan.Scale.Scale)}",
            "make: *** interrupted",
        });
    }
}
