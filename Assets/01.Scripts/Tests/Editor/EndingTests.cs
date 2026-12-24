using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

// sudo make game의 암호 입력과 엔딩이 GDD 1장, 6.1대로 동작하는지 확인하는 테스트
public class EndingTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    // 4분할 pane의 열 수
    private const int QuarterPaneColumns = 34;

    private GameState _state;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _state.Secret.Restore("k7xq2mf94b", "pixel42", false);
        _session = new TerminalSession(new CommandShell(_state), new VirtualFileSystem());
    }

    [TestCase("sudo", "usage: sudo make game")]
    [TestCase("sudo ls", "sudo: ls: command not found")]
    [TestCase("sudo make", "make: *** No targets specified and no makefile found.  Stop.")]
    [TestCase("sudo make coffee", "make: *** No rule to make target 'coffee'.  Stop.")]
    [TestCase("sudo make game now", "make: *** No rule to make target 'now'.  Stop.")]
    public void Sudo_OnlyMakesGame(string command, string expected)
    {
        _session.Submit(command);
        Assert.That(_session.IsProgramRunning, Is.False);
        Assert.That(GetOutput(), Is.EqualTo(expected));
    }

    [Test]
    public void Sudo_IsListedInHelpFromStart()
    {
        _session.Submit("help");
        Assert.That(GetOutput(), Does.Contain("sudo make game"));
    }

    [Test]
    public void Sudo_WrongPasswordRetriesThenWaits()
    {
        // 길이 힌트 없이 숨겨서 받고, 틀리면 Sorry, try again.만 출력
        _session.Submit("sudo make game");
        Assert.That(_session.IsLineInputSecret, Is.True);
        Assert.That(_session.LineInputPrompt, Is.EqualTo("[sudo] password for user:"));
        _session.Submit("wrong1");
        _session.Submit("wrong2");
        Assert.That(GetScreen(), Does.EndWith(
            "[sudo] password for user:\nSorry, try again.\n[sudo] password for user:\nSorry, try again."));
        Assert.That(GetScreen(), Does.Not.Contain("wrong"));

        // 3번 틀리면 입력을 막고 잠깐 기다린 뒤 셸로 돌아감
        _session.Submit("wrong3");
        Assert.That(_session.IsLineInputEnabled, Is.False);
        _session.Tick(1f);
        Assert.That(_session.IsProgramRunning, Is.True);
        _session.Tick(2f);
        Assert.That(_session.IsProgramRunning, Is.False);
        Assert.That(GetOutput(), Does.EndWith("[sudo] password for user:\nsudo: 3 incorrect password attempts"));
    }

    [Test]
    public void Sudo_AsksPasswordForLoginId()
    {
        // 로그인했으면 user 대신 아이디로 물어봄
        CommandShell shell = new(_state, getLoginId: () => "dev_01");
        TerminalSession session = new(shell, new VirtualFileSystem());
        session.Submit("sudo make game");
        Assert.That(session.LineInputPrompt, Is.EqualTo("[sudo] password for dev_01:"));

        // 4분할 pane에서는 긴 아이디를 줄여 한 줄에 맞춤
        shell = new CommandShell(_state, getLoginId: () => "abcdefghijklmnopqrst");
        session = new TerminalSession(shell, new VirtualFileSystem()) { Columns = QuarterPaneColumns };
        session.Submit("sudo make game");
        Assert.That(session.LineInputPrompt, Is.EqualTo("[sudo] password for abcdefghi..:"));
    }

    [Test]
    public void Sudo_RightPasswordPlaysEndingAndReturns()
    {
        // 통계에 쓸 기록
        _state.WriteCode();
        _state.WriteCode();
        _state.RecordBuild();
        _state.RecordBuild();
        _state.RecordBuild();
        _state.RecordRelease();

        // 암호를 맞히면 엔딩이 시작되고 입력한 암호는 남지 않음
        _session.Submit("sudo make game");
        _session.Submit("k7xq2mf94b");
        Assert.That(_session.CurrentProgram, Is.TypeOf<EndingProgram>());
        Assert.That(GetOutput(), Does.EndWith("[sudo] password for user:").And.Not.Contain("k7xq2mf94b"));

        // 거대한 빌드 로그 끝에 성공 줄
        _session.Tick(5.1f);
        Assert.That(GetScreen(), Does.Contain("LD  sudomakegame").And.EndWith("Build succeeded: SudoMakeGame"));

        // 플레이 통계
        _session.Tick(2f);
        Assert.That(GetScreen(), Does.Contain("총 타이핑2회").And.Contain("빌드 수3회").And.Contain("배포 수1회"));

        // 크레딧이 끝나면 터미널로 돌아와 계속 플레이
        _session.Tick(6f);
        _session.Tick(7f);
        Assert.That(GetScreen(), Does.Contain("Thank you for playing!"));
        _session.Tick(4f);
        Assert.That(_session.IsProgramRunning, Is.False);
        Assert.That(GetOutput(), Does.EndWith("Build succeeded: SudoMakeGame"));
    }

    [Test]
    public void Ending_InterruptLeavesSuccess()
    {
        _session.Submit("sudo make game");
        _session.Submit("k7xq2mf94b");
        _session.InterruptProgram();
        Assert.That(_session.IsProgramRunning, Is.False);
        Assert.That(GetOutput(), Does.EndWith("Build succeeded: SudoMakeGame"));
    }

    [Test]
    public void Ending_FitsQuarterPane()
    {
        // 통계 값이 가장 클 때도 4분할 pane에 들어감
        for (int i = 0; i < 1000; i++)
        {
            _state.RecordRelease();
        }

        List<string> lines = new();
        new EndingScreen(_state).BuildStats(lines);
        EndingScreen.BuildCredits(lines, EndingScreen.CreditLineCount);
        foreach (string line in lines)
        {
            Assert.That(MeasureVisible(line), Is.LessThanOrEqualTo(QuarterPaneColumns), line);
        }
    }

    // 태그를 뺀 줄의 칸 수(칸 맞춤 태그가 있으면 이름이 값 칸을 넘지 않는지도 확인)
    private static int MeasureVisible(string line)
    {
        const int valueColumn = 12;
        string[] parts = line.Split(TerminalColumns.At(valueColumn));
        int nameWidth = TerminalColumns.Measure(Regex.Replace(parts[0], "<[^>]*>", string.Empty));
        if (parts.Length == 1)
        {
            return nameWidth;
        }

        Assert.That(nameWidth, Is.LessThan(valueColumn), line);
        return valueColumn + TerminalColumns.Measure(Regex.Replace(parts[1], "<[^>]*>", string.Empty));
    }

    // 셸 출력을 태그 없이 한 덩어리로 돌려준다
    private string GetOutput()
    {
        return Regex.Replace(string.Join("\n", _session.OutputLines), "<[^>]*>", string.Empty);
    }

    // 프로그램 화면을 태그 없이 한 덩어리로 돌려준다
    private string GetScreen()
    {
        return Regex.Replace(string.Join("\n", _session.ScreenLines), "<[^>]*>", string.Empty);
    }
}
