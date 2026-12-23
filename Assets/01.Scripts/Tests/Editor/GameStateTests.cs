using NUnit.Framework;
using UnityEditor;

// GameState의 계산이 GDD의 규칙과 예시 값에 맞는지 확인하는 테스트(실제 밸런스 에셋을 씀)
public class GameStateTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const double Tolerance = 1e-6;

    private BalanceData _balance;
    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        // 테스트마다 처음 상태에서 시작
        _balance = AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath);
        _state = new GameState(_balance);
    }

    [Test]
    public void Balance_ContainsEveryItemInGdd()
    {
        Assert.That(_balance.Resources.Count, Is.EqualTo(20));
        Assert.That(_balance.Knowledge.Count, Is.EqualTo(25));
        Assert.That(_balance.Upgrades.Count, Is.EqualTo(45));
    }

    [Test]
    public void WriteCode_AtStart_GainsOneCodeOnly()
    {
        AssertClose(_state.CodePerKey, 1d);
        AssertClose(_state.WriteCode(), 1d);

        // 리팩터링과 딥 워크를 배우기 전에는 기술 부채와 몰입이 쌓이지 않음
        AssertAmount(ResourceType.TechnicalDebt, 0d);
        AssertClose(_state.Flow, 0d);
    }

    [Test]
    public void WriteCode_AtLimit_DiscardsOverflow()
    {
        _state.Add(ResourceType.Code, 500d);

        // 버려진 양은 현재 코드와 누적 코드에 들어가지 않음
        AssertClose(_state.WriteCode(), 0d);
        AssertAmount(ResourceType.Code, 500d);
        AssertClose(_state.TotalCode, 500d);
    }

    [Test]
    public void WriteCode_WithKnowledge_MultipliesCodeAndAddsDebt()
    {
        _state.AddKnowledge(KnowledgeType.CodingSkill);
        _state.AddKnowledge(KnowledgeType.Algorithm);
        _state.AddKnowledge(KnowledgeType.Refactoring);
        AssertClose(_state.CodePerKey, 3.75d);

        // 코드 한계치(500)만큼 얻을 때마다 기술 부채 8
        _state.WriteCode();
        AssertAmount(ResourceType.TechnicalDebt, 3.75d / 500d * 8d);
    }

    [Test]
    public void ProductionMultiplier_StacksRebootUpgrades()
    {
        _state.AddRebootUpgrade(RebootUpgradeType.ListAll);
        AssertClose(_state.ProductionMultiplier, 5d);

        _state.AddRebootUpgrade(RebootUpgradeType.Unzip);
        AssertClose(_state.ProductionMultiplier, 40d);
    }

    [Test]
    public void Planning_DrainsMoneyOnlyUntilLimit()
    {
        _state.Add(ResourceType.Money, 1000d);
        AddLevels(UpgradeType.Planning, 3);

        // 3레벨이면 시간당 54이므로 10분에 9
        TickSeconds(600);
        AssertAmount(ResourceType.PlanningPower, 9d);
        AssertAmount(ResourceType.Money, 982d);

        // 한계치 20을 채운 뒤에는 돈이 더 줄지 않음(총 40)
        TickSeconds(6000);
        AssertAmount(ResourceType.PlanningPower, 20d);
        AssertAmount(ResourceType.Money, 960d);
    }

    [Test]
    public void Outsourcing_ProducesAssetsPerHour()
    {
        _state.Add(ResourceType.Money, 1000d);
        AddLevels(UpgradeType.Outsourcing, 1);

        TickSeconds(3600);
        AssertAmount(ResourceType.Asset, 3.6d);
    }

    [Test]
    public void ResearchLab_StopsWithoutMoney()
    {
        AddLevels(UpgradeType.ResearchLab, 1);
        _state.Tick(10d);
        AssertAmount(ResourceType.Research, 0d);

        // 연구 1에 돈 100,000
        _state.Add(ResourceType.Money, 100000d);
        TickSeconds(1000);
        AssertAmount(ResourceType.Research, 1d);
        AssertAmount(ResourceType.Money, 0d);
    }

    [Test]
    public void OpenSource_UsesKnowledgeMultiplier()
    {
        _state.AddKnowledge(KnowledgeType.CodingSkill);
        AddLevels(UpgradeType.OpenSource, 1);

        _state.Tick(10d);
        AssertAmount(ResourceType.Code, 10d);
    }

    [Test]
    public void CodeReview_DrainsCodeOnlyWhileDebtRemains()
    {
        _state.Add(ResourceType.TechnicalDebt, 0.005d);
        _state.Add(ResourceType.Code, 100d);
        AddLevels(UpgradeType.CodeReview, 1);

        // 부채 0.005를 갚는 5초 동안만 코드가 초당 0.2씩 줄어듦
        TickSeconds(100);
        AssertAmount(ResourceType.TechnicalDebt, 0d);
        AssertAmount(ResourceType.Code, 99d);
    }

    [Test]
    public void MerchandiseStore_StopsWithoutAssets()
    {
        _state.Add(ResourceType.Fans, 10000d);
        AddLevels(UpgradeType.MerchandiseStore, 1);
        _state.Tick(1d);
        AssertAmount(ResourceType.Money, 0d);

        // 초당 √10,000 × 0.02
        _state.Add(ResourceType.Asset, 1d);
        _state.Tick(1d);
        AssertAmount(ResourceType.Money, 2d);
    }

    [Test]
    public void EngineLicense_EarnsMoneyAndAddsDebt()
    {
        _state.Add(ResourceType.Engine, 2d);
        AddLevels(UpgradeType.EngineLicense, 1);

        _state.Tick(1d);
        AssertAmount(ResourceType.Money, 40d);
        AssertAmount(ResourceType.TechnicalDebt, 0.0005d);
    }

    [Test]
    public void TrailerProduction_NeedsMarketingPower()
    {
        _state.Add(ResourceType.Money, 1000d);
        AddLevels(UpgradeType.TrailerProduction, 1);

        // 홍보력이 0이면 만들지도 않고 돈도 쓰지 않음
        _state.Tick(1d);
        AssertAmount(ResourceType.Wishlist, 0d);
        AssertAmount(ResourceType.Money, 1000d);

        // 홍보력 50이면 시간당 36
        _state.Add(ResourceType.MarketingPower, 50d);
        _state.Tick(1d);
        AssertAmount(ResourceType.Wishlist, 36d / 3600d);
    }

    [Test]
    public void Flow_FillsWhileTypingAndDecaysAfterThreeSeconds()
    {
        _state.AddKnowledge(KnowledgeType.DeepWork);
        for (int i = 0; i < 150; i++)
        {
            _state.RecordKeystroke();
        }

        AssertClose(_state.Flow, 100d);
        AssertClose(_state.FlowMultiplier, 1.2d);

        // 3초까지는 그대로이고 그 뒤로 초당 5씩 줄어듦
        _state.Tick(3d);
        AssertClose(_state.Flow, 100d);
        _state.Tick(2d);
        AssertClose(_state.Flow, 90d);
    }

    [Test]
    public void PrivateStudio_RaisesFlowMultiplier()
    {
        _state.AddKnowledge(KnowledgeType.DeepWork);
        AddLevels(UpgradeType.PrivateStudio, 1);
        for (int i = 0; i < 100; i++)
        {
            _state.RecordKeystroke();
        }

        AssertClose(_state.FlowMultiplier, 1.25d);
    }

    [Test]
    public void EspressoMachine_FillsCaffeineUntilLimit()
    {
        _state.Add(ResourceType.Money, 1000d);
        AddLevels(UpgradeType.EspressoMachine, 1);
        TickSeconds(1000);
        AssertAmount(ResourceType.Caffeine, 50d);
        AssertAmount(ResourceType.Money, 985d);

        // 최대 100을 채운 뒤에는 돈이 더 줄지 않음(총 30)
        TickSeconds(5000);
        AssertAmount(ResourceType.Caffeine, 100d);
        AssertAmount(ResourceType.Money, 970d);
    }

    [Test]
    public void EspressoMachine_StopsWithoutMoney()
    {
        AddLevels(UpgradeType.EspressoMachine, 1);
        TickSeconds(100);
        AssertAmount(ResourceType.Caffeine, 0d);
    }

    [Test]
    public void Caffeine_BoostsCodeUntilUsedUp()
    {
        AssertClose(_state.CodePerKey, 1d);

        // 키 1번에 0.1씩 줄고, 다 쓰면 원래 속도로 돌아감
        _state.Add(ResourceType.Caffeine, 0.1d);
        AssertClose(_state.WriteCode(), 1.5d);
        AssertAmount(ResourceType.Caffeine, 0d);
        AssertClose(_state.WriteCode(), 1d);
    }

    [TestCase(ResourceType.Code, UpgradeType.Hdd, 11, 1024000d)]
    [TestCase(ResourceType.PlayData, UpgradeType.DataWarehouse, 2, 400d)]
    [TestCase(ResourceType.Reputation, UpgradeType.FanForum, 1, 150d)]
    public void GetLimit_GrowsWithUpgradeLevel(ResourceType resource, UpgradeType upgrade, int level, double expected)
    {
        AddLevels(upgrade, level);
        AssertClose(_state.GetLimit(resource), expected);
    }

    [Test]
    public void LimitReached_FiresOnceAndIgnoresDebt()
    {
        int warnings = 0;
        _state.LimitReached += _ => warnings++;

        // 기술 부채는 최대 50에서 멈추지만 경고하지 않음
        _state.Add(ResourceType.TechnicalDebt, 60d);
        AssertAmount(ResourceType.TechnicalDebt, 50d);
        Assert.That(warnings, Is.EqualTo(0));

        // 한계에 닿은 채 더 얻어도 경고는 한 번
        _state.Add(ResourceType.Module, 30d);
        _state.Add(ResourceType.Module, 30d);
        Assert.That(warnings, Is.EqualTo(1));
    }

    [Test]
    public void PaneCapacity_GrowsFromOneToSix()
    {
        Assert.That(_state.PaneCapacity, Is.EqualTo(1));
        _state.AddKnowledge(KnowledgeType.Terminal);
        Assert.That(_state.PaneCapacity, Is.EqualTo(2));
        AddLevels(UpgradeType.Ram, 4);
        Assert.That(_state.PaneCapacity, Is.EqualTo(6));
    }

    // 업그레이드 레벨을 여러 번 올린다
    private void AddLevels(UpgradeType type, int count)
    {
        for (int i = 0; i < count; i++)
        {
            _state.AddUpgradeLevel(type);
        }
    }

    // 1초 단위로 시간을 흐르게 한다
    private void TickSeconds(int seconds)
    {
        for (int i = 0; i < seconds; i++)
        {
            _state.Tick(1d);
        }
    }

    // 재화의 현재 양이 소수 오차 안에서 같은지 확인한다
    private void AssertAmount(ResourceType type, double expected)
    {
        AssertClose(_state.GetAmount(type), expected);
    }

    // 두 값이 소수 오차 안에서 같은지 확인한다
    private static void AssertClose(double actual, double expected)
    {
        Assert.That(actual, Is.EqualTo(expected).Within(Tolerance));
    }
}
