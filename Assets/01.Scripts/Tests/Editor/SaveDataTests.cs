using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 게임 상태를 JSON으로 저장했다가 되살려도 그대로인지 확인하는 테스트
public class SaveDataTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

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
    public void ReleaseLock_IsSavedAndOffInOldSaves()
    {
        // 게임을 다시 켜도 남은 패키지를 바로 배포할 수 없어야 함
        _state.RecordRelease(true);
        Assert.That(SaveAndRestore().IsReleaseLocked, Is.True);
        Assert.That(new SaveData().IsReleaseLocked, Is.False);
    }

    [Test]
    public void Layout_IsSavedAndMissingInOldSaves()
    {
        SaveData data = _state.Capture();
        Assert.That(SaveJson.Deserialize(SaveJson.Serialize(data)).Layout, Is.Null);

        data.Layout = new PaneSaveData
        {
            IsVerticalSplit = true,
            First = new PaneSaveData { Program = ProgramNames.Code, IsFocused = true },
            Second = new PaneSaveData(),
        };
        PaneSaveData layout = SaveJson.Deserialize(SaveJson.Serialize(data)).Layout;
        Assert.That(layout.IsSplit && layout.IsVerticalSplit, Is.True);
        Assert.That(layout.First.Program, Is.EqualTo(ProgramNames.Code));
        Assert.That(layout.First.IsFocused, Is.True);
        Assert.That(layout.Second.IsSplit, Is.False);
        Assert.That(layout.Second.Program, Is.Null);
    }

    [Test]
    public void ReopenProgram_OpensOnlyInstalledPrograms()
    {
        VirtualFileSystem fileSystem = new();
        TerminalSession session = new(new CommandShell(_state), fileSystem);
        session.ReopenProgram(ProgramNames.Code);
        Assert.That(session.IsProgramRunning, Is.False);

        // 셸에서 실행한 것과 똑같이 이름이 남고, 나가면 지워짐
        fileSystem.AddProgram(ProgramNames.Code);
        session.ReopenProgram(ProgramNames.Code);
        Assert.That(session.CurrentProgram, Is.TypeOf<CodeProgram>());
        Assert.That(session.ProgramName, Is.EqualTo(ProgramNames.Code));
        session.InterruptProgram();
        Assert.That(session.ProgramName, Is.Null);
        session.Submit("./bin/code");
        Assert.That(session.ProgramName, Is.EqualTo(ProgramNames.Code));

        // 명령어가 띄운 화면은 다시 열 수 없으므로 이름이 없음
        session.InterruptProgram();
        session.Submit("sudo make game");
        Assert.That(session.IsProgramRunning, Is.True);
        Assert.That(session.ProgramName, Is.Null);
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

    [TestCase("true", "false", true)]
    [TestCase("false", "true", false)]
    public void Restore_IgnoresGuideOfOldSave(string hasReadReadme, string hasReadGuide, bool isUnlocked)
    {
        // GUIDE.txt가 있던 때의 저장도 README.txt를 읽었는지만 봄
        string json = $"{{\"version\":2,\"hasReadReadme\":{hasReadReadme},\"hasReadGuide\":{hasReadGuide}}}";
        _state.Restore(SaveJson.Deserialize(json));
        Assert.That(new UnlockRules(_state).IsProgramUnlocked(ProgramNames.Code), Is.EqualTo(isUnlocked));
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
    public void Restore_DropsBuildAndRefundsCode()
    {
        // 절반쯤 진행한 빌드를 저장하면 빌드는 없어지고 낸 코드 30은 돌아옴
        StartMiniBuild(out BuildJob job);
        _state.Tick(job.Seconds / 2d);
        double totalCode = _state.TotalCode;

        GameState restored = SaveAndRestore();
        Assert.That(restored.CurrentBuild, Is.Null);
        Assert.That(restored.GetAmount(ResourceType.Code), Is.EqualTo(30d));
        Assert.That(restored.TotalCode, Is.EqualTo(totalCode));

        // 시간이 지나도 패키지를 받지 않음
        restored.Tick(job.Seconds);
        Assert.That(restored.BuildCount, Is.EqualTo(0));
        Assert.That(restored.GetAmount(ResourceType.Package), Is.EqualTo(0d));

        // 저장해도 하던 빌드와 가진 코드는 그대로임
        Assert.That(_state.CurrentBuild, Is.SameAs(job));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(0d));
    }

    [Test]
    public void Restore_RefundsBuildOfOldSave()
    {
        // 진행 중인 빌드를 저장하던 때의 저장(인디 300)은 한 번만 돌려받음
        const string json = "{\"version\":2,\"amounts\":{\"Code\":100.0},"
            + "\"build\":{\"scale\":\"Indie\",\"seconds\":20.0,\"elapsedSeconds\":9.0}}";
        _state.Restore(SaveJson.Deserialize(json));
        Assert.That(_state.CurrentBuild, Is.Null);
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(400d));
        Assert.That(SaveAndRestore().GetAmount(ResourceType.Code), Is.EqualTo(400d));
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
