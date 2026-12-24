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
        Assert.That(GetScreen(), Does.Contain("배포 완료").And.Contain("판매량").And.Not.Contain("+195"));

        // 결과는 0에서 0.6초 동안 올라감
        _session.Tick(0.3f);
        Assert.That(GetScreen(), Does.Contain("+97<").And.Contain("+26<"));
        _session.Tick(0.3f);
        Assert.That(GetScreen(), Does.Contain("13개").And.Contain("+195<").And.Contain("+52<"));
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

    // 레벨마다 10%씩 남고 소수는 버림
    [TestCase(1, 9, 0)]
    [TestCase(1, 19, 1)]
    [TestCase(3, 10, 3)]
    [TestCase(5, 101, 50)]
    public void MultiPlatform_KeepsPackages(int level, int packages, int kept)
    {
        // 보상은 배포한 패키지 전부로 받음
        _state.RaiseSkill(SkillType.MultiPlatform, level);
        ReleaseResult result = Release(packages);
        Assert.That(result.KeptPackages, Is.EqualTo(kept));
        AssertAmount(ResourceType.Package, kept);
        AssertClose(result.Fans, packages * 4d);
        Assert.That(_state.IsReleaseLocked, Is.EqualTo(kept > 0));
    }

    [Test]
    public void KeptPackages_WaitForNextBuild()
    {
        _state.RaiseSkill(SkillType.MultiPlatform, 5);
        _state.Add(ResourceType.Package, 100d);
        _session.Submit("./bin/release");
        Assert.That(GetScreen(), Does.Contain("남는 패키지").And.Contain("지금 배포하면"));
        _session.HandleKey(Key.Enter);
        AssertAmount(ResourceType.Package, 50d);
        AssertAmount(ResourceType.Fans, 400d);
        Assert.That(GetScreen(), Does.Contain("남은 패키지").And.Contain("다음 빌드 뒤에 배포할 수 있습니다."));

        // 바로 다시 누르면 아무것도 바뀌지 않고 지난 결과도 남음
        _session.HandleKey(Key.Enter);
        AssertAmount(ResourceType.Package, 50d);
        AssertAmount(ResourceType.Fans, 400d);
        Assert.That(_state.ReleaseCount, Is.EqualTo(1));
        Assert.That(GetScreen(), Does.Contain("배포 완료"));

        // 빌드가 끝나면 새 패키지와 함께 배포
        _state.Add(ResourceType.Code, 30d);
        GameScaleBalance mini = _state.Balance.Scales[0];
        Assert.That(BuildJob.TryStart(_state, mini, out BuildJob job), Is.True);
        Assert.That(_state.IsReleaseLocked, Is.True);
        job.Advance(job.Seconds);
        _session.HandleKey(Key.Enter);
        AssertAmount(ResourceType.Fans, 604d);
        AssertAmount(ResourceType.Package, 25d);
    }

    [Test]
    public void LiveStream_GivesFansPerKeyForThirtySeconds()
    {
        // 5레벨은 키 1번에 배포로 얻은 팬의 1%
        _state.RaiseSkill(SkillType.LiveStream, 5);
        _state.RecordKeystroke();
        AssertAmount(ResourceType.Fans, 0d);
        Release(10);
        _state.WriteCode();
        _state.RecordKeystroke();
        AssertAmount(ResourceType.Fans, 40.8d);

        // 다시 배포하면 새 배포를 기준으로 30초를 다시 셈
        _state.Tick(29d);
        Release(20);
        AssertClose(_state.LiveStream.GainedFans, 0d);
        _state.Tick(29d);
        _state.RecordKeystroke();
        AssertAmount(ResourceType.Fans, 121.6d);

        // 30초가 지나면 더 받지 않음
        _state.Tick(1d);
        _state.RecordKeystroke();
        AssertAmount(ResourceType.Fans, 121.6d);
    }

    [Test]
    public void LiveStream_NeedsSkill()
    {
        Release(10);
        _state.RecordKeystroke();
        Assert.That(_state.LiveStream.IsLive, Is.False);
        AssertAmount(ResourceType.Fans, 40d);
    }

    [Test]
    public void LiveStream_ShowsRemainingTimeOnlyWhileLive()
    {
        // 배포하는 Enter로는 방송 팬이 늘지 않음
        _state.RaiseSkill(SkillType.LiveStream, 5);
        _state.Add(ResourceType.Package, 100d);
        _session.Submit("./bin/release");
        Assert.That(GetScreen(), Does.Not.Contain("라이브 방송"));
        _session.HandleKey(Key.Enter);
        Assert.That(GetScreen(), Does.Contain("라이브 방송").And.Contain("30초").And.Contain("늘어난 팬"));
        AssertAmount(ResourceType.Fans, 400d);

        // 다른 pane에서 친 키로 얻은 팬이 다음 갱신에 보임
        _state.WriteCode();
        _state.WriteCode();
        _state.Tick(10d);
        _session.Tick(0.2f);
        Assert.That(GetScreen(), Does.Contain("20초").And.Contain("+8<"));
        _state.Tick(20d);
        _session.Tick(0.2f);
        Assert.That(GetScreen(), Does.Not.Contain("라이브 방송").And.Contain("배포 완료"));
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
