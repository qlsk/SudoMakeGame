using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

// 역할별 폴더에 나뉜 프로그램과 파일을 경로로 실행하고 자동 완성하는지 확인하는 테스트(GDD 2장)
public class ShellPathTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private VirtualFileSystem _fileSystem;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // 두 문서를 읽어 루트에 option, bin/에 code가 있는 상태에서 시작
        GameState state = new(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        state.MarkReadmeRead();
        state.MarkGuideRead();
        _fileSystem = new VirtualFileSystem();
        new ProgramInstaller(state, _fileSystem).Update();
        _session = new TerminalSession(new CommandShell(state), _fileSystem);
    }

    [TestCase("", "./bin/code")]
    [TestCase("", "bin/code")]
    [TestCase("cd bin", "./code")]
    [TestCase("cd docs", "~/bin/code")]
    [TestCase("cd docs", "../bin/code")]
    public void Program_RunsByPath(string move, string command)
    {
        _session.Submit(move);
        _session.Submit(command);
        Assert.That(_session.CurrentProgram, Is.TypeOf<CodeProgram>());
    }

    [TestCase("./code", "bash: ./code: No such file or directory")]
    [TestCase("./bin", "bash: ./bin: Is a directory")]
    [TestCase("docs/README.txt", "bash: docs/README.txt: Permission denied")]
    public void WrongPath_ExplainsReason(string command, string expected)
    {
        _session.Submit(command);
        Assert.That(_session.IsProgramRunning, Is.False);
        Assert.That(GetOutput(), Is.EqualTo(expected));
    }

    [TestCase("./b", "in/")]
    [TestCase("./bin/c", "ode ")]
    [TestCase("~/bin/c", "ode ")]
    [TestCase("bin/c", "ode ")]
    [TestCase("./o", "ption ")]
    [TestCase("./docs/R", "")]
    public void FirstWord_CompletesProgramPath(string text, string expected)
    {
        Assert.That(_session.Complete(text, new List<string>()), Is.EqualTo(expected));
    }

    [TestCase("", "./bin/code")]
    [TestCase("cd bin", "./code")]
    [TestCase("cd docs", "~/bin/code")]
    public void NameOnly_TellsPathThatRuns(string move, string expected)
    {
        // 실행하지 않고 지금 폴더에서 통하는 경로를 알려 줌
        _session.Submit(move);
        _session.Submit("code");
        Assert.That(_session.IsProgramRunning, Is.False);
        Assert.That(GetOutput(), Is.EqualTo(
            $"bash: code: command not found\n프로그램은 ./이름 으로 실행하세요: {expected}"));

        // 알려 준 경로를 그대로 입력하면 실행됨
        _session.Submit(expected);
        Assert.That(_session.CurrentProgram, Is.TypeOf<CodeProgram>());
    }

    [TestCase("", "./option")]
    [TestCase("cd docs", "~/option")]
    [TestCase("cd bin", "~/option")]
    public void OptionName_TellsRootPath(string move, string expected)
    {
        _session.Submit(move);
        _session.Submit("option");
        Assert.That(GetOutput(), Does.EndWith($"실행하세요: {expected}"));

        // bin/에는 없음
        _session.Submit("clear");
        _session.Submit("~/bin/option");
        Assert.That(GetOutput(), Does.Contain("No such file or directory"));
    }

    [TestCase("debug")]
    [TestCase("nothing")]
    public void NameOnly_DoesNotRevealLockedProgram(string name)
    {
        _session.Submit(name);
        Assert.That(GetOutput(), Is.EqualTo($"bash: {name}: command not found"));
    }

    [Test]
    public void Logs_AppearAtFirstBuild()
    {
        Assert.That(GetRootNames(), Is.EquivalentTo(new[] { "bin", "docs", "option" }));
        _fileSystem.AppendBuildLog(new[] { "make minigame" });
        Assert.That(GetRootNames(), Is.EquivalentTo(new[] { "bin", "docs", "logs", "option" }));
        _session.Submit("cat logs/build.log");
        Assert.That(GetOutput(), Is.EqualTo("make minigame"));

        // 첫 빌드 전의 저장을 불러오면 폴더도 없음
        _fileSystem.RestoreBuildLog(null);
        Assert.That(GetRootNames(), Is.EquivalentTo(new[] { "bin", "docs", "option" }));
    }

    private IEnumerable<string> GetRootNames()
    {
        return _fileSystem.Root.Children.Select(file => file.Name);
    }

    // 셸 출력을 태그 없이 한 덩어리로 돌려준다
    private string GetOutput()
    {
        return Regex.Replace(string.Join("\n", _session.OutputLines), "<[^>]*>", string.Empty);
    }
}
