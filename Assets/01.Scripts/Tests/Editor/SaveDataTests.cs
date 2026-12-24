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
        _state.MarkGuideRead();
        _state.MarkStatsRun();
        _state.RaiseSkill(SkillType.BasicProgramming, 3);
        _state.RaiseSkill(SkillType.Tmux);
        foreach (ResourceBalance resource in _balance.Resources)
        {
            _state.Add(resource.Type, 1d / 3d + (int)resource.Type);
        }

        _state.RecordBuild();
        _state.RecordBuild();
        _state.RecordRelease();
        _state.ToggleCi();

        GameState restored = SaveAndRestore();
        foreach (ResourceBalance resource in _balance.Resources)
        {
            Assert.That(restored.GetAmount(resource.Type), Is.EqualTo(_state.GetAmount(resource.Type)));
        }

        Assert.That(restored.HasReadReadme, Is.True);
        Assert.That(restored.HasReadGuide, Is.True);
        Assert.That(restored.HasRunStats, Is.True);
        Assert.That(restored.GetSkillLevel(SkillType.BasicProgramming), Is.EqualTo(3));
        Assert.That(restored.HasSkill(SkillType.Tmux), Is.True);
        Assert.That(restored.HasSkill(SkillType.Mouse), Is.False);
        Assert.That(restored.TotalCode, Is.EqualTo(_state.TotalCode));
        Assert.That(restored.BuildCount, Is.EqualTo(2));
        Assert.That(restored.ReleaseCount, Is.EqualTo(1));
        Assert.That(restored.IsCiEnabled, Is.False);
    }

    [Test]
    public void Restore_StopsTemporaryBonuses()
    {
        // 몰입 폭발, 리팩터링, 방송이 모두 도는 상태에서 저장
        _state.RaiseSkill(SkillType.FlowBurst);
        _state.RaiseSkill(SkillType.Refactoring);
        _state.RaiseSkill(SkillType.LiveStream);
        for (int i = 0; i < 200; i++)
        {
            _state.WriteCode();
        }

        _state.StartRefactoring();
        _state.LiveStream.Start(100d);
        Assert.That(_state.IsFlowBursting && _state.LiveStream.IsLive, Is.True);

        // 이미 진행하던 상태에 불러와도 꺼진 채로 시작함
        _state.Restore(SaveJson.Deserialize(SaveJson.Serialize(_state.Capture())));
        Assert.That(_state.IsFlowBursting, Is.False);
        Assert.That(_state.LiveStream.IsLive, Is.False);
        Assert.That(_state.RefactoringMultiplier, Is.EqualTo(1d));
        Assert.That(_state.IsCiEnabled, Is.True);
    }

    [TestCase(0d, false)]
    [TestCase(1d, true)]
    public void Restore_KeepsCodeProgramOfSaveWithoutGuide(double totalCode, bool isUnlocked)
    {
        // GUIDE.txt를 읽었는지 기록하지 않던 저장
        string json = $"{{\"version\":2,\"hasReadReadme\":true,\"totalCode\":{totalCode}}}";
        _state.Restore(SaveJson.Deserialize(json));
        Assert.That(new UnlockRules(_state).IsProgramUnlocked(ProgramNames.Code), Is.EqualTo(isUnlocked));
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    public void Restore_RemembersOneReadDocument(bool hasReadReadme, bool hasReadGuide)
    {
        // 하나만 읽고 껐다 켜도 나머지 하나만 읽으면 됨
        if (hasReadReadme)
        {
            _state.MarkReadmeRead();
        }

        if (hasReadGuide)
        {
            _state.MarkGuideRead();
        }

        GameState restored = SaveAndRestore();
        Assert.That(restored.HasReadReadme, Is.EqualTo(hasReadReadme));
        Assert.That(restored.HasReadGuide, Is.EqualTo(hasReadGuide));
    }

    [Test]
    public void Restore_KeepsBugs()
    {
        Bug fixing = _state.Bugs.Create();
        fixing.FixProgress = 1.25d;
        _state.Bugs.Remove(_state.Bugs.Create());

        GameState restored = SaveAndRestore();
        Bug bug = restored.Bugs.Items.Single();
        Assert.That(bug.Id, Is.EqualTo(fixing.Id));
        Assert.That(bug.Severity, Is.EqualTo(fixing.Severity));
        Assert.That(bug.Location, Is.EqualTo(fixing.Location));
        Assert.That(bug.Description, Is.EqualTo(fixing.Description));
        Assert.That(bug.FixProgress, Is.EqualTo(1.25d));

        // 새 버그의 번호가 저장하기 전의 버그와 겹치지 않음
        Assert.That(restored.Bugs.Create().Id, Is.EqualTo(3));
    }

    [Test]
    public void Restore_ContinuesBuild()
    {
        StartMiniBuild(out BuildJob job);
        _state.Tick(job.Seconds / 2d);

        GameState restored = SaveAndRestore();
        Assert.That(restored.CurrentBuild.Progress, Is.EqualTo(0.5d).Within(Tolerance));
        Assert.That(restored.GetAmount(ResourceType.Package), Is.EqualTo(0d));

        // 남은 절반이 지나면 패키지를 받음
        restored.Tick(job.Seconds / 2d + 0.001d);
        Assert.That(restored.CurrentBuild, Is.Null);
        Assert.That(restored.BuildCount, Is.EqualTo(1));
        Assert.That(restored.GetAmount(ResourceType.Package), Is.EqualTo(1d));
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
        BuildJob job = _state.CurrentBuild;
        _state.Tick(job.Seconds / 2d);
        session.Tick(0.1f);
        string logBeforeQuit = fileSystem.GetBuildLog();
        string screenBeforeQuit = string.Join("\n", session.ScreenLines);
        Assert.That(logBeforeQuit, Does.Contain("[ 50%]").And.Not.Contain("[ 60%]"));

        GameState restored = SaveAndRestore();
        VirtualFileSystem restoredFiles = new();
        restoredFiles.RestoreBuildLog(logBeforeQuit);
        TerminalSession restoredSession = new(new CommandShell(restored), restoredFiles);
        restoredSession.StartProgram(new BuildProgram(restored, restored.CurrentBuild));
        restoredSession.Tick(0.1f);
        Assert.That(string.Join("\n", restoredSession.ScreenLines), Is.EqualTo(screenBeforeQuit));
        Assert.That(restoredFiles.GetBuildLog(), Is.EqualTo(logBeforeQuit));
        Assert.That(restoredSession.StatusText, Does.Contain("50%"));

        // 끝나면 결과가 나오고 로그는 한 번씩만 남음
        restored.Tick(job.Seconds);
        restoredSession.Tick(0.1f);
        Assert.That(string.Join("\n", restoredSession.ScreenLines), Does.Contain("규모"));
        string[] log = restoredFiles.GetBuildLog().Split('\n');
        Assert.That(log.Count(line => line.StartsWith("[")), Is.EqualTo(10));
        Assert.That(log.Last(), Does.StartWith("Build succeeded"));
    }

    [Test]
    public void Restore_RefundsCanceledBuild()
    {
        // 되살린 빌드를 중단해도 낸 코드가 돌아옴
        StartMiniBuild(out _);
        GameState restored = SaveAndRestore();
        Assert.That(restored.GetAmount(ResourceType.Code), Is.EqualTo(0d));
        restored.CurrentBuild.Cancel();
        Assert.That(restored.CurrentBuild, Is.Null);
        Assert.That(restored.GetAmount(ResourceType.Code), Is.EqualTo(30d));
    }

    [Test]
    public void Json_UsesNamesInsteadOfNumbers()
    {
        // 순서가 바뀌어도 읽을 수 있게 enum은 이름으로 저장
        _state.RaiseSkill(SkillType.Tmux);
        string json = SaveJson.Serialize(_state.Capture());
        Assert.That(json, Does.Contain("\"Code\":0.0").And.Contain("\"skillLevels\":{\"Tmux\":1}"));
    }

    [TestCase("")]
    [TestCase("null")]
    [TestCase("{\"amounts\":")]
    [TestCase("{\"amounts\":{\"NoSuchResource\":1}}")]
    [TestCase("{\"version\":3}")]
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

    [TestCase("{\"version\":1,\"amounts\":{\"PlanningPower\":3.0}}", true)]
    [TestCase("{\"version\":2}", false)]
    [TestCase("{\"version\":3}", false)]
    [TestCase("{\"version\":", false)]
    [TestCase("null", false)]
    public void Json_FindsOutdatedVersion(string json, bool expected)
    {
        Assert.That(SaveJson.IsOutdated(json), Is.EqualTo(expected));
    }

    private void StartMiniBuild(out BuildJob job)
    {
        GameScaleBalance scale = _balance.Scales[0];
        _state.Add(ResourceType.Code, scale.RequiredCode);
        Assert.That(BuildJob.TryStart(_state, scale, out job), Is.True);
    }

    private GameState SaveAndRestore()
    {
        GameState restored = new(_balance, new System.Random(1));
        restored.Restore(SaveJson.Deserialize(SaveJson.Serialize(_state.Capture())));
        return restored;
    }
}
