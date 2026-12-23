using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

// unzip이 포맷 업그레이드로 열리고 zip 비밀번호로 기획 메모를 꺼내는지 확인하는 테스트(GDD 6.2)
public class UnzipTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private VirtualFileSystem _fileSystem;
    private ProgramInstaller _installer;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // ls -a를 산 상태에서 암호를 고정
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _state.Secret.Restore("k7xq2mf94b", "pixel42", false);
        _state.AddFormatUpgrade(FormatUpgradeType.ListAll);
        _fileSystem = new VirtualFileSystem();
        _fileSystem.InstallSecrets(_state.Secret);
        _installer = new ProgramInstaller(_state, _fileSystem);
        _installer.Update();
        _session = new TerminalSession(new CommandShell(_state), _fileSystem);
    }

    [Test]
    public void Unzip_IsLockedBeforeUpgrade()
    {
        // 사기 전에는 없는 명령어이고 help와 자동 완성에도 없음
        _session.Submit("unzip .secret.zip");
        _session.Submit("help");
        Assert.That(GetOutput(), Does.Contain("bash: unzip: command not found"));
        Assert.That(GetOutput(), Does.Not.Contain("압축 파일 풀기"));
        Assert.That(_session.Complete("unz", new()), Is.Empty);

        // 사면 help와 자동 완성에 나옴
        _state.AddFormatUpgrade(FormatUpgradeType.Unzip);
        _session.Submit("help");
        Assert.That(GetOutput(), Does.Contain("unzip <파일>").And.Contain("압축 파일 풀기"));
        Assert.That(_session.Complete("unz", new()), Is.EqualTo("ip "));
    }

    [Test]
    public void Unzip_RightPasswordExtractsNote()
    {
        // 비밀번호는 숨겨서 받고, 맞으면 기획 메모가 생김
        _state.AddFormatUpgrade(FormatUpgradeType.Unzip);
        _session.Submit("unzip .secret.zip");
        Assert.That(_session.IsLineInputSecret, Is.True);
        Assert.That(_session.LineInputPrompt, Is.EqualTo("[.secret.zip] design_note.txt password:"));
        Assert.That(GetScreen(), Does.EndWith("Archive:  .secret.zip"));
        _session.Submit("pixel42");
        Assert.That(_session.IsProgramRunning, Is.False);
        Assert.That(GetOutput(), Does.EndWith("[.secret.zip] design_note.txt password:\n  inflating: design_note.txt"));
        Assert.That(GetOutput(), Does.Not.Contain("pixel42"));
        Assert.That(_state.Secret.HasExtractedNote, Is.True);

        // 기획 메모에 가운데 조각과 grep 검색어가 있음
        _session.Submit("cat design_note.txt");
        Assert.That(GetOutput(), Does.Contain("PASS[3:6] = \"q2m\"").And.Contain("BUILD_ID"));
    }

    [Test]
    public void Unzip_WrongPasswordSkips()
    {
        _state.AddFormatUpgrade(FormatUpgradeType.Unzip);
        _session.Submit("unzip .secret.zip");
        _session.Submit("pixel43");
        Assert.That(_session.IsProgramRunning, Is.False);
        Assert.That(GetOutput(), Does.EndWith("skipping: design_note.txt         incorrect password"));
        Assert.That(_state.Secret.HasExtractedNote, Is.False);
        Assert.That(_fileSystem.Resolve(_fileSystem.Root, "design_note.txt"), Is.Null);
    }

    [Test]
    public void Unzip_InterruptExtractsNothing()
    {
        _state.AddFormatUpgrade(FormatUpgradeType.Unzip);
        _session.Submit("unzip .secret.zip");
        _session.InterruptProgram();
        Assert.That(_session.IsProgramRunning, Is.False);
        Assert.That(GetOutput(), Does.EndWith("Archive:  .secret.zip"));
        Assert.That(_state.Secret.HasExtractedNote, Is.False);
    }

    [TestCase("unzip", "usage: unzip <파일>")]
    [TestCase("unzip nothing.zip", "unzip:  cannot find or open nothing.zip, nothing.zip.zip or nothing.zip.ZIP.")]
    [TestCase("unzip docs/README.txt", "Archive:  docs/README.txt\n  End-of-central-directory signature not found.")]
    public void Unzip_ExplainsWrongTarget(string command, string expected)
    {
        _state.AddFormatUpgrade(FormatUpgradeType.Unzip);
        _session.Submit(command);
        Assert.That(_session.IsProgramRunning, Is.False);
        Assert.That(GetOutput(), Is.EqualTo(expected));
    }

    // 셸 출력을 태그 없이 한 덩어리로 돌려준다
    private string GetOutput()
    {
        return Regex.Replace(string.Join("\n", _session.OutputLines), "</?(noparse|color)[^>]*>", string.Empty);
    }

    // 프로그램 화면을 태그 없이 한 덩어리로 돌려준다
    private string GetScreen()
    {
        return Regex.Replace(string.Join("\n", _session.ScreenLines), "</?(noparse|color)[^>]*>", string.Empty);
    }
}
