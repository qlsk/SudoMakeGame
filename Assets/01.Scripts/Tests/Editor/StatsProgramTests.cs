using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

// stats 화면이 해금된 항목과 현재 값을 맞게 보여 주는지 확인하는 테스트
public class StatsProgramTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // README를 읽고 코드를 하나 얻은 상태에서 시작
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        VirtualFileSystem fileSystem = new();
        _session = new TerminalSession(new CommandShell(_state), fileSystem);
        _session.Submit("cat docs/README.txt");
        _state.WriteCode();
        new ProgramInstaller(_state, fileSystem).Update();
    }

    [Test]
    public void Start_ShowsOnlyUnlockedItems()
    {
        string screen = OpenStats();
        Assert.That(screen, Does.Contain("누적 코드 1").And.Not.Contain("포맷"));
        Assert.That(screen, Does.Contain("1 / 500"));
        Assert.That(screen, Does.Contain("1.00 / 1.50"));

        // 아직 얻을 수 없는 항목은 이름도 보이지 않음
        Assert.That(screen, Does.Not.Contain("돈"));
        Assert.That(screen, Does.Not.Contain("팬"));
        Assert.That(screen, Does.Not.Contain("장비"));
    }

    [Test]
    public void Tick_RefreshesValues()
    {
        OpenStats();
        _state.Add(ResourceType.Code, 499d);
        _session.Tick(0.2f);

        string screen = GetScreen();
        Assert.That(screen, Does.Contain("500 / 500"));
        Assert.That(screen, Does.Contain("[################]"));
        Assert.That(screen, Does.Contain("MAX"));
    }

    [Test]
    public void Rate_ShowsPerSecondOrPerHour()
    {
        // 코딩 연습 5레벨: 코딩력은 시간당 18, 코드는 초당 0.5 감소
        _state.Add(ResourceType.Code, 100d);
        for (int i = 0; i < 5; i++)
        {
            _state.AddUpgradeLevel(UpgradeType.CodingPractice);
        }

        string screen = OpenStats();
        Assert.That(screen, Does.Contain("<color=#3FB950>+18.0/시간"));
        Assert.That(screen, Does.Contain("<color=#F85149>-0.5/초"));
    }

    [Test]
    public void Debt_UsesReversedColors()
    {
        _state.AddKnowledge(KnowledgeType.Refactoring);
        _state.Add(ResourceType.TechnicalDebt, 10d);
        _state.AddUpgradeLevel(UpgradeType.CodeReview);
        Assert.That(OpenStats(), Does.Contain("<color=#3FB950>-3.6/시간"));
    }

    [Test]
    public void NarrowPane_FitsWithoutFrame()
    {
        _session.Columns = 34;
        string screen = OpenStats();
        Assert.That(screen, Does.Contain("코드"));
        Assert.That(screen, Does.Not.Contain("|"));
        Assert.That(screen, Does.Not.Contain("["));
    }

    [Test]
    public void GetRate_IsZeroWhenBlocked()
    {
        // 코드가 0이면 더 줄지 않고, 상태를 읽기만 하므로 값도 바뀌지 않음
        GameState state = new(_state.Balance);
        state.AddUpgradeLevel(UpgradeType.CodingPractice);
        Assert.That(state.GetRate(ResourceType.Code), Is.EqualTo(0d));
        Assert.That(state.GetRate(ResourceType.CodingPower), Is.EqualTo(0.001d).Within(1e-9));
        Assert.That(state.GetAmount(ResourceType.CodingPower), Is.EqualTo(1d));
    }

    // stats를 실행하고 화면을 돌려준다
    private string OpenStats()
    {
        _session.Submit("./bin/stats");
        return GetScreen();
    }

    // 칸 위치 태그를 뺀 화면 전체를 돌려준다
    private string GetScreen()
    {
        return Regex.Replace(string.Join("\n", _session.ScreenLines), "<pos=[^>]*>", " ");
    }
}
