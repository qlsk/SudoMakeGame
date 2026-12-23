using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

// 배포 계산이 GDD와 맞는지, release 프로그램이 미리보기를 보이고 Enter로 배포하는지 확인하는 테스트
public class ReleaseTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const double Tolerance = 1e-6;

    private GameState _state;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // 빌드를 한 번 끝내 release가 열린 상태에서 시작
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _state.RecordBuild();
        VirtualFileSystem fileSystem = new();
        _session = new TerminalSession(new CommandShell(_state), fileSystem);
        new ProgramInstaller(_state, fileSystem).Update();
    }

    [Test]
    public void Release_ShowsPreview_ThenSellsAllPackagesOnEnter()
    {
        // 실행만 하면 배포하지 않고 받을 값을 미리 보여 줌
        _state.Add(ResourceType.Package, 13d);
        _session.Submit("./bin/release");
        Assert.That(_session.IsProgramRunning, Is.True);
        AssertAmount(ResourceType.Package, 13d);
        Assert.That(GetScreen(), Does.Contain("13개").And.Contain("+195").And.Contain("+52"));

        // Enter로 배포하고 결과 표를 남긴 채 화면에 머묾
        _session.HandleKey(Key.Enter);
        AssertAmount(ResourceType.Package, 0d);
        AssertAmount(ResourceType.Money, 195d);
        AssertAmount(ResourceType.Fans, 52d);
        Assert.That(_state.ReleaseCount, Is.EqualTo(1));
        Assert.That(_session.IsProgramRunning, Is.True);
        Assert.That(GetScreen(), Does.Contain("배포 완료").And.Contain("판매량"));

        // 위시리스트가 해금되기 전에는 보이지 않음
        Assert.That(GetScreen(), Does.Not.Contain("위시리스트"));
    }

    [Test]
    public void Preview_FollowsNewPackages()
    {
        _session.Submit("./bin/release");
        Assert.That(GetScreen(), Does.Contain("0개"));

        // 다른 pane의 빌드가 끝나 패키지가 생기면 다음 갱신에 반영
        _state.Add(ResourceType.Package, 2d);
        _session.Tick(0.2f);
        Assert.That(GetScreen(), Does.Contain("2개").And.Contain("+30"));
    }

    [Test]
    public void Release_WithoutPackage_DoesNothing()
    {
        _state.AddPendingReputation(3d);
        _session.Submit("./bin/release");
        _session.HandleKey(Key.Enter);

        Assert.That(_state.ReleaseCount, Is.EqualTo(0));
        AssertClose(_state.PendingReputation, 3d);
        Assert.That(GetScreen(), Does.Contain("배포할 패키지가 없습니다"));

        // 다른 키로는 배포하지 않음
        _state.Add(ResourceType.Package, 1d);
        _session.HandleKey(Key.A);
        Assert.That(_state.ReleaseCount, Is.EqualTo(0));
    }

    [Test]
    public void Revenue_UsesFansBeforeRelease()
    {
        // 팬 400이면 판매액 2배
        _state.Add(ResourceType.Fans, 400d);
        AssertClose(Release(10).Revenue, 300d);

        // 다음 배포는 늘어난 팬 440으로 계산
        AssertClose(Release(10).Revenue, 150d * (1d + Math.Sqrt(440d) / 20d));
    }

    [Test]
    public void Fans_UseReputationBeforeRelease()
    {
        // 평판 50이면 팬 1.5배, 대기 평판 10은 다음 배포부터 반영
        _state.Add(ResourceType.Reputation, 50d);
        _state.AddPendingReputation(10d);
        ReleaseResult result = Release(10);
        AssertClose(result.Fans, 60d);
        AssertClose(result.PreviousReputation, 50d);
        AssertClose(result.CurrentReputation, 60d);
        AssertClose(_state.PendingReputation, 0d);
        AssertClose(Release(10).Fans, 64d);
    }

    [Test]
    public void Multipliers_UseKnowledgeAndUpgrades()
    {
        _state.AddKnowledge(KnowledgeType.Network);
        _state.AddKnowledge(KnowledgeType.CommunityManagement);
        _state.AddUpgradeLevel(UpgradeType.Patent);
        _state.AddUpgradeLevel(UpgradeType.AbTest);
        _state.Add(ResourceType.MarketingPower, 10d);
        double marketing = _state.MarketingMultiplier;
        Assert.That(marketing, Is.GreaterThan(1d));

        // 데이터가 없으면 A/B 테스트 효과가 빠짐
        ReleaseResult result = Release(10);
        AssertClose(result.Revenue, 150d * marketing * 1.3d * 1.1d);
        AssertClose(result.Fans, 40d * marketing * 1.2d);

        double fans = _state.GetAmount(ResourceType.Fans);
        _state.Add(ResourceType.PlayData, 1d);
        AssertClose(Release(10).Revenue, 150d * marketing * 1.3d * 1.1d * 1.1d * (1d + Math.Sqrt(fans) / 20d));
    }

    [Test]
    public void Wishlists_PairWithPackages_AndKeepRest()
    {
        // 패키지 10개에 10개만 쓰고 2.5개는 남음
        _state.AddKnowledge(KnowledgeType.StoreListing);
        _state.Add(ResourceType.Wishlist, 12.5d);
        ReleaseResult result = Release(10);
        Assert.That(result.Wishlists, Is.EqualTo(10));
        AssertClose(result.Revenue, 300d);
        AssertClose(result.Fans, 80d);
        AssertAmount(ResourceType.Wishlist, 2.5d);

        // 위시리스트가 모자라면 가진 정수만큼만 씀
        _state.Add(ResourceType.Package, 10d);
        _session.Submit("./bin/release");
        _session.HandleKey(Key.Enter);
        AssertAmount(ResourceType.Wishlist, 0.5d);
        Assert.That(GetScreen(), Does.Contain("2개 사용"));
    }

    [Test]
    public void SaleEvent_RaisesRevenue_AndLowersReputationOnlyWithWishlist()
    {
        _state.AddUpgradeLevel(UpgradeType.SaleEvent);
        _state.Add(ResourceType.Reputation, 5d);
        AssertClose(Release(1).CurrentReputation, 5d);

        // 위시리스트 1개는 패키지 1개 수익의 1.5배
        double fanFactor = 1d + Math.Sqrt(_state.GetAmount(ResourceType.Fans)) / 20d;
        _state.Add(ResourceType.Wishlist, 1d);
        ReleaseResult result = Release(1);
        AssertClose(result.Revenue, 15d * fanFactor * 2.5d);
        AssertClose(result.CurrentReputation, 4d);
    }

    [Test]
    public void NegativePendingReputation_StopsAtZero()
    {
        _state.Add(ResourceType.Reputation, 2d);
        _state.AddPendingReputation(-5d);
        AssertClose(Release(1).CurrentReputation, 0d);
        AssertClose(_state.PendingReputation, 0d);
    }

    // 패키지를 채우고 배포한 결과를 돌려준다
    private ReleaseResult Release(int packages)
    {
        _state.Add(ResourceType.Package, packages);
        Assert.That(ReleaseResult.TryRelease(_state, out ReleaseResult result), Is.True);
        return result;
    }

    private string GetScreen()
    {
        return string.Join("\n", _session.ScreenLines);
    }

    private void AssertAmount(ResourceType type, double expected)
    {
        AssertClose(_state.GetAmount(type), expected);
    }

    private static void AssertClose(double actual, double expected)
    {
        Assert.That(actual, Is.EqualTo(expected).Within(Tolerance));
    }
}
