using NUnit.Framework;
using UnityEditor;

// 엔딩에 보여 줄 총 타이핑, 배포 수가 포맷과 저장을 거쳐도 쌓이는지 확인하는 테스트
public class PlayStatsTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private BalanceData _balance;
    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        _balance = AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath);
        _state = new GameState(_balance);
    }

    [Test]
    public void Stats_CountCodingDebuggingAndReleases()
    {
        // code 타이핑과 debug 타이핑을 모두 셈
        _state.WriteCode();
        _state.WriteCode();
        _state.RecordKeystroke();
        _state.RecordRelease();
        Assert.That(_state.TotalKeystrokes, Is.EqualTo(3));
        Assert.That(_state.TotalReleases, Is.EqualTo(1));
    }

    [Test]
    public void Stats_SurviveFormatAndSave()
    {
        // 포맷하면 이번 단계의 배포 횟수만 지워지고 통계는 남음
        _state.WriteCode();
        _state.RecordRelease();
        _state.Format();
        _state.RecordRelease();
        Assert.That(_state.ReleaseCount, Is.EqualTo(1));
        Assert.That(_state.TotalReleases, Is.EqualTo(2));

        // 저장했다가 불러와도 그대로
        GameState loaded = new(_balance);
        loaded.Restore(SaveJson.Deserialize(SaveJson.Serialize(_state.Capture())));
        Assert.That(loaded.TotalKeystrokes, Is.EqualTo(1));
        Assert.That(loaded.TotalReleases, Is.EqualTo(2));
        Assert.That(loaded.FormatCount, Is.EqualTo(1));
    }
}
