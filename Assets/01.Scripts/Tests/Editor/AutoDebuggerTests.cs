using NUnit.Framework;
using UnityEditor;

// 자동 디버깅이 GDD의 속도와 보상대로 버그를 대신 고치는지 확인하는 테스트
public class AutoDebuggerTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const double Tolerance = 1e-6;

    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        // 결과가 매번 같도록 난수를 고정
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath), new System.Random(1));
    }

    [Test]
    public void Tick_DoesNothingWithoutSkill()
    {
        Bug bug = CreateBug(BugSeverity.Minor);
        _state.Tick(1000d);
        AssertClose(bug.FixProgress, 0d);
        Assert.That(bug.State, Is.EqualTo(BugState.Open));
    }

    // 레벨당 0.2타/초이므로 10타인 경미한 버그는 1레벨 50초, 5레벨 10초
    [TestCase(1, 50d)]
    [TestCase(5, 10d)]
    public void Tick_FixesBugAtSkillSpeed(int level, double seconds)
    {
        _state.RaiseSkill(SkillType.AutoDebugging, level);
        Bug bug = CreateBug(BugSeverity.Minor);
        _state.Tick(seconds - 0.5d);
        AssertClose(bug.FixProgress, 9d);
        AssertClose(_state.GetAmount(ResourceType.Code), 0d);

        // 몰입이 없으면 키당 코드 1의 20배
        _state.Tick(0.6d);
        Assert.That(bug.State, Is.EqualTo(BugState.Fixed));
        AssertClose(_state.GetAmount(ResourceType.Code), 20d);
    }

    [Test]
    public void Tick_DoesNotCountAsTyping()
    {
        _state.RaiseSkill(SkillType.AutoDebugging, 5);
        CreateBug(BugSeverity.Minor);
        _state.Tick(11d);
        Assert.That(_state.TotalKeystrokes, Is.EqualTo(0));
        AssertClose(_state.Flow, 0d);
    }

    [Test]
    public void Tick_RewardUsesSameMultipliersAsTyping()
    {
        // 크리티컬 평균 2, QA 3레벨 1.9배
        _state.RaiseSkill(SkillType.AutoDebugging, 5);
        _state.RaiseSkill(SkillType.Intuition, 5);
        _state.RaiseSkill(SkillType.OpenSourceLibrary);
        _state.RaiseSkill(SkillType.QualityAssurance, 3);
        _state.RaiseSkill(SkillType.Refactoring, 5);
        CreateBug(BugSeverity.Minor);
        _state.Tick(10.1d);
        AssertClose(_state.GetAmount(ResourceType.Code), 20d * 2d * 1.9d);

        // 고친 뒤에는 리팩터링도 켜짐
        AssertClose(_state.RefactoringMultiplier, 1.5d);
    }

    [Test]
    public void Tick_FixesOldestFirstAndKeepsManualProgress()
    {
        _state.RaiseSkill(SkillType.AutoDebugging, 5);
        Bug first = CreateBug(BugSeverity.Minor);
        Bug second = CreateBug(BugSeverity.Minor);
        first.FixProgress = 7d;
        _state.Tick(5.1d);
        Assert.That(first.State, Is.EqualTo(BugState.Fixed));
        AssertClose(second.FixProgress, 2d);
    }

    [Test]
    public void Tick_DoesNotSaveKeysWithoutBugs()
    {
        _state.RaiseSkill(SkillType.AutoDebugging, 5);
        _state.Tick(100d);
        Bug bug = CreateBug(BugSeverity.Minor);
        _state.Tick(0.5d);
        AssertClose(bug.FixProgress, 0d);
    }

    // 원하는 심각도가 나올 때까지 버그를 만든다
    private Bug CreateBug(BugSeverity severity)
    {
        return new DevActions(_state).CreateBug(severity);
    }

    private static void AssertClose(double actual, double expected)
    {
        Assert.That(actual, Is.EqualTo(expected).Within(Tolerance));
    }
}
