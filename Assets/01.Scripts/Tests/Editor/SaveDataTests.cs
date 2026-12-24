using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 게임 상태를 JSON으로 저장했다가 되살려도 그대로인지 확인하는 테스트
public class SaveDataTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const double Tolerance = 1e-9;

    private BalanceData _balance;
    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        _balance = AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath);
        _state = new GameState(_balance, new System.Random(1));
    }

    [Test]
    public void Restore_KeepsProgress()
    {
        // 재화마다 다른 소수를 넣어 값이 섞이거나 잘리지 않는지 확인
        _state.MarkReadmeRead();
        _state.AddKnowledge(KnowledgeType.Terminal);
        _state.AddKnowledge(KnowledgeType.QualityAssurance);
        _state.AddUpgradeLevel(UpgradeType.Hdd);
        _state.AddUpgradeLevel(UpgradeType.Hdd);
        foreach (ResourceBalance resource in _balance.Resources)
        {
            _state.Add(resource.Type, 1d / 3d + (int)resource.Type);
        }

        _state.AddPendingReputation(-2.5d);
        _state.RecordBuild();
        _state.RecordBuild();
        _state.RecordRelease();

        GameState restored = SaveAndRestore();
        foreach (ResourceBalance resource in _balance.Resources)
        {
            Assert.That(restored.GetAmount(resource.Type), Is.EqualTo(_state.GetAmount(resource.Type)));
        }

        Assert.That(restored.HasReadReadme, Is.True);
        Assert.That(restored.HasKnowledge(KnowledgeType.Terminal), Is.True);
        Assert.That(restored.HasKnowledge(KnowledgeType.Refactoring), Is.False);
        Assert.That(restored.GetUpgradeLevel(UpgradeType.Hdd), Is.EqualTo(2));
        Assert.That(restored.TotalCode, Is.EqualTo(_state.TotalCode));
        Assert.That(restored.PendingReputation, Is.EqualTo(-2.5d));
        Assert.That(restored.BuildCount, Is.EqualTo(2));
        Assert.That(restored.ReleaseCount, Is.EqualTo(1));
    }

    [Test]
    public void Restore_KeepsBugsAndWontfixPenalty()
    {
        Bug fixing = _state.Bugs.Create(false);
        fixing.FixProgress = 1.25d;
        _state.Bugs.Remove(_state.Bugs.Create(false), BugState.Wontfix);

        GameState restored = SaveAndRestore();
        Bug bug = restored.Bugs.Items.Single();
        Assert.That(bug.Id, Is.EqualTo(fixing.Id));
        Assert.That(bug.Severity, Is.EqualTo(fixing.Severity));
        Assert.That(bug.Location, Is.EqualTo(fixing.Location));
        Assert.That(bug.Description, Is.EqualTo(fixing.Description));
        Assert.That(bug.FixProgress, Is.EqualTo(1.25d));
        Assert.That(restored.WontfixFanMultiplier, Is.LessThan(1d).And.EqualTo(_state.WontfixFanMultiplier));

        // 새 버그의 번호가 저장하기 전의 버그와 겹치지 않음
        Assert.That(restored.Bugs.Create(false).Id, Is.EqualTo(3));
    }

    [Test]
    public void Restore_ContinuesBuild()
    {
        StartMiniBuild(out BuildJob job);
        _state.Tick(job.Plan.Seconds / 2d);

        GameState restored = SaveAndRestore();
        BuildJob restoredJob = restored.Builds.Single();
        Assert.That(restoredJob.Progress, Is.EqualTo(0.5d).Within(Tolerance));
        Assert.That(restored.GetAmount(ResourceType.Package), Is.EqualTo(0d));

        // 남은 절반이 지나면 저장하지 않고 끝냈을 때와 같은 보상을 받음
        double seconds = job.Plan.Seconds / 2d + 0.001d;
        _state.Tick(seconds);
        restored.Tick(seconds);
        Assert.That(restored.Builds, Is.Empty);
        Assert.That(restored.BuildCount, Is.EqualTo(1));
        Assert.That(restored.GetAmount(ResourceType.Package), Is.GreaterThan(0d));
        foreach (ResourceBalance resource in _balance.Resources)
        {
            double expected = _state.GetAmount(resource.Type);
            Assert.That(restored.GetAmount(resource.Type), Is.EqualTo(expected).Within(Tolerance));
        }
    }

    [Test]
    public void Restore_ShowsBuildLogWithoutRepeatingFile()
    {
        // 미니게임 로그 10줄 중 절반까지 나온 상태에서 저장
        VirtualFileSystem fileSystem = new();
        TerminalSession session = new(new CommandShell(_state), fileSystem);
        _state.Add(ResourceType.Code, 1000d);
        session.StartProgram(new BuildProgram(_state));
        session.Submit("1");
        BuildJob job = _state.Builds.Single();
        _state.Tick(job.Plan.Seconds / 2d);
        session.Tick(0.1f);
        string logBeforeQuit = fileSystem.GetBuildLog();
        string screenBeforeQuit = string.Join("\n", session.ScreenLines);
        Assert.That(logBeforeQuit, Does.Contain("[ 50%]").And.Not.Contain("[ 60%]"));

        GameState restored = SaveAndRestore();
        VirtualFileSystem restoredFiles = new();
        restoredFiles.RestoreBuildLog(logBeforeQuit);
        TerminalSession restoredSession = new(new CommandShell(restored), restoredFiles);
        restoredSession.StartProgram(new BuildProgram(restored, restored.Builds.Single()));
        restoredSession.Tick(0.1f);
        Assert.That(string.Join("\n", restoredSession.ScreenLines), Is.EqualTo(screenBeforeQuit));
        Assert.That(restoredFiles.GetBuildLog(), Is.EqualTo(logBeforeQuit));
        Assert.That(restoredSession.StatusText, Does.Contain("50%"));

        // 끝나면 결과가 나오고 로그는 한 번씩만 남음
        restored.Tick(job.Plan.Seconds);
        restoredSession.Tick(0.1f);
        Assert.That(string.Join("\n", restoredSession.ScreenLines), Does.Contain("규모"));
        string[] log = restoredFiles.GetBuildLog().Split('\n');
        Assert.That(log.Count(line => line.StartsWith("[")), Is.EqualTo(10));
        Assert.That(log.Last(), Does.StartWith("Build succeeded"));
    }

    [Test]
    public void Restore_RefundsCanceledBuild()
    {
        _state.Bugs.Create(false);
        StartMiniBuild(out BuildJob job);
        Assert.That(_state.Bugs.Items, Is.Empty);

        // 되살린 빌드를 중단해도 낸 코드와 들어갔던 버그가 돌아옴
        GameState restored = SaveAndRestore();
        restored.Builds.Single().Cancel();
        Assert.That(restored.Builds, Is.Empty);
        Assert.That(restored.GetAmount(ResourceType.Code), Is.EqualTo(job.Plan.RequiredCode).Within(Tolerance));
        Assert.That(restored.Bugs.Items.Single().State, Is.EqualTo(BugState.Open));
    }

    [Test]
    public void Restore_ContinuesAgents()
    {
        // Agent 2명 중 1명은 빌드, 1명은 배포
        _state.AddKnowledge(KnowledgeType.Terminal);
        for (int i = 0; i < 2; i++)
        {
            foreach (ResourceAmount cost in _state.Agents.GetCosts())
            {
                _state.Add(cost.Type, cost.Amount);
            }

            Assert.That(_state.Agents.TryBuy(), Is.True);
        }

        _state.Add(ResourceType.Money, 100000d);
        _state.Add(ResourceType.Code, 1000d);
        _state.Agents.TryAssign(AgentTask.Build, 1);
        _state.Agents.TryAssign(AgentTask.Release, 1);
        _state.Tick(1d);
        Assert.That(_state.AgentWork.CurrentBuild, Is.Not.Null);
        _state.Tick(1d);

        GameState restored = SaveAndRestore();
        Assert.That(restored.Agents.Count, Is.EqualTo(2));
        Assert.That(restored.Agents.IdleCount, Is.EqualTo(0));
        Assert.That(restored.Agents.GetAssigned(AgentTask.Release), Is.EqualTo(1));
        Assert.That(restored.AgentWork.CurrentBuild, Is.SameAs(restored.Builds.Single()));
        Assert.That(restored.AgentWork.SecondsToBuild, Is.EqualTo(_state.AgentWork.SecondsToBuild).Within(Tolerance));
        Assert.That(
            restored.AgentWork.SecondsToRelease, Is.EqualTo(_state.AgentWork.SecondsToRelease).Within(Tolerance));
    }

    [Test]
    public void Restore_DoesNotRepeatLimitWarning()
    {
        _state.Add(ResourceType.Code, _state.GetLimit(ResourceType.Code));
        GameState restored = new(_balance);
        int warnings = 0;
        restored.LimitReached += _ => warnings++;
        restored.Restore(SaveJson.Deserialize(SaveJson.Serialize(_state.Capture())));
        restored.Add(ResourceType.Code, 1d);
        Assert.That(warnings, Is.EqualTo(0));
    }

    [Test]
    public void Json_UsesNamesInsteadOfNumbers()
    {
        // 순서가 바뀌어도 읽을 수 있게 enum은 이름으로 저장
        _state.AddKnowledge(KnowledgeType.Terminal);
        string json = SaveJson.Serialize(_state.Capture());
        Assert.That(json, Does.Contain("\"Code\":0.0").And.Contain("\"knowledge\":[\"Terminal\"]"));
    }

    [TestCase("")]
    [TestCase("null")]
    [TestCase("{\"amounts\":")]
    [TestCase("{\"amounts\":{\"NoSuchResource\":1}}")]
    [TestCase("{\"version\":2}")]
    public void Json_RejectsUnreadableData(string json)
    {
        Assert.Throws<SaveDataException>(() => SaveJson.Deserialize(json));
    }

    [Test]
    public void BuildLog_SurvivesCompression()
    {
        // 빌드를 반복한 긴 로그도 그대로 돌아오고 크기는 크게 줄어듦
        VirtualFileSystem fileSystem = new();
        Assert.That(TextCompressor.Compress(fileSystem.GetBuildLog()), Is.Null);
        for (int build = 0; build < 20; build++)
        {
            fileSystem.AppendBuildLog(
                Enumerable.Range(0, 600).Select(line => BuildLogText.GetLine(GameScale.TripleA, line)));
        }

        string text = fileSystem.GetBuildLog();
        string compressed = TextCompressor.Compress(text);
        Assert.That(compressed.Length, Is.LessThan(text.Length / 10));

        VirtualFileSystem restored = new();
        restored.RestoreBuildLog(TextCompressor.Decompress(compressed));
        Assert.That(restored.GetBuildLog(), Is.EqualTo(text));
        Assert.Throws<SaveDataException>(() => TextCompressor.Decompress("깨진 데이터"));
    }

    [Test]
    public void OldSaveWithSavedAt_LoadsWithoutProgress()
    {
        // 저장 시각을 남기던 예전 저장도 읽히고, 꺼 둔 시간만큼 재화가 늘지 않음
        _state.Restore(SaveJson.Deserialize(
            "{\"version\":1,\"savedAt\":\"2026-01-01T00:00:00Z\","
            + "\"amounts\":{\"Code\":12.0},\"upgradeLevels\":{\"Planning\":1}}"));

        Assert.That(_state.GetUpgradeLevel(UpgradeType.Planning), Is.EqualTo(1));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(12d));
        Assert.That(_state.GetAmount(ResourceType.PlanningPower), Is.EqualTo(0d));
    }

    [Test]
    public void OldSaveWithFormat_KeepsOtherProgress()
    {
        // 포맷이 있던 예전 저장은 권한 조각, 포맷 기록만 버리고 앞뒤의 재화와 나머지 진행을 이어받음
        _state.Restore(SaveJson.Deserialize(
            "{\"version\":1,\"amounts\":{\"Code\":12.0,\"PermissionFragment\":3.0,\"Fans\":400.0,\"Caffeine\":7.0},"
            + "\"knowledge\":[\"Terminal\"],\"formatUpgrades\":[\"ListAll\"],"
            + "\"buildCount\":2,\"formatCount\":1,\"totalReleases\":5}"));

        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(12d));
        Assert.That(_state.GetAmount(ResourceType.Fans), Is.EqualTo(400d));
        Assert.That(_state.GetAmount(ResourceType.Caffeine), Is.EqualTo(7d));
        Assert.That(_state.HasKnowledge(KnowledgeType.Terminal), Is.True);
        Assert.That(_state.BuildCount, Is.EqualTo(2));
        Assert.That(_state.HasMilestone(MilestoneType.FileSystem), Is.True);

        // 다른 모르는 재화는 지금처럼 깨진 데이터로 알림
        Assert.Throws<SaveDataException>(
            () => SaveJson.Deserialize("{\"version\":1,\"amounts\":{\"Unknown\":3.0}}"));
    }

    [Test]
    public void HasRunStats_SurvivesSaveAndOldSaveGuessesFromProgress()
    {
        // 실행한 기록은 저장됨
        Assert.That(SaveAndRestore().HasRunStats, Is.False);
        _state.MarkStatsRun();
        Assert.That(SaveAndRestore().HasRunStats, Is.True);

        // 기록이 없던 예전 저장은 코드를 얻은 적이 있으면 실행한 것으로 봄
        GameState restored = new(_balance);
        restored.Restore(SaveJson.Deserialize("{\"version\":1}"));
        Assert.That(restored.HasRunStats, Is.False);
        restored.Restore(SaveJson.Deserialize("{\"version\":1,\"totalCode\":40}"));
        Assert.That(restored.HasRunStats, Is.True);
    }

    private void StartMiniBuild(out BuildJob job)
    {
        GameScaleBalance scale = _balance.Scales[0];
        _state.Add(ResourceType.Code, new BuildPlan(_state, scale, default).RequiredCode);
        Assert.That(BuildJob.TryStart(_state, new BuildPlan(_state, scale, default), out job), Is.True);
    }

    private GameState SaveAndRestore()
    {
        GameState restored = new(_balance, new System.Random(1));
        restored.Restore(SaveJson.Deserialize(SaveJson.Serialize(_state.Capture())));
        return restored;
    }
}
