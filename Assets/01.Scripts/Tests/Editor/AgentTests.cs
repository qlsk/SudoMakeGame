using System;
using NUnit.Framework;
using UnityEditor;

// AI Agent의 구매, 배치, 속도, 유지비와 업무 결과가 GDD와 맞는지 확인하는 테스트
public class AgentTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const double Tolerance = 1e-6;

    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        _state = CreateState(0.99d);
    }

    [Test]
    public void Buy_RaisesCostAndStopsAtRam()
    {
        // 첫 Agent는 돈 2,000,000 + 연구 10, 다음은 1.3배
        Assert.That(_state.Agents.TryBuy(), Is.False);
        GiveCosts();
        Assert.That(_state.Agents.TryBuy(), Is.True);
        AssertClose(_state.GetAmount(ResourceType.Money), 0d);
        AssertClose(_state.Agents.GetCosts()[0].Amount, 2600000d);
        AssertClose(_state.Agents.GetCosts()[1].Amount, 13d);

        // RAM 0레벨이면 터미널 지식까지 합쳐 2명까지
        GiveCosts();
        Assert.That(_state.Agents.TryBuy(), Is.True);
        GiveCosts();
        Assert.That(_state.Agents.TryBuy(), Is.False);
        _state.AddUpgradeLevel(UpgradeType.Ram);
        Assert.That(_state.Agents.TryBuy(), Is.True);
    }

    [Test]
    public void Assign_UsesOnlyIdleAgents()
    {
        BuyAgents(3);
        Assert.That(_state.Agents.TryAssign(AgentTask.Build, 2), Is.True);
        Assert.That(_state.Agents.TryAssign(AgentTask.Coding, 2), Is.False);
        Assert.That(_state.Agents.TryAssign(AgentTask.Coding, -1), Is.False);
        Assert.That(_state.Agents.TryAssign(AgentTask.Build, 3), Is.True);
        Assert.That(_state.Agents.IdleCount, Is.EqualTo(0));
        Assert.That(_state.Agents.TryAssign(AgentTask.Build, 0), Is.True);
        Assert.That(_state.Agents.IdleCount, Is.EqualTo(3));
    }

    [Test]
    public void Speed_DependsOnComputePower()
    {
        // 연산력 10이면 1명은 제 속도, 2명은 절반씩
        BuyAgents(2);
        _state.Agents.TryAssign(AgentTask.Coding, 1);
        AssertClose(_state.Agents.GetSpeed(AgentTask.Coding), 1d);
        _state.Agents.TryAssign(AgentTask.Debugging, 1);
        AssertClose(_state.Agents.GetSpeed(AgentTask.Coding), 0.5d);

        // 연산력이 남아도 최대 2배
        AddLevels(UpgradeType.Gpu, 9);
        AssertClose(_state.Agents.GetSpeed(AgentTask.Coding), 2d);
    }

    [Test]
    public void Upkeep_IsPaidOnlyByAssignedAgents()
    {
        BuyAgents(2);
        _state.Add(ResourceType.Money, 10000d);
        _state.Tick(1d);
        AssertClose(_state.GetAmount(ResourceType.Money), 10000d);

        _state.Agents.TryAssign(AgentTask.Coding, 1);
        AssertClose(_state.GetRate(ResourceType.Money), -500d);
        _state.Tick(1d);
        AssertClose(_state.GetAmount(ResourceType.Money), 9500d);

        // 모델 경량화는 레벨마다 10% 감소
        _state.AddUpgradeLevel(UpgradeType.ModelOptimization);
        _state.Tick(1d);
        AssertClose(_state.GetAmount(ResourceType.Money), 9050d);
    }

    [Test]
    public void Coding_StopsWithoutMoney()
    {
        // 1초치 유지비만 있으면 10초가 흘러도 1초만 일함
        double multiplier = _state.KnowledgeCodeMultiplier;
        BuyAgents(1);
        _state.Agents.TryAssign(AgentTask.Coding, 1);
        _state.Add(ResourceType.Money, 500d);
        _state.Tick(10d);
        AssertClose(_state.GetAmount(ResourceType.Code), 20d * multiplier);
        Assert.That(_state.Agents.IsShortOfUpkeep, Is.True);
        _state.Tick(10d);
        AssertClose(_state.GetAmount(ResourceType.Code), 20d * multiplier);
        Assert.That(_state.Bugs.Items, Is.Empty);
    }

    [Test]
    public void Coding_DoublesTechnicalDebt()
    {
        _state.AddKnowledge(KnowledgeType.Refactoring);
        BuyAgents(1);
        _state.Agents.TryAssign(AgentTask.Coding, 1);
        _state.Add(ResourceType.Money, 5000d);
        _state.Tick(10d);
        double code = _state.GetAmount(ResourceType.Code);
        double debt = code / _state.GetLimit(ResourceType.Code) * 8d * 2d;
        AssertClose(_state.GetAmount(ResourceType.TechnicalDebt), debt);
    }

    [Test]
    public void Build_PicksLargestScaleWithoutKnowHow()
    {
        // 코드 700이면 인디(300)를 두 번 할 수 있음
        _state.Add(ResourceType.Fans, 15d);
        _state.AddUpgradeLevel(UpgradeType.Hdd);
        _state.Add(ResourceType.Code, 700d);
        BuyAgents(1);
        _state.Add(ResourceType.Money, 900000d);
        _state.AddUpgradeLevel(UpgradeType.Gpu);
        _state.Agents.TryAssign(AgentTask.Build, 1);
        double code = _state.GetAmount(ResourceType.Code);
        _state.Tick(1d);
        BuildJob job = _state.AgentWork.CurrentBuild;
        Assert.That(job.Plan.Scale.Scale, Is.EqualTo(GameScale.Indie));
        AssertClose(_state.GetAmount(ResourceType.Code), code - job.Plan.RequiredCode);

        // 연산력 20이면 1명이 2배 속도
        _state.Tick(job.Plan.Seconds / 2d - 1d);
        Assert.That(job.IsCompleted, Is.False);
        _state.Tick(1d);
        Assert.That(job.IsCompleted, Is.True);
        AssertClose(_state.GetAmount(ResourceType.KnowHow), 0d);
        AssertClose(_state.GetAmount(ResourceType.Package), job.Plan.Packages);
    }

    [Test]
    public void Build_Unassigned_ReturnsCode()
    {
        BuyAgents(1);
        _state.Add(ResourceType.Money, 5000d);
        _state.Add(ResourceType.Code, 100d);
        _state.Agents.TryAssign(AgentTask.Build, 1);
        _state.Tick(1d);
        AssertClose(_state.GetAmount(ResourceType.Code), 70d);
        _state.Agents.TryAssign(AgentTask.Build, 0);
        AssertClose(_state.GetAmount(ResourceType.Code), 100d);
        Assert.That(_state.Builds, Is.Empty);
        Assert.That(_state.AgentWork.CurrentBuild, Is.Null);
    }

    [Test]
    public void Build_StopsWithoutMoney()
    {
        BuyAgents(1);
        _state.Add(ResourceType.Money, 1000d);
        _state.Add(ResourceType.Code, 100d);
        _state.Agents.TryAssign(AgentTask.Build, 1);
        _state.Tick(1d);
        _state.Tick(100d);
        AssertClose(_state.AgentWork.CurrentBuild.ElapsedSeconds, 1d);
    }

    [Test]
    public void BuildHallucination_DropsQualityOrUsesTestCases()
    {
        // 확률 0.15보다 작은 값이 나오면 할루시네이션
        _state = CreateState(0.14d);
        BuyAgents(1);
        _state.Add(ResourceType.Money, 100000d);
        _state.Add(ResourceType.Code, 100d);
        _state.Add(ResourceType.TestCase, 5d);
        _state.Agents.TryAssign(AgentTask.Build, 1);
        _state.Tick(1d);
        BuildPlan plan = _state.AgentWork.CurrentBuild.Plan;
        Assert.That(plan.IsHallucinationBlocked, Is.True);
        AssertClose(plan.Quality, 1d);
        AssertClose(_state.GetAmount(ResourceType.TestCase), 0d);

        // 테스트 케이스를 다 쓰면 품질이 0.3배로 떨어지고 평판도 깎임
        _state.Tick(20d);
        plan = _state.AgentWork.CurrentBuild.Plan;
        Assert.That(plan.IsHallucinating, Is.True);
        Assert.That(plan.IsHallucinationBlocked, Is.False);
        AssertClose(plan.Quality, 0.3d);
        Assert.That(plan.Reputation, Is.LessThan(0d));
    }

    [Test]
    public void HallucinationChance_UsesGrepAndModelOptimization()
    {
        AssertClose(_state.HallucinationChance, 0.15d);
        _state.AddUpgradeLevel(UpgradeType.ModelOptimization);
        AssertClose(_state.HallucinationChance, 0.16d);
        _state.AddFormatUpgrade(FormatUpgradeType.Grep);
        AssertClose(_state.HallucinationChance, 0.06d);
    }

    [Test]
    public void Release_RunsEveryInterval()
    {
        BuyAgents(1);
        _state.Add(ResourceType.Money, 400000d);
        _state.Add(ResourceType.Package, 3d);
        _state.Agents.TryAssign(AgentTask.Release, 1);
        _state.Tick(599d);
        AssertClose(_state.GetAmount(ResourceType.Package), 3d);
        AssertClose(_state.AgentWork.SecondsToRelease, 1d);
        _state.Tick(1d);
        AssertClose(_state.GetAmount(ResourceType.Package), 0d);
        Assert.That(_state.ReleaseCount, Is.EqualTo(1));

        // 패키지가 없으면 배포로 세지 않음
        _state.Tick(600d);
        Assert.That(_state.ReleaseCount, Is.EqualTo(1));
    }

    [Test]
    public void Debugging_FixesOldestWithoutKnowHow()
    {
        // 난수가 0.99면 치명 버그(수정량 80)만 생김
        Bug first = _state.Bugs.Create(false);
        Bug second = _state.Bugs.Create(false);
        BuyAgents(1);
        _state.Add(ResourceType.Money, 100000d);
        double codingPower = _state.GetAmount(ResourceType.CodingPower);
        _state.Agents.TryAssign(AgentTask.Debugging, 1);
        _state.Tick(100d);
        Assert.That(first.Severity, Is.EqualTo(BugSeverity.Critical));
        Assert.That(first.State, Is.EqualTo(BugState.Fixed));
        AssertClose(second.FixProgress, 20d);
        AssertClose(_state.GetAmount(ResourceType.KnowHow), 0d);
        Assert.That(_state.GetAmount(ResourceType.CodingPower), Is.GreaterThan(codingPower));
    }

    [Test]
    public void DebugHallucination_CreatesBugOrUsesTestCases()
    {
        // 난수가 0이면 경미 버그(수정량 10 이하)만 생기고 항상 할루시네이션
        _state = CreateState(0d);
        Bug first = _state.Bugs.Create(false);
        Bug second = _state.Bugs.Create(false);
        BuyAgents(1);
        _state.Add(ResourceType.Money, 100000d);
        _state.Add(ResourceType.TestCase, 5d);
        _state.Agents.TryAssign(AgentTask.Debugging, 1);
        _state.Tick(first.Balance.FixAmount);
        Assert.That(first.State, Is.EqualTo(BugState.Fixed));
        AssertClose(_state.GetAmount(ResourceType.TestCase), 0d);

        // 막지 못하면 그 버그는 남고 새 버그가 생김
        _state.Tick(second.Balance.FixAmount);
        Assert.That(second.State, Is.EqualTo(BugState.Open));
        AssertClose(second.FixProgress, 0d);
        Assert.That(_state.Bugs.Items.Count, Is.EqualTo(2));
    }

    // 터미널 지식을 배운 상태를 만든다(roll은 확률 계산에 나올 값)
    private static GameState CreateState(double roll)
    {
        BalanceData balance = AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath);
        GameState state = new(balance, new FixedRandom(roll));
        state.AddKnowledge(KnowledgeType.Terminal);
        return state;
    }

    // 다음 Agent를 살 비용을 정확히 채운다
    private void GiveCosts()
    {
        foreach (ResourceAmount cost in _state.Agents.GetCosts())
        {
            _state.Add(cost.Type, cost.Amount - _state.GetAmount(cost.Type));
        }
    }

    // Agent를 count명 산다(모자란 RAM은 채움)
    private void BuyAgents(int count)
    {
        while (_state.PaneCapacity < count)
        {
            _state.AddUpgradeLevel(UpgradeType.Ram);
        }

        for (int i = 0; i < count; i++)
        {
            GiveCosts();
            Assert.That(_state.Agents.TryBuy(), Is.True);
        }
    }

    private void AddLevels(UpgradeType type, int count)
    {
        for (int i = 0; i < count; i++)
        {
            _state.AddUpgradeLevel(type);
        }
    }

    private static void AssertClose(double actual, double expected)
    {
        Assert.That(actual, Is.EqualTo(expected).Within(Tolerance));
    }

    // 항상 같은 값이 나오는 난수
    private class FixedRandom : Random
    {
        private readonly double _value;

        public FixedRandom(double value)
        {
            _value = value;
        }

        public override double NextDouble()
        {
            return _value;
        }
    }
}
