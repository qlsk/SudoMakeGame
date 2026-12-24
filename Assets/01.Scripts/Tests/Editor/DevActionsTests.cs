using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 개발자 패널의 동작이 게임 규칙을 깨지 않고 상태를 바꾸는지 확인하는 테스트
public class DevActionsTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const double Tolerance = 1e-6;

    private GameState _state;
    private DevActions _actions;

    [SetUp]
    public void SetUp()
    {
        // 결과가 매번 같도록 난수를 고정
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath), new Random(1));
        _actions = new DevActions(_state);
    }

    [Test]
    public void SetAmount_SetsExactValueAndStopsAtZero()
    {
        foreach (ResourceBalance resource in _state.Balance.Resources)
        {
            _actions.SetAmount(resource, 1e9);
            Assert.That(_state.GetAmount(resource.Type), Is.EqualTo(1e9).Within(Tolerance));
            _actions.SetAmount(resource, -5d);
            Assert.That(_state.GetAmount(resource.Type), Is.EqualTo(0d));
        }
    }

    [Test]
    public void RaiseTotalCode_KeepsOwnedCode()
    {
        _state.Add(ResourceType.Code, 10d);
        _actions.RaiseTotalCode(1750d);
        Assert.That(_state.TotalCode, Is.EqualTo(1750d).Within(Tolerance));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(10d).Within(Tolerance));
    }

    [TestCase(ProgramNames.Code)]
    [TestCase(ProgramNames.Stats)]
    [TestCase(ProgramNames.Build)]
    [TestCase(ProgramNames.Release)]
    [TestCase(ProgramNames.Upgrade)]
    [TestCase(ProgramNames.Debug)]
    public void UnlockProgram_MeetsUnlockRule(string program)
    {
        UnlockRules rules = new(_state);
        Assert.That(rules.IsProgramUnlocked(program), Is.False);

        _actions.UnlockProgram(program);

        Assert.That(rules.IsProgramUnlocked(program), Is.True);
    }

    [Test]
    public void Learn_AlsoRaisesPrerequisites()
    {
        _actions.Learn(_state.GetSkill(SkillType.QualityAssurance));

        // 배운 스킬은 모두 앞 스킬이 필요한 레벨에 닿은 상태여야 함
        UnlockRules rules = new(_state);
        Assert.That(_state.HasSkill(SkillType.QualityAssurance), Is.True);
        Assert.That(_state.GetSkillLevel(SkillType.BasicProgramming), Is.EqualTo(5));
        Assert.That(
            _state.Balance.Skills.Where(skill => _state.HasSkill(skill.Type)).All(rules.IsSkillUnlocked), Is.True);
    }

    [Test]
    public void AddLevels_StopsAtMaxLevel()
    {
        _actions.AddLevels(_state.GetSkill(SkillType.Tmux), 10);
        Assert.That(_state.GetSkillLevel(SkillType.Tmux), Is.EqualTo(2));

        _actions.MaxAllSkills();
        Assert.That(
            _state.Balance.Skills.All(skill => _state.GetSkillLevel(skill.Type) == skill.MaxLevel), Is.True);
    }

    [Test]
    public void CreateBug_MakesOnlyRequestedSeverityUntilFull()
    {
        for (int i = 0; i < _state.Balance.MaxBugs; i++)
        {
            Assert.That(_actions.CreateBug(BugSeverity.Critical), Is.Not.Null);
        }

        Assert.That(_state.Bugs.Items.All(bug => bug.Severity == BugSeverity.Critical), Is.True);
        Assert.That(_actions.CreateBug(BugSeverity.Critical), Is.Null);

        _actions.ClearBugs();
        Assert.That(_state.Bugs.Items, Is.Empty);
    }

    [Test]
    public void SkipTime_AdvancesAutoTyping()
    {
        // 초당 1타 × 키당 1코드
        _state.RaiseSkill(SkillType.ArtificialIntelligence);
        _actions.SkipTime(60d, Array.Empty<TerminalSession>());
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(60d).Within(Tolerance));
    }

    [Test]
    public void SkipTime_RedrawsOpenProgramsAtMostOnce()
    {
        // 열어 두면 0.2초마다 화면을 다시 그리는 프로그램들
        IProgram[] programs =
        {
            new StatsProgram(_state),
            new UpgradeProgram(_state),
        };
        foreach (IProgram program in programs)
        {
            TerminalSession session = CreateSession(program);
            int redrawCount = 0;
            session.OutputChanged += () => redrawCount++;

            _actions.SkipTime(8d * 3600d, new[] { session });

            Assert.That(redrawCount, Is.LessThanOrEqualTo(1), program.GetType().Name);
        }
    }

    [Test]
    public void SkipTime_FinishesRunningBuild()
    {
        // 첫 번째 규모(미니게임)의 빌드를 시작
        _state.Add(ResourceType.Code, 400d);
        TerminalSession session = CreateSession(new BuildProgram(_state));
        session.Submit("1");
        Assert.That(_state.BuildCount, Is.EqualTo(0));

        _actions.SkipTime(3600d, new[] { session });

        Assert.That(_state.BuildCount, Is.EqualTo(1));
    }

    // 프로그램을 실행 중인 세션을 만든다
    private TerminalSession CreateSession(IProgram program)
    {
        TerminalSession session = new(new CommandShell(_state), new VirtualFileSystem());
        session.StartProgram(program);
        return session;
    }
}
