using NUnit.Framework;
using UnityEditor;

// 포맷 조건, 권한 조각, 초기화 범위가 GDD와 맞는지 확인하는 테스트
public class FormatTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const double Tolerance = 1e-6;

    private GameState _state;
    private FormatRules _rules;

    [SetUp]
    public void SetUp()
    {
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _rules = new FormatRules(_state);
    }

    [Test]
    public void Format_NeedsMoreFansEachTime()
    {
        _state.Add(ResourceType.Fans, 399d);
        AssertClose(_rules.MissingFans, 1d);
        Assert.That(_rules.TryFormat(out _), Is.False);
        Assert.That(_state.FormatCount, Is.EqualTo(0));

        // 네 번째부터는 세 번째와 조건이 같음
        foreach (double fans in new[] { 400d, 50000d, 20000000d, 20000000d })
        {
            AssertClose(_rules.RequiredFans, fans);
            _state.Add(ResourceType.Fans, _rules.MissingFans);
            Assert.That(_rules.TryFormat(out int fragments), Is.True);
            Assert.That(fragments, Is.EqualTo(3));
        }

        AssertClose(_state.GetAmount(ResourceType.PermissionFragment), 12d);
    }

    [TestCase(400d, 3)]
    [TestCase(1199d, 3)]
    [TestCase(1200d, 4)]
    [TestCase(3600d, 5)]
    [TestCase(97200d, 8)]
    public void Fragments_GrowWithFans(double fans, int expected)
    {
        _state.Add(ResourceType.Fans, fans);
        Assert.That(_rules.GetFragments(), Is.EqualTo(expected));
    }

    [Test]
    public void Format_ResetsEverythingButKnowledgeAndFragments()
    {
        // 재화, 업그레이드, 버그, 빌드, Agent, 버프를 모두 채운 상태
        _state.MarkReadmeRead();
        _state.AddKnowledge(KnowledgeType.Refactoring);
        _state.AddKnowledge(KnowledgeType.DeepWork);
        _state.AddFormatUpgrade(FormatUpgradeType.ListAll);
        _state.AddUpgradeLevel(UpgradeType.Hdd);
        foreach (ResourceAmount cost in _state.Agents.GetCosts())
        {
            _state.Add(cost.Type, cost.Amount);
        }

        Assert.That(_state.Agents.TryBuy(), Is.True);
        foreach (ResourceBalance resource in _state.Balance.Resources)
        {
            _state.Add(resource.Type, 500d);
        }

        _state.WriteCode();
        _state.AddPendingReputation(3d);
        _state.RecordBuild();
        _state.RecordRelease();
        _state.Agents.TryAssign(AgentTask.Build, 1);
        _state.Tick(0.5d);
        BuildJob.TryStart(_state, new BuildPlan(_state, _state.Balance.Scales[0], default), out BuildJob job);
        _state.Bugs.Create(false);
        _state.Bugs.Remove(_state.Bugs.Create(false), BugState.Wontfix);
        Assert.That(_state.Builds.Count, Is.EqualTo(2));
        double fragments = _state.GetAmount(ResourceType.PermissionFragment);

        Assert.That(_rules.TryFormat(out int gained), Is.True);
        foreach (ResourceBalance resource in _state.Balance.Resources)
        {
            bool isFragment = resource.Type == ResourceType.PermissionFragment;
            AssertClose(_state.GetAmount(resource.Type), isFragment ? fragments + gained : resource.StartAmount);
        }

        // 지난 기록과 진행 중이던 일은 사라짐
        AssertClose(_state.TotalCode, 0d);
        AssertClose(_state.Flow, 0d);
        AssertClose(_state.PendingReputation, 0d);
        AssertClose(_state.WontfixFanMultiplier, 1d);
        Assert.That(_state.BuildCount + _state.ReleaseCount, Is.EqualTo(0));
        Assert.That(_state.GetUpgradeLevel(UpgradeType.Hdd), Is.EqualTo(0));
        Assert.That(_state.Agents.Count + _state.Agents.AssignedCount, Is.EqualTo(0));
        Assert.That(_state.AgentWork.CurrentBuild, Is.Null);
        Assert.That(_state.Builds, Is.Empty);
        Assert.That(_state.Bugs.Items, Is.Empty);

        // 초기화된 빌드를 뒤늦게 중단해도 재료를 돌려받지 않음
        job.Cancel();
        AssertClose(_state.GetAmount(ResourceType.Code), 0d);

        // 지식과 포맷 업그레이드, README를 읽은 기록은 남음
        Assert.That(_state.HasReadReadme, Is.True);
        Assert.That(_state.HasKnowledge(KnowledgeType.Refactoring), Is.True);
        Assert.That(_state.HasFormatUpgrade(FormatUpgradeType.ListAll), Is.True);
        Assert.That(_state.FormatCount, Is.EqualTo(1));
    }

    [Test]
    public void Shop_OpensOneUpgradePerFormat()
    {
        // 권한 조각이 많아도 포맷한 횟수만큼만 순서대로 살 수 있음
        FormatShop shop = new(_state);
        _state.Add(ResourceType.PermissionFragment, 6d);
        Assert.That(shop.TryBuyNext(), Is.False);
        Assert.That(shop.GetMissingFormats(_state.Balance.FormatUpgrades[2]), Is.EqualTo(3));

        _state.Format();
        Assert.That(shop.TryBuyNext(), Is.True);
        Assert.That(_state.HasFormatUpgrade(FormatUpgradeType.ListAll), Is.True);
        AssertClose(_state.ProductionMultiplier, 5d);
        AssertClose(_state.GetAmount(ResourceType.PermissionFragment), 4d);
        Assert.That(shop.TryBuyNext(), Is.False);

        _state.Format();
        Assert.That(shop.TryBuyNext(), Is.True);
        AssertClose(_state.ProductionMultiplier, 40d);

        // 세 번째는 3개가 필요하므로 2개로는 살 수 없음
        _state.Format();
        Assert.That(shop.TryBuyNext(), Is.False);
        _state.Add(ResourceType.PermissionFragment, 1d);
        Assert.That(shop.TryBuyNext(), Is.True);
        AssertClose(_state.HallucinationChance, 0.05d);
        Assert.That(shop.Next, Is.Null);
        Assert.That(shop.TryBuyNext(), Is.False);
    }

    private static void AssertClose(double actual, double expected)
    {
        Assert.That(actual, Is.EqualTo(expected).Within(Tolerance));
    }
}
