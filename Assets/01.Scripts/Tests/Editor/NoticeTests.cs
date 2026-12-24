using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 공지가 셸에는 출력으로, 프로그램에는 상태 줄 아랫줄에 잠시 보이는지 확인하는 테스트(GDD 2장 공지)
public class NoticeTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private VirtualFileSystem _fileSystem;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _fileSystem = new VirtualFileSystem();
        _session = new TerminalSession(new CommandShell(_state), _fileSystem);
    }

    [Test]
    public void Shell_AppendsNoticeToOutput()
    {
        _session.ShowNotice("stats 프로그램이 생겼습니다.");
        Assert.That(_session.OutputLines.Last(), Does.Contain("stats 프로그램이 생겼습니다."));
        Assert.That(_session.NoticeText, Is.Empty);
    }

    [Test]
    public void Program_ShowsNoticeForFiveSeconds()
    {
        StartCode();
        int outputCount = _session.OutputLines.Count;
        _session.ShowNotice("No space left on device: 코드");
        Assert.That(_session.NoticeText, Is.EqualTo("No space left on device: 코드"));
        Assert.That(_session.OutputLines.Count, Is.EqualTo(outputCount));

        _session.Tick(4.9f);
        Assert.That(_session.NoticeText, Is.Not.Empty);
        _session.Tick(0.2f);
        Assert.That(_session.NoticeText, Is.Empty);
    }

    [Test]
    public void ExitProgram_ClearsNotice()
    {
        StartCode();
        _session.ShowNotice("코드가 가득 찼습니다.");
        _session.InterruptProgram();
        Assert.That(_session.NoticeText, Is.Empty);
    }

    [Test]
    public void Installer_ReportsOnlyNewPrograms()
    {
        ProgramInstaller installer = new(_state, _fileSystem);
        List<string> installed = new();
        installer.ProgramInstalled += installed.Add;

        // 처음부터 있는 option은 첫 갱신에서 생김
        installer.Update();
        Assert.That(installed, Is.EqualTo(new[] { ProgramNames.Option }));
        installed.Clear();

        _state.MarkReadmeRead();
        _state.MarkGuideRead();
        installer.Update();
        installer.Update();
        Assert.That(installed, Is.EqualTo(new[] { ProgramNames.Code }));
    }

    [Test]
    public void DebugNotice_TellsNewPane()
    {
        Assert.That(ProgramInstaller.GetNotice(ProgramNames.Stats), Is.EqualTo("stats 프로그램이 생겼습니다."));

        // 가장 좁은 pane(34열)에도 한 줄로 들어가야 함
        string notice = ProgramInstaller.GetNotice(ProgramNames.Debug);
        Assert.That(notice, Is.EqualTo("debug 해금, pane +1 (Ctrl + T)"));
        Assert.That(TerminalColumns.Measure(notice), Is.LessThanOrEqualTo(34));
    }

    [TestCase(SkillType.Tmux)]
    [TestCase(SkillType.QualityAssurance)]
    public void Readme_ShowsPaneGuideWhenPaneIsAdded(SkillType skill)
    {
        ProgramInstaller installer = new(_state, _fileSystem);
        installer.Update();
        Assert.That(_fileSystem.Readme.Content, Does.Not.Contain("[화면 분할]"));

        _state.RaiseSkill(skill);
        installer.Update();
        Assert.That(_fileSystem.Readme.Content, Does.Contain("[화면 분할]"));
    }

    [Test]
    public void SaveStatus_TellsFailureAndRecovery()
    {
        Assert.That(
            SaveStatusText.Get(new ServerException(ServerError.SavedElsewhere)),
            Is.EqualTo("다른 곳에서 로그인해 저장을 멈췄습니다."));
        Assert.That(SaveStatusText.Get(null), Is.EqualTo("다시 저장되었습니다."));
    }

    // 두 문서를 읽고 code를 실행한다
    private void StartCode()
    {
        _state.MarkReadmeRead();
        _state.MarkGuideRead();
        new ProgramInstaller(_state, _fileSystem).Update();
        _session.Submit("./bin/code");
        Assert.That(_session.IsProgramRunning, Is.True);
    }
}
