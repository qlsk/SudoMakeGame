using NUnit.Framework;
using UnityEditor;

// 엔딩에 보여 줄 총 타이핑, 빌드 수, 배포 수가 저장을 거쳐도 이어지는지 확인하는 테스트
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
        Assert.That(_state.ReleaseCount, Is.EqualTo(1));
    }

    [Test]
    public void Stats_SurviveSave()
    {
        _state.WriteCode();
        _state.RecordBuild();
        _state.RecordBuild();
        _state.RecordBuild();
        _state.RecordRelease();
        _state.RecordRelease();

        // 저장했다가 불러와도 그대로
        GameState loaded = new(_balance);
        loaded.Restore(SaveJson.Deserialize(SaveJson.Serialize(_state.Capture())));
        Assert.That(loaded.TotalKeystrokes, Is.EqualTo(1));
        Assert.That(loaded.ReleaseCount, Is.EqualTo(2));
        Assert.That(loaded.BuildCount, Is.EqualTo(3));
    }
}
