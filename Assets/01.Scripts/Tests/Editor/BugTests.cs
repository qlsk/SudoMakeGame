using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 버그가 GDD의 조건과 비율대로 생기고, 고치면 맞는 보상을 주는지 확인하는 테스트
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
        _state.RaiseSkill(SkillType.QualityAssurance);
        Type(2000);
        Assert.That(_state.Bugs.Items.Count, Is.InRange(20, 65));
        Assert.That(_state.Bugs.Items.Select(bug => bug.Id), Is.Ordered.And.Unique);
    }

    [Test]
    public void Create_StopsAtMaxBugs()
    {
        for (int i = 0; i < 100; i++)
        {
            Assert.That(_state.Bugs.Create(), Is.Not.Null);
        }

        Assert.That(_state.Bugs.Create(), Is.Null);
        Assert.That(_state.Bugs.Items.Count, Is.EqualTo(100));
    }

    [Test]
    public void Create_FollowsSeverityAndHiddenFileRatio()
    {
        const int count = 10000;
        List<Bug> bugs = new();
        for (int i = 0; i < count; i++)
        {
            Bug bug = _state.Bugs.Create();
            bugs.Add(bug);
            _state.Bugs.Remove(bug);
        }

        // 경미 70%, 보통 25%, 치명 5%, 숨은 파일 2%
        Assert.That(GetRatio(bugs, bug => bug.Severity == BugSeverity.Minor), Is.EqualTo(0.7d).Within(0.02d));
        Assert.That(GetRatio(bugs, bug => bug.Severity == BugSeverity.Normal), Is.EqualTo(0.25d).Within(0.02d));
        Assert.That(GetRatio(bugs, bug => bug.Severity == BugSeverity.Critical), Is.EqualTo(0.05d).Within(0.01d));
        Assert.That(
            GetRatio(bugs, bug => bug.Location.StartsWith("sudomakegame.c:")), Is.EqualTo(0.02d).Within(0.01d));
    }

    // 몰입 배율: 고치는 동안 친 키만큼 찬 몰입이 보상에도 들어감
    [TestCase(BugSeverity.Minor, 10, 20d * 1.05d)]
    [TestCase(BugSeverity.Normal, 30, 90d * 1.15d)]
    [TestCase(BugSeverity.Critical, 80, 320d * 1.4d)]
    public void Fix_GivesRewardAfterKeys(BugSeverity severity, int keys, double expected)
    {
        Bug bug = CreateBug(severity);
        BugFixer fixer = new(_state);
        for (int i = 1; i < keys; i++)
        {
            Assert.That(fixer.Type(bug, out double none), Is.False);
            Assert.That(none, Is.EqualTo(0d));
        }

        Assert.That(fixer.Type(bug, out double reward), Is.True);
        AssertClose(reward, expected);
        AssertClose(_state.GetAmount(ResourceType.Code), expected);
        Assert.That(bug.State, Is.EqualTo(BugState.Fixed));
        Assert.That(_state.Bugs.Items, Is.Empty);
        Assert.That(_state.TotalKeystrokes, Is.EqualTo(keys));

        // 이미 고친 버그는 보상을 다시 주지 않음
        Assert.That(fixer.Type(bug, out _), Is.False);
        AssertClose(_state.GetAmount(ResourceType.Code), expected);
    }

    [Test]
    public void Fix_RewardUsesCriticalAverageAndQualityAssurance()
    {
        // 크리티컬 평균 1 + 0.5 × (3 - 1) = 2, QA 3레벨 1.9배
        _state.RaiseSkill(SkillType.Intuition, 5);
        _state.RaiseSkill(SkillType.OpenSourceLibrary);
        _state.RaiseSkill(SkillType.QualityAssurance, 3);
        Bug bug = CreateBug(BugSeverity.Minor);
        bug.FixProgress = 9d;
        Assert.That(new BugFixer(_state).Type(bug, out double reward), Is.True);
        AssertClose(reward, 20d * 1.005d * 2d * 1.9d);
    }

    [Test]
    public void Refactoring_RaisesCodeForTwentySecondsAfterFix()
    {
        // 처음 고친 버그의 보상에는 붙지 않고 그 뒤의 키부터 붙음(5레벨 1.5배)
        _state.RaiseSkill(SkillType.Refactoring, 5);
        AssertClose(FixMinor(), 20d * 1.005d);
        AssertClose(_state.CodePerKey, 1.005d * 1.5d);

        // 10초 뒤에 이어서 고치면 보상도 늘고 20초를 다시 셈(몰입은 0까지 줄었다가 1)
        _state.Tick(10d);
        AssertClose(_state.Flow, 0d);
        _state.Tick(5d);
        AssertClose(FixMinor(), 20d * 1.005d * 1.5d);
        _state.Tick(19d);
        AssertClose(_state.RefactoringMultiplier, 1.5d);
        _state.Tick(1.1d);
        AssertClose(_state.RefactoringMultiplier, 1d);
    }

    [Test]
    public void Refactoring_NeedsSkill()
    {
        FixMinor();
        AssertClose(_state.RefactoringMultiplier, 1d);
        AssertClose(_state.CodePerKey, 1.005d);
    }

    [Test]
    public void Bugs_DoNotAffectBuildOrRelease()
    {
        _state.Add(ResourceType.Code, 30d);
        CreateBug(BugSeverity.Critical);
        Assert.That(BuildJob.TryStart(_state, _state.Balance.Scales[0], out BuildJob job), Is.True);
        _state.Tick(5d);
        Assert.That(job.Result.Packages, Is.EqualTo(1));
        Assert.That(_state.Bugs.Items.Count, Is.EqualTo(1));
    }

    // 키 1번만 남은 경미한 버그를 고치고 보상을 돌려준다
    private double FixMinor()
    {
        Bug bug = CreateBug(BugSeverity.Minor);
        bug.FixProgress = 9d;
        Assert.That(new BugFixer(_state).Type(bug, out double reward), Is.True);
        return reward;
    }

    // 원하는 심각도가 나올 때까지 버그를 만든다
    private Bug CreateBug(BugSeverity severity)
    {
        return new DevActions(_state).CreateBug(severity);
    }

    private void Type(int keys)
    {
        for (int i = 0; i < keys; i++)
        {
            _state.WriteCode();
        }
    }

    private static double GetRatio(List<Bug> bugs, Func<Bug, bool> predicate)
    {
        return bugs.Count(predicate) / (double)bugs.Count;
    }

    private static void AssertClose(double actual, double expected)
    {
        Assert.That(actual, Is.EqualTo(expected).Within(Tolerance));
    }
}
