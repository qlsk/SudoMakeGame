using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 스킬의 비용 상승, 구매, 해금 조건이 GDD 3.5, 8.3과 맞는지 확인하는 테스트
public class SkillShopTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private SkillShop _shop;
    private UnlockRules _rules;

    [SetUp]
    public void SetUp()
    {
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _shop = new SkillShop(_state);
        _rules = new UnlockRules(_state);
    }

    // 첫 비용 × 상승률^레벨을 올림한 값
    [TestCase(SkillType.BasicProgramming, 0, ResourceType.Code, 100d)]
    [TestCase(SkillType.BasicProgramming, 1, ResourceType.Code, 240d)]
    [TestCase(SkillType.BasicProgramming, 4, ResourceType.Code, 3318d)]
    [TestCase(SkillType.BuildScript, 3, ResourceType.Package, 256d)]
    [TestCase(SkillType.Cpu, 1, ResourceType.Money, 91000d)]
    [TestCase(SkillType.AutoDebugging, 1, ResourceType.Code, 900000d)]
    [TestCase(SkillType.Tmux, 2, ResourceType.Code, 120000d)]
    [TestCase(SkillType.RegularExpression, 0, ResourceType.Code, 150000000d)]
    public void GetCost_MatchesGdd(SkillType type, int level, ResourceType resource, double expected)
    {
        _state.RaiseSkill(type, level);
        ResourceAmount cost = _shop.GetCosts(_state.GetSkill(type)).Single();
        Assert.That(cost.Type, Is.EqualTo(resource));
        Assert.That(cost.Amount, Is.EqualTo(expected));
    }

    // 코드, 패키지, 돈을 함께 내는 스킬
    [TestCase(SkillType.IssueTracker, 0, 150000d, 1000d, 100000d)]
    [TestCase(SkillType.Multitasking, 0, 300000d, 1500d, 200000d)]
    [TestCase(SkillType.Multitasking, 1, 1350000d, 6750d, 900000d)]
    [TestCase(SkillType.Multitasking, 4, 123018750d, 615094d, 82012500d)]
    public void GetCosts_MatchesGdd(SkillType type, int level, double code, double packages, double money)
    {
        _state.RaiseSkill(type, level);
        Assert.That(_shop.GetCosts(_state.GetSkill(type)), Is.EqualTo(new[]
        {
            new ResourceAmount(ResourceType.Code, code),
            new ResourceAmount(ResourceType.Package, packages),
            new ResourceAmount(ResourceType.Money, money),
        }));
    }

    // 하나라도 모자라면 다른 재화도 쓰지 않아야 함
    [TestCase(149999d, 1000d, 100000d)]
    [TestCase(150000d, 999d, 100000d)]
    [TestCase(150000d, 1000d, 99999d)]
    public void TryBuy_NeedsEveryResource(double code, double packages, double money)
    {
        SkillBalance skill = _state.GetSkill(SkillType.IssueTracker);
        _state.RaiseSkill(SkillType.QualityAssurance);
        _state.Add(ResourceType.Code, code);
        _state.Add(ResourceType.Package, packages);
        _state.Add(ResourceType.Money, money);
        Assert.That(_shop.TryBuy(skill), Is.False);
        AssertAmounts(code, packages, money);

        // 모자란 만큼 채우면 세 재화를 모두 냄
        _state.Add(ResourceType.Code, 150000d - code);
        _state.Add(ResourceType.Package, 1000d - packages);
        _state.Add(ResourceType.Money, 100000d - money);
        Assert.That(_shop.TryBuy(skill), Is.True);
        AssertAmounts(0d, 0d, 0d);
    }

    [Test]
    public void TryBuy_SpendsAndRaisesLevel()
    {
        SkillBalance skill = _state.GetSkill(SkillType.BasicProgramming);
        _state.Add(ResourceType.Code, 99d);
        Assert.That(_shop.TryBuy(skill), Is.False);
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(99d));

        _state.Add(ResourceType.Code, 11d);
        Assert.That(_shop.TryBuy(skill), Is.True);
        Assert.That(_state.GetSkillLevel(SkillType.BasicProgramming), Is.EqualTo(1));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(10d));
    }

    [Test]
    public void TryBuy_StopsAtMaxLevel()
    {
        _state.RaiseSkill(SkillType.BasicProgramming, 10);
        _state.Add(ResourceType.Code, 1e12);
        SkillBalance skill = _state.GetSkill(SkillType.BasicProgramming);
        Assert.That(_shop.IsMaxLevel(skill), Is.True);
        Assert.That(_shop.TryBuy(skill), Is.False);
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(1e12));
    }

    [Test]
    public void TryBuy_NeedsPrerequisiteLevel()
    {
        // 심화 프로그래밍은 기초 프로그래밍 3레벨에 열림
        SkillBalance skill = _state.GetSkill(SkillType.AdvancedProgramming);
        _state.Add(ResourceType.Code, 1e6);
        _state.RaiseSkill(SkillType.BasicProgramming, 2);
        Assert.That(_shop.TryBuy(skill), Is.False);
        _state.RaiseSkill(SkillType.BasicProgramming, 3);
        Assert.That(_shop.TryBuy(skill), Is.True);
    }

    [Test]
    public void Milestone_NeedsFansButDoesNotSpendThem()
    {
        SkillBalance skill = _state.GetSkill(SkillType.FileSystem);
        _state.RaiseSkill(SkillType.BasicProgramming, 5);
        _state.Add(ResourceType.Code, 30000d);
        _state.Add(ResourceType.Fans, 4999d);
        Assert.That(_shop.TryBuy(skill), Is.False);

        _state.Add(ResourceType.Fans, 1d);
        Assert.That(_shop.TryBuy(skill), Is.True);
        Assert.That(_state.GetAmount(ResourceType.Fans), Is.EqualTo(5000d));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(0d));
    }

    [Test]
    public void Tree_ShowsOnlyOneStepAhead()
    {
        // 처음에는 기초 프로그래밍만 보임
        Assert.That(GetVisible(), Is.EqualTo(new[] { SkillType.BasicProgramming }));

        // 1레벨을 배우면 바로 다음 스킬이 모두 보이고, 필요한 레벨에 닿은 것만 열림
        _state.RaiseSkill(SkillType.BasicProgramming);
        Assert.That(GetVisible(), Is.EquivalentTo(new[]
        {
            SkillType.BasicProgramming, SkillType.AdvancedProgramming, SkillType.DeepWork,
            SkillType.BuildScript, SkillType.Tmux, SkillType.FileSystem,
        }));
        Assert.That(IsUnlocked(SkillType.BuildScript), Is.True);
        Assert.That(IsUnlocked(SkillType.DeepWork), Is.False);
        _state.RaiseSkill(SkillType.BasicProgramming, 2);
        Assert.That(IsUnlocked(SkillType.DeepWork), Is.True);
    }

    private void AssertAmounts(double code, double packages, double money)
    {
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(code));
        Assert.That(_state.GetAmount(ResourceType.Package), Is.EqualTo(packages));
        Assert.That(_state.GetAmount(ResourceType.Money), Is.EqualTo(money));
    }

    private bool IsUnlocked(SkillType type)
    {
        return _rules.IsSkillUnlocked(_state.GetSkill(type));
    }

    private SkillType[] GetVisible()
    {
        return _state.Balance.Skills.Where(_rules.IsSkillVisible).Select(skill => skill.Type).ToArray();
    }
}
