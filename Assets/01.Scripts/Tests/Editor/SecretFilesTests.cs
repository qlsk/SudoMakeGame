using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

// 숨김 파일, ls -a, build.log의 BUILD_ID 줄이 GDD 6.2대로 동작하는지 확인하는 테스트
public class SecretFilesTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private VirtualFileSystem _fileSystem;
    private ProgramInstaller _installer;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // 게임을 시작할 때처럼 단서를 넣고 암호를 고정
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _state.Secret.Restore("k7xq2mf94b", "pixel42", false);
        _fileSystem = new VirtualFileSystem();
        _fileSystem.InstallSecrets(_state.Secret);
        _installer = new ProgramInstaller(_state, _fileSystem);
        _installer.Update();
        _session = new TerminalSession(new CommandShell(_state), _fileSystem);
    }

    [Test]
    public void HiddenFiles_AreMissingBeforeListAll()
    {
        // ls -a를 사기 전에는 이름을 직접 입력해도 없는 파일
        _session.Submit("ls");
        _session.Submit("ls -a");
        _session.Submit("cat .bash_history");
        Assert.That(GetOutput(), Does.StartWith("bin/  docs/\nls: invalid option"));
        Assert.That(GetOutput(), Does.Contain("ls: invalid option -- 'a'"));
        Assert.That(GetOutput(), Does.Contain("cat: .bash_history: No such file or directory"));
        Assert.That(GetOutput(), Does.Not.Contain(".secret.zip"));
    }

    [Test]
    public void ListAll_ShowsHiddenFilesWithClues()
    {
        // ls -a를 사면 점 파일이 보이고 앞 조각과 zip 비밀번호를 읽을 수 있음
        _state.AddFormatUpgrade(FormatUpgradeType.ListAll);
        _installer.Update();
        _session.Submit("ls");
        Assert.That(GetOutput(), Is.EqualTo("bin/  docs/"));
        _session.Submit("clear");
        _session.Submit("ls -a");
        Assert.That(GetOutput(), Does.StartWith(".  ..  .bash_history  .secret.zip  bin/  docs/"));
        _session.Submit("clear");
        _session.Submit("cat .bash_history");
        Assert.That(GetOutput(), Does.Contain("PASS[0:3] = \"k7x\"").And.Contain("ZIP_PASS=pixel42"));
    }

    [Test]
    public void ListAll_RejectsOtherOptions()
    {
        _state.AddFormatUpgrade(FormatUpgradeType.ListAll);
        _installer.Update();
        _session.Submit("ls -la");
        Assert.That(GetOutput(), Is.EqualTo("ls: invalid option -- 'l'"));
    }

    [Test]
    public void BuildLog_WritesBuildIdOnceAtFirstBuild()
    {
        // 첫 빌드 때만 뒷 조각 줄을 남기고 이후 로그에 묻힘
        _fileSystem.AppendBuildLog(new[] { "make minigame", "Build succeeded: minigame" });
        _fileSystem.AppendBuildLog(new[] { "make indie", "Build succeeded: indie" });
        string log = _fileSystem.GetBuildLog();
        Assert.That(log, Does.StartWith("BUILD_ID: PASS[6:10] = \"f94b\"\nmake minigame"));
        Assert.That(Regex.Matches(log, "BUILD_ID").Count, Is.EqualTo(1));
    }

    [Test]
    public void BuildLog_OldLogGetsBuildIdOnLoad()
    {
        // 단서가 없던 예전 저장의 build.log에는 불러올 때 맨 앞에 넣고, 다시 불러와도 한 번만 있음
        _fileSystem.RestoreBuildLog("make minigame\nBuild succeeded: minigame");
        _fileSystem.InstallSecrets(_state.Secret);
        _fileSystem.InstallSecrets(_state.Secret);
        string log = _fileSystem.GetBuildLog();
        Assert.That(log, Does.StartWith("BUILD_ID: PASS[6:10] = \"f94b\"\nmake minigame"));
        Assert.That(Regex.Matches(log, "BUILD_ID").Count, Is.EqualTo(1));
    }

    [Test]
    public void Format_KeepsClues()
    {
        // 포맷해도 숨김 파일, 꺼낸 기획 메모, build.log는 남음
        _state.AddFormatUpgrade(FormatUpgradeType.ListAll);
        _state.Secret.MarkNoteExtracted();
        _fileSystem.ExtractDesignNote(_state.Secret);
        _fileSystem.AppendBuildLog(new[] { "make minigame" });
        _state.Format();
        _installer.Update();
        Assert.That(_fileSystem.Resolve(_fileSystem.Root, ".bash_history"), Is.Not.Null);
        Assert.That(_fileSystem.Resolve(_fileSystem.Root, "design_note.txt"), Is.Not.Null);
        Assert.That(_fileSystem.GetBuildLog(), Does.Contain("BUILD_ID"));
    }

    // 셸 출력을 태그 없이 한 덩어리로 돌려준다
    private string GetOutput()
    {
        string text = string.Join("\n", _session.OutputLines);
        return Regex.Replace(text, "<[^>]*>", string.Empty);
    }
}
