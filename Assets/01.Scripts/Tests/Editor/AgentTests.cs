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
