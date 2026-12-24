using System;
using NUnit.Framework;
using UnityEditor;

// 재화, 스킬 효과, 몰입, 크리티컬, 자동 타이핑이 GDD 8.2의 공식과 맞는지 확인하는 테스트
public class GameStateTests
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
    public void Spend_NeedsEnoughAndNeverGoesNegative()
    {
        _state.Add(ResourceType.Money, 0.5d);
        Assert.That(_state.TrySpend(new ResourceAmount(ResourceType.Money, 0.6d)), Is.False);
        AssertClose(_state.GetAmount(ResourceType.Money), 0.5d);

        // 소수 오차로 0.1이 남거나 모자라 보이지 않음
        Assert.That(_state.TrySpend(new ResourceAmount(ResourceType.Money, 0.4d)), Is.True);
        Assert.That(_state.TrySpend(new ResourceAmount(ResourceType.Money, 0.1d)), Is.True);
        Assert.That(_state.GetAmount(ResourceType.Money), Is.GreaterThanOrEqualTo(0d));
        Assert.Throws<ArgumentOutOfRangeException>(() => _state.Add(ResourceType.Money, -1d));
    }

    [Test]
    public void Code_HasNoLimitAndRefundIsNotCounted()
    {
        _state.Add(ResourceType.Code, 1e12);
        AssertClose(_state.GetAmount(ResourceType.Code), 1e12);

        // 돌려받은 코드는 새로 얻은 것이 아니므로 누적 코드에 더하지 않음
        ResourceAmount cost = new(ResourceType.Code, 1000d);
        _state.TrySpend(cost);
        _state.Refund(cost);
        AssertClose(_state.TotalCode, 1e12);
        AssertClose(_state.GetAmount(ResourceType.Code), 1e12);
    }

    [Test]
    public void ResourceChanged_FiresOnlyWhenAmountChanges()
    {
        int changes = 0;
        _state.ResourceChanged += _ => changes++;
        _state.Add(ResourceType.Money, 0d);
        Assert.That(changes, Is.EqualTo(0));
        _state.Add(ResourceType.Money, 1d);
        Assert.That(changes, Is.EqualTo(1));
    }

    [Test]
    public void BaseCode_MultipliesAmountRateAndMilestones()
    {
        AssertClose(_state.BaseCode, 1d);

        // 기초 10, 심화 5: (1 + 20) × 2 = 42
        _state.RaiseSkill(SkillType.BasicProgramming, 10);
        AssertClose(_state.BaseCode, 21d);
        _state.RaiseSkill(SkillType.AdvancedProgramming, 5);
        AssertClose(_state.BaseCode, 42d);

        // 이정표는 ×5, ×8, ×10을 모두 곱함
        _state.RaiseSkill(SkillType.FileSystem);
        AssertClose(_state.BaseCode, 210d);
        _state.RaiseSkill(SkillType.Compression);
        AssertClose(_state.BaseCode, 1680d);
        _state.RaiseSkill(SkillType.RegularExpression);
        AssertClose(_state.BaseCode, 16800d);
    }

    [Test]
    public void Flow_FillsWithKeysAndDecaysAfterThreeSeconds()
    {
        // 처음부터 키마다 1씩 차고 100에서 멈춤
        for (int i = 0; i < 120; i++)
        {
            _state.RecordKeystroke();
        }

        AssertClose(_state.Flow, 100d);
        AssertClose(_state.FlowMultiplier, 1.5d);
        _state.RaiseSkill(SkillType.DeepWork, 5);
        AssertClose(_state.FlowMultiplier, 2.5d);

        // 3초까지는 그대로, 그 뒤로 초당 5씩 줄고 0에서 멈춤
        _state.Tick(3d);
        AssertClose(_state.Flow, 100d);
        _state.Tick(2d);
        AssertClose(_state.Flow, 90d);
        _state.Tick(100d);
        AssertClose(_state.Flow, 0d);
        AssertClose(_state.FlowMultiplier, 1d);

        // 다시 치면 쉰 시간을 처음부터 셈
        _state.RecordKeystroke();
        _state.Tick(2d);
        AssertClose(_state.Flow, 1d);
    }

    [Test]
    public void WriteCode_GainsCodeBeforeFillingFlow()
    {
        // 첫 키는 몰입 0으로 계산하고, 두 번째 키부터 몰입 1이 반영됨
        AssertClose(_state.WriteCode().Amount, 1d);
        AssertClose(_state.WriteCode().Amount, 1.005d);
        AssertClose(_state.GetAmount(ResourceType.Code), 2.005d);
        AssertClose(_state.TotalCode, 2.005d);
        Assert.That(_state.TotalKeystrokes, Is.EqualTo(2));
    }

    [TestCase(0, 0)]
    [TestCase(24, 0)]
    [TestCase(25, 1)]
    [TestCase(50, 2)]
    [TestCase(74, 2)]
    [TestCase(75, 3)]
    [TestCase(99, 3)]
    [TestCase(100, 4)]
    public void FlowStage_RisesEveryQuarter(int keys, int expected)
    {
        for (int i = 0; i < keys; i++)
        {
            _state.RecordKeystroke();
        }

        Assert.That(_state.FlowStage, Is.EqualTo(expected));
    }

    [Test]
    public void CodeCritical_FollowsChanceAndDamage()
    {
        // 직감을 배우기 전에는 터지지 않음
        Assert.That(CountCriticals(1000), Is.EqualTo(0));

        _state.RaiseSkill(SkillType.Intuition, 5);
        AssertClose(_state.CodeCriticalChance, 0.5d);
        AssertClose(_state.CodeCriticalDamage, 2d);
        AssertClose(_state.CodeCriticalAverage, 1.5d);
        _state.RaiseSkill(SkillType.OpenSourceLibrary, 5);
        AssertClose(_state.CodeCriticalDamage, 7d);
        AssertClose(_state.CodeCriticalAverage, 4d);
        Assert.That(CountCriticals(2000), Is.InRange(900, 1100));
    }

    [Test]
    public void AutoCompletion_GivesBonusEveryThirtyKeysWithoutCritical()
    {
        _state.RaiseSkill(SkillType.AutoCompletion);
        _state.RaiseSkill(SkillType.Intuition, 5);
        for (int i = 0; i < 29; i++)
        {
            AssertClose(_state.WriteCode().Bonus, 0d);
        }

        // 30번째 키는 몰입 29로 계산: 키당 코드 1.145 × 5
        double before = _state.GetAmount(ResourceType.Code);
        CodeGain gain = _state.WriteCode();
        AssertClose(gain.Bonus, 5.725d);
        AssertClose(_state.GetAmount(ResourceType.Code) - before, gain.Amount + 5.725d);

        // 다시 30타를 세고, build나 debug에서 친 키는 세지 않음
        for (int i = 0; i < 29; i++)
        {
            AssertClose(_state.WriteCode().Bonus, 0d);
            _state.RecordKeystroke();
        }

        // 5레벨은 25배(몰입 88)
        _state.RaiseSkill(SkillType.AutoCompletion, 5);
        AssertClose(_state.WriteCode().Bonus, 1.44d * 25d);
    }

    [Test]
    public void AutoCompletion_NeedsSkill()
    {
        for (int i = 0; i < 90; i++)
        {
            AssertClose(_state.WriteCode().Bonus, 0d);
        }
    }

    [Test]
    public void FlowBurst_MakesEveryKeyCriticalForSeconds()
    {
        // 몰입이 다 차기 전의 키와 build, debug에서 친 키는 세지 않음
        _state.RaiseSkill(SkillType.FlowBurst);
        FillFlow();
        Assert.That(CountCriticals(99), Is.EqualTo(0));
        Assert.That(_state.IsFlowBursting, Is.False);
        _state.RecordKeystroke();
        Assert.That(_state.IsFlowBursting, Is.False);

        // 100번째 키로 시작하고 그다음 키부터 확정: 키당 1.5 × 데미지 2
        Assert.That(_state.WriteCode().IsCritical, Is.False);
        AssertClose(_state.FlowBurstSeconds, 2d);
        CodeGain gain = _state.WriteCode();
        Assert.That(gain.IsCritical, Is.True);
        AssertClose(gain.Amount, 3d);

        // 버그 보상에 쓰는 평균은 원래 확률 그대로
        AssertClose(_state.CodeCriticalAverage, 1d);
        _state.Tick(2d);
        Assert.That(_state.WriteCode().IsCritical, Is.False);
    }

    [Test]
    public void FlowBurst_KeepsCountWhenFlowDrops()
    {
        _state.RaiseSkill(SkillType.FlowBurst, 5);
        FillFlow();
        CountCriticals(60);
        _state.Tick(30d);
        AssertClose(_state.Flow, 0d);

        // 몰입을 다시 채우면 남은 40타만 치면 됨
        FillFlow();
        CountCriticals(39);
        Assert.That(_state.IsFlowBursting, Is.False);
        _state.WriteCode();
        AssertClose(_state.FlowBurstSeconds, 10d);

        // 폭발 중에 친 키도 세며, 다시 채우면 시간을 더하지 않고 처음부터 셈
        _state.Tick(1d);
        Assert.That(CountCriticals(99), Is.EqualTo(99));
        AssertClose(_state.FlowBurstSeconds, 9d);
        _state.WriteCode();
        AssertClose(_state.FlowBurstSeconds, 10d);
    }

    [Test]
    public void Trance_RaisesCodeOnlyDuringFlowBurst()
    {
        _state.RaiseSkill(SkillType.FlowBurst);
        _state.RaiseSkill(SkillType.Trance, 5);
        FillFlow();
        AssertClose(_state.CodePerKey, 1.5d);
        CountCriticals(100);

        // 폭발 중에는 5레벨 2배에 크리티컬 2배까지 곱함
        AssertClose(_state.CodePerKey, 3d);
        AssertClose(_state.WriteCode().Amount, 6d);
        _state.Tick(2d);
        AssertClose(_state.CodePerKey, 1.5d);
    }

    [Test]
    public void FlowBurst_NeedsSkill()
    {
        FillFlow();
        Assert.That(CountCriticals(300), Is.EqualTo(0));
        Assert.That(_state.IsFlowBursting, Is.False);
    }

    [Test]
    public void AutoTyping_UsesBaseCodeWithoutFlowOrBugs()
    {
        // 배우기 전에는 저절로 쌓이지 않음
        _state.Tick(10d);
        AssertClose(_state.GetAmount(ResourceType.Code), 0d);

        // AI 5레벨: 초당 5타 × 기본 코드 3. 몰입 배율은 받지 않음
        _state.RaiseSkill(SkillType.QualityAssurance);
        _state.RaiseSkill(SkillType.BasicProgramming);
        _state.RaiseSkill(SkillType.ArtificialIntelligence, 5);
        for (int i = 0; i < 50; i++)
        {
            _state.RecordKeystroke();
        }

        AssertClose(_state.CodePerSecond, 15d);
        for (int i = 0; i < 100; i++)
        {
            _state.Tick(10d);
        }

        AssertClose(_state.GetAmount(ResourceType.Code), 15000d);
        Assert.That(_state.Bugs.Items, Is.Empty);
        Assert.That(_state.TotalKeystrokes, Is.EqualTo(50));
    }

    [Test]
    public void PairProgramming_SpeedsUpAutoTypingAtFullFlow()
    {
        _state.RaiseSkill(SkillType.ArtificialIntelligence, 5);
        _state.RaiseSkill(SkillType.PairProgramming, 5);
        for (int i = 0; i < 99; i++)
        {
            _state.RecordKeystroke();
        }

        // 몰입 99까지는 그대로, 100이면 5타 × 2
        AssertClose(_state.AutoKeysPerSecond, 5d);
        _state.RecordKeystroke();
        AssertClose(_state.AutoKeysPerSecond, 10d);
        _state.Tick(1d);
        AssertClose(_state.GetAmount(ResourceType.Code), 10d);

        // 쉬어서 몰입이 줄면 원래대로 돌아옴
        _state.Tick(3d);
        AssertClose(_state.AutoKeysPerSecond, 5d);
    }

    [Test]
    public void PaneCapacity_GrowsWithTmuxAndQaUpToFour()
    {
        Assert.That(_state.PaneCapacity, Is.EqualTo(1));
        _state.RaiseSkill(SkillType.Tmux);
        Assert.That(_state.PaneCapacity, Is.EqualTo(2));
        _state.RaiseSkill(SkillType.Tmux, 2);
        Assert.That(_state.PaneCapacity, Is.EqualTo(3));

        // QA는 레벨과 상관없이 배울 때 한 번만 늘림
        _state.RaiseSkill(SkillType.QualityAssurance);
        Assert.That(_state.PaneCapacity, Is.EqualTo(4));
        _state.RaiseSkill(SkillType.QualityAssurance, 5);
        Assert.That(_state.PaneCapacity, Is.EqualTo(4));
    }

    [Test]
    public void PaneCapacity_GrowsWithQaBeforeTmux()
    {
        _state.RaiseSkill(SkillType.QualityAssurance);
        Assert.That(_state.PaneCapacity, Is.EqualTo(2));
    }

    // code에서 친 키 중 크리티컬이 터진 수를 세고, 얻은 코드가 데미지만큼인지 확인한다
    private void FillFlow()
    {
        for (int i = 0; i < 100; i++)
        {
            _state.RecordKeystroke();
        }
    }

    private int CountCriticals(int keys)
    {
        int count = 0;
        for (int i = 0; i < keys; i++)
        {
            double normal = _state.CodePerKey;
            CodeGain gain = _state.WriteCode();
            AssertClose(gain.Amount, gain.IsCritical ? normal * _state.CodeCriticalDamage : normal);
            count += gain.IsCritical ? 1 : 0;
        }

        return count;
    }

    private static void AssertClose(double actual, double expected)
    {
        Assert.That(actual, Is.EqualTo(expected).Within(Tolerance));
    }
}
