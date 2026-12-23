using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 버그가 GDD의 조건과 비율대로 생기고 자동으로 고쳐지는지 확인하는 테스트
public class BugTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const double Tolerance = 1e-6;

    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        // 결과가 매번 같도록 난수를 고정
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath), new Random(1));
    }

    [Test]
    public void Typing_MakesBugsOnlyAfterQualityAssurance()
    {
        Type(2000);
        Assert.That(_state.Bugs.Items, Is.Empty);

        // 키당 2%이므로 2,000타면 40개 근처
        _state.AddKnowledge(KnowledgeType.QualityAssurance);
        Type(2000);
        Assert.That(_state.Bugs.Items.Count, Is.InRange(20, 65));
        Assert.That(_state.Bugs.Items.Select(bug => bug.Id), Is.Ordered.And.Unique);
    }

    [Test]
    public void Create_StopsAtMaxBugs()
    {
        for (int i = 0; i < 100; i++)
        {
            Assert.That(_state.Bugs.Create(false), Is.Not.Null);
        }

        Assert.That(_state.Bugs.Create(false), Is.Null);
        Assert.That(_state.Bugs.Items.Count, Is.EqualTo(100));
    }

    [Test]
    public void Create_FollowsSeverityAndHiddenFileRatio()
    {
        const int count = 10000;
        int minor = 0;
        int normal = 0;
        int hidden = 0;
        for (int i = 0; i < count; i++)
        {
            Bug bug = _state.Bugs.Create(false);
            minor += bug.Severity == BugSeverity.Minor ? 1 : 0;
            normal += bug.Severity == BugSeverity.Normal ? 1 : 0;
            hidden += bug.Location.StartsWith("sudomakegame.c:") ? 1 : 0;
            _state.Bugs.Remove(bug, BugState.Fixed);
        }

        Assert.That((double)minor / count, Is.EqualTo(0.7d).Within(0.03d));
        Assert.That((double)normal / count, Is.EqualTo(0.25d).Within(0.03d));
        Assert.That((double)hidden / count, Is.EqualTo(0.02d).Within(0.01d));
    }

    [Test]
    public void OpenSource_MakesContributedBugsAfterQualityAssurance()
    {
        // 1레벨이면 초당 0.0005개, 2,000초에 1개
        _state.AddUpgradeLevel(UpgradeType.OpenSource);
        _state.Tick(2001d);
        Assert.That(_state.Bugs.Items, Is.Empty);

        _state.AddKnowledge(KnowledgeType.QualityAssurance);
        _state.Tick(2001d);
        Assert.That(_state.Bugs.Items.Count, Is.EqualTo(1));
        Assert.That(_state.Bugs.Items[0].Location, Does.StartWith("contrib/"));
    }

    [Test]
    public void QualityAssurance_FixesOnlyMinorBugs()
    {
        _state.AddKnowledge(KnowledgeType.QualityAssurance);
        _state.AddUpgradeLevel(UpgradeType.QualityAssurance);

        // 고칠 버그가 없는 동안에는 진행량이 쌓이지 않음
        _state.Tick(1000d);
        for (int i = 0; i < 50; i++)
        {
            _state.Bugs.Create(false);
        }

        int minor = CountMinor();
        int others = 50 - minor;
        _state.Tick(60d);
        Assert.That(CountMinor(), Is.EqualTo(minor));

        // 초당 0.015개이므로 67초마다 1개
        _state.Tick(7d);
        Assert.That(CountMinor(), Is.EqualTo(minor - 1));
        _state.Tick(100000d);
        Assert.That(CountMinor(), Is.EqualTo(0));
        Assert.That(_state.Bugs.Items.Count, Is.EqualTo(others));
    }

    [Test]
    public void Build_AppliesRemainingBugs()
    {
        CreateBugs(2, 2, 1);
        BuildPlan plan = CreatePlan();
        Assert.That(plan.Quality, Is.EqualTo(1d - 0.02d - 0.06d).Within(Tolerance));
        Assert.That(plan.Seconds, Is.EqualTo(60d * 1.1d).Within(Tolerance));
        Assert.That(plan.BugFactor, Is.EqualTo(0.5d));

        // 10 × 0.92 × 0.5 = 4.6
        Assert.That(plan.Packages, Is.EqualTo(5));
    }

    [Test]
    public void Build_TestCasesBlockWorstBugsFirst()
    {
        CreateBugs(2, 2, 1);
        _state.Add(ResourceType.TestCase, 2.5d);
        BuildPlan plan = CreatePlan();
        Assert.That(plan.BlockedBugs, Is.EqualTo(2));
        Assert.That(plan.RemainingBugs.Count(bug => bug.Severity == BugSeverity.Critical), Is.EqualTo(0));
        Assert.That(plan.RemainingBugs.Count(bug => bug.Severity == BugSeverity.Normal), Is.EqualTo(1));
        Assert.That(plan.RemainingBugs.Count(bug => bug.Severity == BugSeverity.Minor), Is.EqualTo(2));

        // 시작하면 테스트 케이스를 쓰고, 중단하면 버그와 함께 돌아옴
        _state.Add(ResourceType.Code, 400d);
        Assert.That(BuildJob.TryStart(_state, plan, out BuildJob job), Is.True);
        Assert.That(_state.GetAmount(ResourceType.TestCase), Is.EqualTo(0.5d).Within(Tolerance));
        Assert.That(_state.Bugs.Items, Is.Empty);
        Assert.That(plan.Bugs.All(bug => bug.State == BugState.Shipped), Is.True);

        // 빌드 중에 생긴 버그는 그대로 남음
        Bug added = _state.Bugs.Create(false);
        job.Cancel();
        Assert.That(_state.GetAmount(ResourceType.TestCase), Is.EqualTo(2.5d).Within(Tolerance));
        Assert.That(_state.Bugs.Items.Count, Is.EqualTo(6));
        Assert.That(_state.Bugs.Items.Last(), Is.EqualTo(added));
        Assert.That(_state.Bugs.Items.All(bug => bug.State == BugState.Open), Is.True);
    }

    // 인디(필요 코드 300)가 보유 코드 중 쓰는 비율만큼 버그를 가져감
    [TestCase(300d, 10)]
    [TestCase(400d, 8)]
    [TestCase(600d, 5)]
    [TestCase(1200d, 3)]
    [TestCase(10000d, 0)]
    public void Build_TakesOldestBugsByCodeRatio(double code, int expected)
    {
        for (int i = 0; i < 5; i++)
        {
            _state.AddUpgradeLevel(UpgradeType.Hdd);
        }

        _state.Add(ResourceType.Code, code);
        CreateBugs(7, 2, 1);
        int[] ids = _state.Bugs.Items.Select(bug => bug.Id).ToArray();
        BuildPlan plan = CreatePlan();
        Assert.That(plan.Bugs.Select(bug => bug.Id), Is.EqualTo(ids.Take(expected)));

        // 나머지 버그는 목록에 남음
        Assert.That(BuildJob.TryStart(_state, plan, out _), Is.True);
        Assert.That(_state.Bugs.Items.Select(bug => bug.Id), Is.EqualTo(ids.Skip(expected)));
    }

    [Test]
    public void Build_CriticalBug_WritesSegfaultToLog()
    {
        CreateBugs(0, 0, 1);
        string location = _state.Bugs.Items[0].Location;
        _state.Add(ResourceType.Code, 30d);
        VirtualFileSystem fileSystem = new();
        TerminalSession session = new(new CommandShell(_state), fileSystem);
        _state.MarkStatsRun();
        new ProgramInstaller(_state, fileSystem).Update();
        session.Submit("./build");
        Assert.That(string.Join("\n", session.ScreenLines), Does.Contain("남은 버그 치명 1"));

        session.Submit("1");
        _state.Tick(20d);
        session.Tick(20f);
        string log = fileSystem.Root.GetChild("build.log").Content;
        Assert.That(log, Does.Contain($"{location}: Segmentation fault"));
        Assert.That(log, Does.EndWith("Build succeeded: minigame"));
        Assert.That(string.Join("\n", session.ScreenLines), Does.Contain("함께 출시된 버그 치명 1"));
    }

    [TestCase(BugSeverity.Minor, 10, 0d, 0d, 0d)]
    [TestCase(BugSeverity.Normal, 30, 10d, 1d, 0d)]
    [TestCase(BugSeverity.Critical, 80, 0d, 3d, 0.05d)]
    public void Fix_GivesRewardAfterEnoughKeys(
        BugSeverity severity, int keys, double code, double knowHow, double codingPower)
    {
        int[] counts = new int[3];
        counts[(int)severity] = 1;
        CreateBugs(counts[0], counts[1], counts[2]);
        Bug bug = _state.Bugs.Items[0];
        BugFixer fixer = new(_state);
        List<ResourceAmount> rewards = new();
        double startPower = _state.GetAmount(ResourceType.CodingPower);
        for (int i = 1; i < keys; i++)
        {
            Assert.That(fixer.Type(bug, rewards), Is.False);
        }

        Assert.That(_state.Bugs.Items.Count, Is.EqualTo(1));
        Assert.That(fixer.Type(bug, rewards), Is.True);
        Assert.That(_state.Bugs.Items, Is.Empty);
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(code).Within(Tolerance));
        Assert.That(_state.GetAmount(ResourceType.KnowHow), Is.EqualTo(knowHow).Within(Tolerance));
        Assert.That(
            _state.GetAmount(ResourceType.CodingPower) - startPower, Is.EqualTo(codingPower).Within(Tolerance));

        // 이미 고친 버그로 보상을 또 받을 수 없음
        Assert.That(fixer.Type(bug, rewards), Is.False);
    }

    [Test]
    public void Wontfix_NeedsKnowledgeAndTriageLevel()
    {
        CreateBugs(1, 1, 1);
        BugFixer fixer = new(_state);
        Assert.That(fixer.CanWontfix(BugSeverity.Minor), Is.False);

        _state.AddKnowledge(KnowledgeType.IssueTracker);
        Assert.That(fixer.CanWontfix(BugSeverity.Minor), Is.True);
        Assert.That(fixer.CanWontfix(BugSeverity.Normal), Is.False);
        _state.AddUpgradeLevel(UpgradeType.BugTriage);
        Assert.That(fixer.CanWontfix(BugSeverity.Normal), Is.True);
        Assert.That(fixer.CanWontfix(BugSeverity.Critical), Is.False);
        _state.AddUpgradeLevel(UpgradeType.BugTriage);
        Assert.That(fixer.CanWontfix(BugSeverity.Critical), Is.True);
    }

    [Test]
    public void Wontfix_ReducesFansOfNextReleaseOnly()
    {
        CreateBugs(1, 1, 1);
        _state.AddKnowledge(KnowledgeType.IssueTracker);
        _state.AddUpgradeLevel(UpgradeType.BugTriage);
        _state.AddUpgradeLevel(UpgradeType.BugTriage);
        BugFixer fixer = new(_state);
        foreach (Bug bug in _state.Bugs.Items.ToList())
        {
            Assert.That(fixer.TryWontfix(bug, out _), Is.True);
            Assert.That(fixer.TryWontfix(bug, out _), Is.False);
        }

        Assert.That(_state.Bugs.Items, Is.Empty);
        Assert.That(_state.GetAmount(ResourceType.Idea), Is.EqualTo(3d).Within(Tolerance));
        Assert.That(_state.WontfixFanMultiplier, Is.EqualTo(0.98d * 0.95d * 0.85d).Within(Tolerance));

        // 릴리스 노트 1레벨이면 감소율이 0.8배
        _state.AddUpgradeLevel(UpgradeType.ReleaseNotes);
        const double expected = 0.984d * 0.96d * 0.88d;
        Assert.That(_state.WontfixFanMultiplier, Is.EqualTo(expected).Within(Tolerance));

        _state.Add(ResourceType.Package, 10d);
        ReleaseResult.TryRelease(_state, out ReleaseResult result);
        Assert.That(result.Fans, Is.EqualTo(40d * expected).Within(Tolerance));
        _state.Add(ResourceType.Package, 10d);
        ReleaseResult.TryRelease(_state, out result);
        Assert.That(result.WontfixMultiplier, Is.EqualTo(1d));
    }

    // 심각도별로 정해진 개수가 될 때까지 버그를 만든다
    private void CreateBugs(int minor, int normal, int critical)
    {
        int[] wanted = { minor, normal, critical };
        while (wanted.Sum() > 0)
        {
            Bug bug = _state.Bugs.Create(false);
            if (wanted[(int)bug.Severity] > 0)
            {
                wanted[(int)bug.Severity]--;
            }
            else
            {
                _state.Bugs.Remove(bug, BugState.Fixed);
            }
        }
    }

    private BuildPlan CreatePlan()
    {
        return new BuildPlan(_state, _state.Balance.Scales.First(item => item.Scale == GameScale.Indie), default);
    }

    private void Type(int count)
    {
        // 코드가 가득 차면 타이핑이 막히므로 빌드에 쓴 것처럼 비워 가며 침
        for (int i = 0; i < count; i++)
        {
            if (_state.IsCodeFull)
            {
                _state.TrySpend(new[] { new ResourceAmount(ResourceType.Code, _state.GetAmount(ResourceType.Code)) });
            }

            _state.WriteCode();
        }
    }

    private int CountMinor()
    {
        return _state.Bugs.Items.Count(bug => bug.Severity == BugSeverity.Minor);
    }
}
