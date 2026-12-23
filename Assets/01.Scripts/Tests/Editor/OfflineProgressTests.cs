using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 게임을 꺼 둔 시간만큼 한계치까지 쌓이고 빌드가 끝나는지 확인하는 테스트
public class OfflineProgressTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const double Tolerance = 1e-6;
    private const double SecondsPerHour = 3600d;
    private const double SecondsPerDay = 86400d;

    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath), new System.Random(1));
    }

    [Test]
    public void Apply_FillsUpToLimitAndStopsPenalty()
    {
        // GDD: 외주 1레벨은 초당 에셋 0.001, 외주비 초당 돈 0.01(에셋이 늘어나는 동안만), 에셋 기본 한계 5
        _state.AddUpgradeLevel(UpgradeType.Outsourcing);
        _state.Add(ResourceType.Money, 100d);

        OfflineReport report = OfflineProgress.Apply(_state, 10d * SecondsPerHour);

        // 5개가 차는 5,000초 동안만 외주비 50을 냄
        AssertClose(_state.GetAmount(ResourceType.Asset), 5d);
        AssertClose(_state.GetAmount(ResourceType.Money), 50d);
        AssertClose(GetChange(report, ResourceType.Asset), 5d);
        AssertClose(GetChange(report, ResourceType.Money), -50d);
        AssertClose(report.Seconds, 10d * SecondsPerHour);
    }

    [Test]
    public void Apply_HasNoTimeLimit()
    {
        // 기획 1레벨은 초당 기획력 +0.005이고 기획력만큼 아이디어가 생김: 30일 뒤에도 둘 다 한계치에 닿아 있음
        _state.AddUpgradeLevel(UpgradeType.Planning);

        OfflineReport report = OfflineProgress.Apply(_state, 30d * SecondsPerDay);

        AssertClose(report.Seconds, 30d * SecondsPerDay);
        AssertClose(_state.GetAmount(ResourceType.PlanningPower), _state.GetLimit(ResourceType.PlanningPower));
        AssertClose(_state.GetAmount(ResourceType.Idea), _state.GetLimit(ResourceType.Idea));
    }

    [Test]
    public void Apply_CompletesBuild()
    {
        // GDD: 인디는 코드 300, 10분, 패키지 10개
        _state.Add(ResourceType.Code, 300d);
        GameScaleBalance indie = _state.Balance.Scales.First(item => item.Scale == GameScale.Indie);
        Assert.That(BuildJob.TryStart(_state, new BuildPlan(_state, indie, default), out _), Is.True);

        OfflineReport report = OfflineProgress.Apply(_state, SecondsPerHour);

        Assert.That(_state.Builds, Is.Empty);
        Assert.That(report.CompletedBuilds, Is.EqualTo(1));
        AssertClose(_state.GetAmount(ResourceType.Package), 10d);
        AssertClose(GetChange(report, ResourceType.Package), 10d);
    }

    [Test]
    public void Apply_KeepsUnfinishedBuild()
    {
        _state.Add(ResourceType.Code, 300d);
        GameScaleBalance indie = _state.Balance.Scales.First(item => item.Scale == GameScale.Indie);
        BuildJob.TryStart(_state, new BuildPlan(_state, indie, default), out BuildJob job);

        // 10분 중 4분만 지나면 이어서 진행
        OfflineReport report = OfflineProgress.Apply(_state, 240d);

        Assert.That(_state.Builds, Has.Count.EqualTo(1));
        AssertClose(job.ElapsedSeconds, 240d);
        Assert.That(report.CompletedBuilds, Is.EqualTo(0));
        Assert.That(report.Changes, Is.Empty);
    }

    [Test]
    public void Apply_NothingWhenNoTimePassed()
    {
        // 시계가 거꾸로 가 있으면 진행하지 않음
        _state.AddUpgradeLevel(UpgradeType.Outsourcing);
        _state.Add(ResourceType.Money, 100d);

        OfflineReport report = OfflineProgress.Apply(_state, -SecondsPerHour);

        Assert.That(report.Seconds, Is.EqualTo(0d));
        Assert.That(report.Changes, Is.Empty);
        AssertClose(_state.GetAmount(ResourceType.Asset), 0d);
    }

    [Test]
    public void Apply_LongTimeFinishesQuickly()
    {
        // 1년을 꺼 두어도 불러오기가 오래 멈추지 않음
        _state.AddUpgradeLevel(UpgradeType.Outsourcing);
        _state.AddUpgradeLevel(UpgradeType.Planning);
        Stopwatch watch = Stopwatch.StartNew();

        OfflineProgress.Apply(_state, 365d * SecondsPerDay);

        Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(3d));
    }

    private static double GetChange(OfflineReport report, ResourceType type)
    {
        return report.Changes.Where(change => change.Type == type).Sum(change => change.Amount);
    }

    private static void AssertClose(double actual, double expected)
    {
        Assert.That(actual, Is.EqualTo(expected).Within(Tolerance));
    }
}
