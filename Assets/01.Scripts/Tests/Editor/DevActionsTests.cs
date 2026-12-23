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
    public void SetAmount_StaysBetweenMinimumAndLimit()
    {
        foreach (ResourceBalance resource in _state.Balance.Resources)
        {
            // 한계치가 없는 재화는 넣은 값 그대로
            _actions.SetAmount(resource, 1e9);
            double expected = Math.Min(1e9, _state.GetLimit(resource.Type));
            Assert.That(_state.GetAmount(resource.Type), Is.EqualTo(expected).Within(Tolerance));

            _actions.SetAmount(resource, 0d);
            Assert.That(
                _state.GetAmount(resource.Type), Is.EqualTo(resource.MinimumAfterSpending).Within(Tolerance));
        }
    }

    [Test]
    public void RaiseTotalCode_PassesLimitAndKeepsOwnedCode()
    {
        _state.Add(ResourceType.Code, 10d);
        double target = _state.GetLimit(ResourceType.Code) * 3.5;

        _actions.RaiseTotalCode(target);

        Assert.That(_state.TotalCode, Is.EqualTo(target).Within(Tolerance));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(10d).Within(Tolerance));
    }

    [TestCase(ProgramNames.Code)]
    [TestCase(ProgramNames.Stats)]
    [TestCase(ProgramNames.Build)]
    [TestCase(ProgramNames.Release)]
    [TestCase(ProgramNames.Learn)]
    [TestCase(ProgramNames.Upgrade)]
    [TestCase(ProgramNames.Debug)]
    [TestCase(ProgramNames.Ai)]
    [TestCase(ProgramNames.Format)]
    public void UnlockProgram_MeetsUnlockRule(string program)
    {
        UnlockRules rules = new(_state);
        Assert.That(rules.IsProgramUnlocked(program), Is.False);

        _actions.UnlockProgram(program);

        Assert.That(rules.IsProgramUnlocked(program), Is.True);
    }

    [Test]
    public void Learn_AlsoLearnsPrerequisites()
    {
        _actions.Learn(KnowledgeType.ArtificialIntelligence);

        // 배운 지식은 모두 선행 지식도 배운 상태여야 함
        UnlockRules rules = new(_state);
        Assert.That(_state.HasKnowledge(KnowledgeType.ArtificialIntelligence), Is.True);
        Assert.That(
            _state.Balance.Knowledge.Where(item => _state.HasKnowledge(item.Type)).All(rules.IsKnowledgeUnlocked),
            Is.True);
    }

    [Test]
    public void AddLevels_StopsAtMaxLevel()
    {
        UpgradeBalance upgrade = _state.Balance.Upgrades.First(item => item.MaxLevel > 0);

        _actions.AddLevels(upgrade, upgrade.MaxLevel + 5);

        Assert.That(_state.GetUpgradeLevel(upgrade.Type), Is.EqualTo(upgrade.MaxLevel));
    }

    [Test]
    public void AddAgent_KeepsOwnedResourcesUntilMaxCount()
    {
        _actions.RaisePaneCapacity();
        Assert.That(_state.PaneCapacity, Is.EqualTo(_state.Balance.MaxPanes));

        // 비용보다 적게 가진 재화와 많이 가진 재화 모두 그대로 남아야 함
        _state.Add(ResourceType.Money, 1e9);
        _state.Add(ResourceType.Research, 3d);
        for (int i = 0; i < _state.Balance.MaxPanes; i++)
        {
            Assert.That(_actions.AddAgent(), Is.True);
        }

        Assert.That(_actions.AddAgent(), Is.False);
        Assert.That(_state.Agents.Count, Is.EqualTo(_state.Balance.MaxPanes));
        Assert.That(_state.GetAmount(ResourceType.Money), Is.EqualTo(1e9).Within(Tolerance));
        Assert.That(_state.GetAmount(ResourceType.Research), Is.EqualTo(3d).Within(Tolerance));
    }

    [Test]
    public void TryFormat_NeedsFansAndStopsRunningBuild()
    {
        _state.Add(ResourceType.Code, 400d);
        TerminalSession session = CreateSession(new BuildProgram(_state));
        session.Submit("1");
        Assert.That(_state.Builds, Is.Not.Empty);

        // 조건을 채우기 전에는 하던 일도 그대로
        Assert.That(_actions.TryFormat(new[] { session }), Is.False);
        Assert.That(session.IsProgramRunning, Is.True);

        _actions.FillFormatFans();
        Assert.That(_actions.TryFormat(new[] { session }), Is.True);
        Assert.That(session.IsProgramRunning, Is.False);
        Assert.That(_state.Builds, Is.Empty);
        Assert.That(_state.FormatCount, Is.EqualTo(1));
        Assert.That(_state.GetAmount(ResourceType.PermissionFragment), Is.GreaterThan(0d));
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
    public void SkipTime_AdvancesProduction()
    {
        _actions.SetAmount(_state.Balance.Resources.First(item => item.Type == ResourceType.PlanningPower), 1d);
        double expected = _state.GetRate(ResourceType.Idea) * 60d;

        _actions.SkipTime(60d, Array.Empty<TerminalSession>());

        Assert.That(expected, Is.GreaterThan(0d));
        Assert.That(_state.GetAmount(ResourceType.Idea), Is.EqualTo(expected).Within(1e-3));
    }

    [Test]
    public void SkipTime_RedrawsOpenProgramsAtMostOnce()
    {
        // 열어 두면 0.2초마다 화면을 다시 그리는 프로그램들(ai는 달라진 내용이 있을 때만)
        IProgram[] programs =
        {
            new StatsProgram(_state),
            new LearnProgram(_state),
            new UpgradeProgram(_state),
            new AiProgram(_state, () => true),
            new FormatProgram(_state),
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
