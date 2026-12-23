using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

// code 프로그램의 타이핑이 게임 상태와 상태 줄에 반영되는지 확인하는 테스트
public class CodeProgramTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // README를 읽어 열린 ./code를 실행한 상태로 시작
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        VirtualFileSystem fileSystem = new();
        _session = new TerminalSession(new CommandShell(_state), fileSystem);
        _session.Submit("cat README.txt");
        new ProgramInstaller(_state, fileSystem).Update();
        _session.Submit("./code");
    }

    [Test]
    public void Start_ShowsCurrentCode()
    {
        Assert.That(_session.IsProgramRunning, Is.True);
        Assert.That(_session.StatusText, Is.EqualTo("코드 0 / 500"));
    }

    [Test]
    public void HandleKey_GainsCodeAndUpdatesStatus()
    {
        _session.HandleKey(Key.A);
        _session.HandleKey(Key.B);

        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(2d));
        Assert.That(_state.TotalCode, Is.EqualTo(2d));
        Assert.That(_session.StatusText, Is.EqualTo("코드 2 / 500"));
    }

    [Test]
    public void Tick_ReflectsCodeChangedElsewhere()
    {
        // 다른 pane이나 업그레이드로 코드와 한계치가 바뀐 상황
        _state.Add(ResourceType.Code, 1234d);
        Assert.That(_state.GetAmount(ResourceType.Code), Is.EqualTo(500d));
        _state.AddUpgradeLevel(UpgradeType.Hdd);
        _state.Add(ResourceType.Code, 499.9d);
        _session.Tick(0.1f);

        // 소수점은 버리고 천 단위로 끊어 표시
        Assert.That(_session.StatusText, Is.EqualTo("코드 999 / 1.00k"));
    }

    [Test]
    public void Status_ChangesOnlyWithCode()
    {
        // 시간이 흐르지 않아도 코드가 바뀌면 바로 갱신
        _state.Add(ResourceType.Code, 7d);
        Assert.That(_session.StatusText, Is.EqualTo("코드 7 / 500"));

        // 다른 재화가 바뀌거나 보이는 값이 같으면 다시 그리지 않음
        int changes = 0;
        _session.StatusChanged += () => changes++;
        _state.Add(ResourceType.Money, 5d);
        _state.Add(ResourceType.Code, 0.4d);
        Assert.That(changes, Is.EqualTo(0));
    }

    [Test]
    public void Restart_KeepsCode()
    {
        _session.HandleKey(Key.A);
        _session.InterruptProgram();
        _session.Submit("./code");

        Assert.That(_session.StatusText, Is.EqualTo("코드 1 / 500"));
    }
}
