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
        Assert.That(_session.StatusText, Is.EqualTo("release  Enter 배포"));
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
        _session.Submit("./bin/release");
        _session.HandleKey(Key.Enter);
        Assert.That(_state.ReleaseCount, Is.EqualTo(0));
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
    public void Skills_RaiseRevenueAndFansSeparately()
    {
        // 스토어 5레벨은 판매액 2배, 마케팅 10레벨은 팬 3배
        _state.RaiseSkill(SkillType.StoreListing, 5);
        ReleaseResult result = Release(10);
        AssertClose(result.Revenue, 300d);
        AssertClose(result.Fans, 40d);
        _state.RaiseSkill(SkillType.Marketing, 10);
        AssertClose(Release(10).Fans, 120d);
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
