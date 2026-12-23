using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 빌드 계산이 GDD와 맞는지, build 프로그램이 재료를 내고 결과를 주는지 확인하는 테스트
public class BuildTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const double Tolerance = 1e-6;

    private GameState _state;
    private VirtualFileSystem _fileSystem;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // stats를 실행해 build가 열린 상태에서 시작
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _state.Add(ResourceType.Code, 400d);
        _state.MarkStatsRun();
        _fileSystem = new VirtualFileSystem();
        _session = new TerminalSession(new CommandShell(_state), _fileSystem);
        new ProgramInstaller(_state, _fileSystem).Update();
    }

    [Test]
    public void Plan_QualityRaisesPackages()
    {
        // GDD 예시: 기본 10 × 품질 1.30 = 13, 생산량 배율 5면 29
        BuildPlan plan = CreatePlan(GameScale.Indie, new BuildMaterials(6, 0, 0));
        AssertClose(plan.Quality, 1.3d);
        Assert.That(plan.Packages, Is.EqualTo(13));

        _state.AddFormatUpgrade(FormatUpgradeType.ListAll);
        plan = CreatePlan(GameScale.Indie, new BuildMaterials(6, 0, 0));
        Assert.That(plan.Packages, Is.EqualTo(29));
    }

    [Test]
    public void Plan_RequiredCode_UsesKnowledgeAssetsAndDebt()
    {
        _state.AddKnowledge(KnowledgeType.DataStructure);
        AssertClose(CreatePlan(GameScale.Medium, default).RequiredCode, 17000d);
        AssertClose(CreatePlan(GameScale.TripleA, default).RequiredCode, 425000d);
        AssertClose(CreatePlan(GameScale.Medium, new BuildMaterials(0, 5, 0)).RequiredCode, 8500d);

        // 기술 부채가 최대면 1.5배
        _state.Add(ResourceType.TechnicalDebt, 50d);
        AssertClose(CreatePlan(GameScale.TripleA, default).RequiredCode, 637500d);
    }

    [Test]
    public void Plan_Seconds_UsesUpgradesAndModules()
    {
        AssertClose(CreatePlan(GameScale.Indie, new BuildMaterials(0, 0, 10)).Seconds, 36d);
        _state.AddUpgradeLevel(UpgradeType.Cpu);
        _state.AddUpgradeLevel(UpgradeType.StudyGroup);
        AssertClose(CreatePlan(GameScale.Indie, default).Seconds, 60d * 0.85d * 1.05d);
    }

    [Test]
    public void Plan_MediumReward_MatchesGddExample()
    {
        // 중형을 품질 1.6으로 빌드하면 노하우 30, 평판 9
        _state.AddKnowledge(KnowledgeType.DesignPattern);
        BuildPlan plan = CreatePlan(GameScale.Medium, new BuildMaterials(6, 0, 0));
        AssertClose(plan.Quality, 1.6d);
        AssertClose(plan.KnowHow, 30d);
        AssertClose(plan.Reputation, 9d);
    }

    [Test]
    public void Scales_UnlockWithFansAndKnowledge()
    {
        UnlockRules rules = new(_state);
        Assert.That(GetUnlockedCount(rules), Is.EqualTo(1));
        _state.Add(ResourceType.Fans, 15d);
        Assert.That(GetUnlockedCount(rules), Is.EqualTo(2));
        _state.Add(ResourceType.Fans, 50000d);
        Assert.That(GetUnlockedCount(rules), Is.EqualTo(3));
        _state.AddKnowledge(KnowledgeType.QualityAssurance);
        Assert.That(GetUnlockedCount(rules), Is.EqualTo(4));
    }

    [Test]
    public void Build_Mini_GivesRewardAndWritesLog()
    {
        // 가진 재료가 없으므로 규모만 고르면 바로 시작
        _session.Submit("./build");
        _session.Submit("1");
        AssertAmount(ResourceType.Code, 370d);
        Assert.That(_session.IsLineInputEnabled, Is.False);

        // 끝나기 전에는 보상이 없음
        Advance(4d);
        AssertAmount(ResourceType.Package, 0d);
        Advance(1d);
        AssertAmount(ResourceType.Package, 1d);
        AssertAmount(ResourceType.KnowHow, 0.2d);
        Assert.That(_state.BuildCount, Is.EqualTo(1));

        // 결과와 규모 목록이 다시 보이고 로그가 남음
        Assert.That(GetScreen(), Does.Contain("패키지 1개 (기본 1 × 품질 1.00)"));
        Assert.That(_session.IsLineInputEnabled, Is.True);
        string log = _fileSystem.Root.GetChild("build.log").Content;
        Assert.That(log.Split('\n').Length, Is.EqualTo(12));
        Assert.That(log, Does.EndWith("Build succeeded: minigame"));
    }

    [Test]
    public void Build_WithMaterials_SpendsThemAndStoresReputation()
    {
        _state.Add(ResourceType.Fans, 15d);
        _state.Add(ResourceType.Idea, 20d);
        _state.Add(ResourceType.Asset, 2.5d);
        _session.Submit("./build");
        _session.Submit("2");

        // 아이디어는 최대 10개, 에셋은 가진 2개까지
        _session.Submit("11");
        Assert.That(GetScreen(), Does.Contain("0부터 10 사이"));
        _session.Submit("10");
        _session.Submit("2");
        AssertAmount(ResourceType.Idea, 10d);
        AssertAmount(ResourceType.Asset, 0.5d);
        AssertAmount(ResourceType.Code, 400d - 240d);

        // 품질 1.7이면 패키지 17개, 평판 2.1
        Advance(600d);
        AssertAmount(ResourceType.Package, 17d);
        AssertAmount(ResourceType.Reputation, 0d);
        AssertClose(_state.PendingReputation, 2.1d);
    }

    [Test]
    public void Interrupt_RefundsWithoutCountingAsNewCode()
    {
        _session.Submit("./build");
        _session.Submit("1");
        Advance(3d);
        _session.InterruptProgram();

        AssertAmount(ResourceType.Code, 400d);
        AssertClose(_state.TotalCode, 400d);
        Assert.That(_state.BuildCount, Is.EqualTo(0));
        Assert.That(_session.OutputLines.Last(), Does.Contain("돌려받았습니다"));
    }

    [Test]
    public void Build_WithoutEnoughCode_DoesNotStart()
    {
        _state.TrySpend(new[] { new ResourceAmount(ResourceType.Code, 390d) });
        _session.Submit("./build");
        _session.Submit("1");

        AssertAmount(ResourceType.Code, 10d);
        Assert.That(GetScreen(), Does.Contain("부족합니다"));
        Assert.That(_fileSystem.Root.GetChild("build.log"), Is.Null);
    }

    [Test]
    public void ScaleList_RefreshesWhenCodeChanges()
    {
        // 코드가 모자라 안내가 보이는 목록에서 시작
        _state.TrySpend(new[] { new ResourceAmount(ResourceType.Code, 390d) });
        _session.Submit("./build");
        _session.Submit("1");
        Assert.That(GetScreen(), Does.Contain("보유 코드 10"));

        // 시간이 흐르지 않아도 다른 pane에서 코드가 늘면 바로 다시 그리고, 안내는 남김
        _state.Add(ResourceType.Code, 25d);
        Assert.That(GetScreen(), Does.Contain("보유 코드 35").And.Contain("부족합니다"));

        // 끝난 화면은 더 이상 그리지 않음
        _session.InterruptProgram();
        _state.Add(ResourceType.Code, 10d);
        Assert.That(_session.ScreenLines, Is.Empty);
    }

    [Test]
    public void Build_InTwoPanes_RunsTogether()
    {
        TerminalSession other = new(new CommandShell(_state), _fileSystem);
        foreach (TerminalSession session in new[] { _session, other })
        {
            session.Submit("./build");
            session.Submit("1");
        }

        AssertAmount(ResourceType.Code, 340d);
        Assert.That(_state.Builds.Count, Is.EqualTo(2));
        Advance(20d);
        other.Tick(20f);
        Assert.That(_state.Builds, Is.Empty);
        AssertAmount(ResourceType.Package, 2d);
    }

    [Test]
    public void Build_WithoutPane_CompletesInGameState()
    {
        BuildPlan plan = CreatePlan(GameScale.Mini, default);
        Assert.That(BuildJob.TryStart(_state, plan, out BuildJob job), Is.True);
        Assert.That(_state.Builds, Is.EqualTo(new[] { job }));

        // 화면이 없어도 게임 시간만 흐르면 보상을 한 번 받고 목록에서 빠짐
        _state.Tick(20d);
        _state.Tick(20d);
        AssertAmount(ResourceType.Package, 1d);
        Assert.That(_state.BuildCount, Is.EqualTo(1));
        Assert.That(_state.Builds, Is.Empty);
    }

    [Test]
    public void Cancel_Twice_RefundsOnce()
    {
        Assert.That(BuildJob.TryStart(_state, CreatePlan(GameScale.Mini, default), out BuildJob job), Is.True);
        AssertAmount(ResourceType.Code, 370d);

        job.Cancel();
        job.Cancel();
        AssertAmount(ResourceType.Code, 400d);
        Assert.That(_state.Builds, Is.Empty);
    }

    [Test]
    public void Build_OverPackageLimit_ReportsWaste()
    {
        _state.Add(ResourceType.Package, 50d);
        _session.Submit("./build");
        _session.Submit("1");
        Advance(20d);

        AssertAmount(ResourceType.Package, 50d);
        Assert.That(GetScreen(), Does.Contain("1개를 버렸습니다"));
    }

    [TestCase(20d, "20초")]
    [TestCase(600d, "10분")]
    [TestCase(510.2d, "8분 31초")]
    [TestCase(25920d, "7시간 12분")]
    public void Duration_UsesTwoLargestUnits(double seconds, string expected)
    {
        Assert.That(TerminalFormat.Duration(seconds), Is.EqualTo(expected));
    }

    // 실제 게임처럼 게임 상태와 화면의 시간을 차례로 흐르게 한다
    private void Advance(double seconds)
    {
        _state.Tick(seconds);
        _session.Tick((float)seconds);
    }

    private BuildPlan CreatePlan(GameScale scale, BuildMaterials materials)
    {
        return new BuildPlan(_state, _state.Balance.Scales.First(item => item.Scale == scale), materials);
    }

    private int GetUnlockedCount(UnlockRules rules)
    {
        return _state.Balance.Scales.Count(rules.IsScaleUnlocked);
    }

    private string GetScreen()
    {
        return string.Join("\n", _session.ScreenLines);
    }

    private void AssertAmount(ResourceType type, double expected)
    {
        AssertClose(_state.GetAmount(type), expected);
    }

    private static void AssertClose(double actual, double expected)
    {
        Assert.That(actual, Is.EqualTo(expected).Within(Tolerance));
    }
}
