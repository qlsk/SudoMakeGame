using NUnit.Framework;
using UnityEditor;

// 멀티태스킹이 GDD의 비율대로 debug에서 고치던 버그만 고치는지 확인하는 테스트
public class SideFixerTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const double Tolerance = 1e-6;

    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        // QA를 배우지 않아 타이핑으로는 버그가 생기지 않음
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath), new System.Random(1));
    }

    // 레벨당 10%이므로 code에서 30타를 치면 1레벨 3타, 5레벨 15타만큼 고침
    [TestCase(0, 0d)]
    [TestCase(1, 3d)]
    [TestCase(3, 9d)]
    [TestCase(5, 15d)]
    public void Code_FixesTargetAtSkillRate(int level, double expected)
    {
        _state.RaiseSkill(SkillType.Multitasking, level);
        Bug bug = CreateBug(BugSeverity.Normal);
        _state.SideFixer.Add(bug);
        WriteCode(30);
        AssertClose(bug.FixProgress, expected);
    }

    [Test]
    public void Build_FixesTarget()
    {
        _state.RaiseSkill(SkillType.Multitasking, 5);
        Bug bug = CreateBug(BugSeverity.Minor);
        _state.SideFixer.Add(bug);
        _state.Add(ResourceType.Code, 300d);
        Assert.That(BuildJob.TryStart(_state, _state.Balance.Scales[1], out BuildJob job), Is.True);
        for (int i = 0; i < 10; i++)
        {
            job.Type();
        }

        AssertClose(bug.FixProgress, 5d);
    }

    [Test]
    public void Reward_IsSameAsTypingWithoutCountingKeysTwice()
    {
        _state.RaiseSkill(SkillType.Multitasking, 5);
        Bug bug = CreateBug(BugSeverity.Minor);
        _state.SideFixer.Add(bug);
        WriteCode(20);

        // 고친 순간의 몰입 20으로 키당 코드 1.1의 20배, 친 코드 20.95와 따로 받음
        Assert.That(bug.State, Is.EqualTo(BugState.Fixed));
        AssertClose(bug.SideReward, 22d);
        AssertClose(_state.GetAmount(ResourceType.Code), 20.95d + 22d);
        Assert.That(_state.TotalKeystrokes, Is.EqualTo(20));
        AssertClose(_state.Flow, 20d);
    }

    [Test]
    public void Keys_AreNotSavedWithoutTarget()
    {
        _state.RaiseSkill(SkillType.Multitasking);
        Bug bug = CreateBug(BugSeverity.Minor);
        WriteCode(9);
        AssertClose(bug.FixProgress, 0d);

        _state.SideFixer.Add(bug);
        WriteCode(9);
        AssertClose(bug.FixProgress, 0d);
        WriteCode(1);
        AssertClose(bug.FixProgress, 1d);
    }

    [Test]
    public void ManyTargets_FixOnlyFirstStarted()
    {
        _state.RaiseSkill(SkillType.Multitasking, 5);
        Bug older = CreateBug(BugSeverity.Normal);
        Bug first = CreateBug(BugSeverity.Normal);
        _state.SideFixer.Add(first);
        _state.SideFixer.Add(first);
        _state.SideFixer.Add(older);
        WriteCode(10);
        AssertClose(first.FixProgress, 5d);
        AssertClose(older.FixProgress, 0d);

        // 같은 버그를 고치던 debug 하나를 닫아도 나머지 하나가 이어서 고침
        _state.SideFixer.Remove(first);
        WriteCode(10);
        AssertClose(first.FixProgress, 10d);
        _state.SideFixer.Remove(first);
        WriteCode(10);
        AssertClose(first.FixProgress, 10d);
        AssertClose(older.FixProgress, 5d);
    }

    [Test]
    public void DebugTyping_DoesNotFixOtherTargets()
    {
        _state.RaiseSkill(SkillType.Multitasking, 5);
        Bug side = CreateBug(BugSeverity.Normal);
        Bug typed = CreateBug(BugSeverity.Normal);
        _state.SideFixer.Add(side);
        _state.SideFixer.Add(typed);
        BugFixer fixer = new(_state);
        for (int i = 0; i < 10; i++)
        {
            fixer.Type(typed, out _);
        }

        AssertClose(typed.FixProgress, 10d);
        AssertClose(side.FixProgress, 0d);
    }

    private void WriteCode(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _state.WriteCode();
        }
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
