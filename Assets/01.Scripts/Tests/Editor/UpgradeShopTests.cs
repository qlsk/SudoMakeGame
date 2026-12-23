using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 업그레이드의 비용 상승, 구매, 해금 조건이 GDD와 맞는지 확인하는 테스트
public class UpgradeShopTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const double Tolerance = 1e-6;

    private GameState _state;
    private UpgradeShop _shop;
    private UnlockRules _rules;

    [SetUp]
    public void SetUp()
    {
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _shop = new UpgradeShop(_state);
        _rules = new UnlockRules(_state);
    }

    [TestCase(UpgradeType.Planning, 3, 87.88d, 65.91d)]
    [TestCase(UpgradeType.CodingPractice, 2, 101.4d)]
    [TestCase(UpgradeType.Cpu, 1, 520d, 2.6d)]
    [TestCase(UpgradeType.Ram, 1, 600d, 20d)]
    [TestCase(UpgradeType.Hdd, 2, 169d, 9d)]
    [TestCase(UpgradeType.MerchandiseStore, 2, 33.8d, 10d)]
    public void GetCosts_MatchesGddExamples(UpgradeType type, int level, params double[] expected)
    {
        for (int i = 0; i < level; i++)
        {
            _state.AddUpgradeLevel(type);
        }

        double[] costs = _shop.GetCosts(Find(type)).Select(cost => cost.Amount).ToArray();
        Assert.That(costs, Is.EqualTo(expected).Within(Tolerance));
    }

    [Test]
    public void TryBuy_SpendsAndRaisesLevel()
    {
        _state.Add(ResourceType.Code, 100d);
        Assert.That(_shop.TryBuy(Find(UpgradeType.CodingPractice)), Is.True);
        Assert.That(_state.GetUpgradeLevel(UpgradeType.CodingPractice), Is.EqualTo(1));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(40d).Within(Tolerance));

        // 다음 비용 78은 낼 수 없으므로 그대로
        Assert.That(_shop.TryBuy(Find(UpgradeType.CodingPractice)), Is.False);
        Assert.That(_state.GetUpgradeLevel(UpgradeType.CodingPractice), Is.EqualTo(1));
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(40d).Within(Tolerance));
    }

    [Test]
    public void Ram_StopsAtMaxLevel()
    {
        _state.AddKnowledge(KnowledgeType.Terminal);
        for (int i = 0; i < 4; i++)
        {
            Assert.That(_shop.IsMaxLevel(Find(UpgradeType.Ram)), Is.False);
            _state.AddUpgradeLevel(UpgradeType.Ram);
        }

        _state.Add(ResourceType.Money, 1000000d);
        _state.Add(ResourceType.Package, 50d);
        Assert.That(_state.PaneCapacity, Is.EqualTo(6));
        Assert.That(_shop.TryBuy(Find(UpgradeType.Ram)), Is.False);
        Assert.That(_state.GetAmount(ResourceType.Package), Is.EqualTo(50d));
    }

    [Test]
    public void Mouse_CostsMoneyAndPackagesOnceAndResetsOnFormat()
    {
        // 터미널 지식으로 열리고 돈 100 + 패키지 3에 한 번만 살 수 있음
        UpgradeBalance mouse = Find(UpgradeType.Mouse);
        _state.AddKnowledge(KnowledgeType.Terminal);
        Assert.That(GetUnlocked(), Has.Member(UpgradeType.Mouse));
        Assert.That(_state.HasMouse, Is.False);

        _state.Add(ResourceType.Money, 99d);
        _state.Add(ResourceType.Package, 3d);
        Assert.That(_shop.TryBuy(mouse), Is.False);

        _state.Add(ResourceType.Money, 1d);
        Assert.That(_shop.TryBuy(mouse), Is.True);
        Assert.That(_state.HasMouse, Is.True);
        Assert.That(_state.GetAmount(ResourceType.Money), Is.EqualTo(0d).Within(Tolerance));
        Assert.That(_state.GetAmount(ResourceType.Package), Is.EqualTo(0d).Within(Tolerance));

        // 최대 1레벨이라 더 살 수 없음
        _state.Add(ResourceType.Money, 1000d);
        _state.Add(ResourceType.Package, 30d);
        Assert.That(_shop.IsMaxLevel(mouse), Is.True);
        Assert.That(_shop.TryBuy(mouse), Is.False);

        // 포맷하면 다시 사야 함
        _state.Format();
        Assert.That(_state.HasMouse, Is.False);
    }

    [Test]
    public void Unlock_FollowsReleaseAndKnowledge()
    {
        Assert.That(GetUnlocked(), Is.Empty);

        // 첫 배포: 코딩 연습, 외주, HDD, NAS, 클라우드 스토리지, 기계식 키보드
        _state.RecordRelease();
        Assert.That(GetUnlocked(), Is.EquivalentTo(new[]
        {
            UpgradeType.CodingPractice, UpgradeType.Outsourcing, UpgradeType.Hdd,
            UpgradeType.Nas, UpgradeType.CloudStorage, UpgradeType.MechanicalKeyboard,
        }));

        _state.AddKnowledge(KnowledgeType.Terminal);
        Assert.That(GetUnlocked(), Has.Member(UpgradeType.Ram));
        Assert.That(GetUnlocked(), Has.No.Member(UpgradeType.EspressoMachine));

        // 커피 지식을 배우면 카페인과 관련 업그레이드가 함께 열림
        Assert.That(_rules.IsResourceUnlocked(ResourceType.Caffeine), Is.False);
        _state.AddKnowledge(KnowledgeType.Coffee);
        Assert.That(_rules.IsResourceUnlocked(ResourceType.Caffeine), Is.True);
        Assert.That(GetUnlocked(), Has.Member(UpgradeType.EspressoMachine));
        Assert.That(GetUnlocked(), Has.Member(UpgradeType.ErgonomicChair));
    }

    private UpgradeBalance Find(UpgradeType type)
    {
        return _state.Balance.Upgrades.First(upgrade => upgrade.Type == type);
    }

    private List<UpgradeType> GetUnlocked()
    {
        return _state.Balance.Upgrades.Where(_rules.IsUpgradeUnlocked).Select(upgrade => upgrade.Type).ToList();
    }
}
