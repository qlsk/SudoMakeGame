using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

// option이 타건음, 볼륨, 배경음악을 바꾸고, 로그아웃, 게임 종료, 진행도 초기화를 맡기는지 확인하는 테스트(GDD 3.7)
public class OptionProgramTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private OptionSettings _settings;
    private FakeHost _host;
    private TerminalSession _session;

    [SetUp]
    public void SetUp()
    {
        // 처음부터 있는 option을 실행한 상태에서 시작
        GameState state = new(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _settings = new OptionSettings();
        _host = new FakeHost();
        VirtualFileSystem fileSystem = new();
        CommandShell shell = new(state, () => new OptionProgram(_settings, _host));
        _session = new TerminalSession(shell, fileSystem);
        new ProgramInstaller(state, fileSystem).Update();
        _session.Submit("./option");
    }

    [Test]
    public void Start_ShowsDefaultsAndMenu()
    {
        Assert.That(_session.IsProgramRunning, Is.True);
        Assert.That(GetLine("[1]"), Does.Contain("타건음").And.Contain("켜짐"));
        Assert.That(GetLine("[2]"), Does.Contain("볼륨").And.Contain("70"));
        Assert.That(GetLine("[3]"), Does.Contain("배경음악").And.Contain("50"));
        Assert.That(GetLine("[4]"), Does.Contain("시작 메뉴로"));
        Assert.That(GetLine("[5]"), Does.Contain("게임 종료"));
        Assert.That(GetLine("[6]"), Does.Contain("진행도 초기화"));
    }

    [Test]
    public void TypingSound_TogglesEachTime()
    {
        _session.Submit("1");
        Assert.That(_settings.IsTypingSoundOn, Is.False);
        Assert.That(GetLine("[1]"), Does.Contain("꺼짐"));

        _session.Submit("1");
        Assert.That(_settings.IsTypingSoundOn, Is.True);
        Assert.That(GetLine("[1]"), Does.Contain("켜짐"));
    }

    [Test]
    public void ScreenShake_TogglesEachTime()
    {
        Assert.That(GetLine("[7]"), Does.Contain("화면 흔들림").And.Contain("켜짐"));
        _session.Submit("7");
        Assert.That(_settings.IsScreenShakeOn, Is.False);
        Assert.That(GetLine("[7]"), Does.Contain("꺼짐"));
        _session.Submit("7");
        Assert.That(_settings.IsScreenShakeOn, Is.True);
    }

    [TestCase("74", 70)]
    [TestCase("100", 100)]
    [TestCase("0", 0)]
    [TestCase("150", 100)]
    [TestCase("-5", 0)]
    public void Volume_AsksValueAndRoundsToTens(string input, int expected)
    {
        _session.Submit("2");
        _session.Submit(input);
        Assert.That(_settings.Volume, Is.EqualTo(expected));
        Assert.That(GetLine("[2]"), Does.Contain(expected.ToString()));

        // 다시 메뉴 번호를 받음
        _session.Submit("1");
        Assert.That(_settings.IsTypingSoundOn, Is.False);
    }

    [TestCase("38", 30)]
    [TestCase("0", 0)]
    [TestCase("150", 100)]
    public void MusicVolume_ChangesOnlyMusic(string input, int expected)
    {
        _session.Submit("3");
        Assert.That(_session.LineInputPrompt, Does.Contain("배경음악"));
        _session.Submit(input);
        Assert.That(_settings.MusicVolume, Is.EqualTo(expected));
        Assert.That(GetLine("[3]"), Does.Contain(expected.ToString()));
        Assert.That(_settings.Volume, Is.EqualTo(OptionSettings.DefaultVolume));

        // 이어서 볼륨을 바꿔도 배경음악은 그대로
        _session.Submit("2");
        _session.Submit("20");
        Assert.That(_settings.Volume, Is.EqualTo(20));
        Assert.That(_settings.MusicVolume, Is.EqualTo(expected));
    }

    [TestCase("")]
    [TestCase("loud")]
    public void MusicVolume_StaysWhenInputIsNotNumber(string input)
    {
        _session.Submit("3");
        _session.Submit(input);
        Assert.That(_settings.MusicVolume, Is.EqualTo(OptionSettings.DefaultMusicVolume));
    }

    [Test]
    public void Volume_IgnoresTextThatIsNotNumber()
    {
        _session.Submit("2");
        _session.Submit("loud");
        Assert.That(_settings.Volume, Is.EqualTo(OptionSettings.DefaultVolume));
        Assert.That(GetScreen(), Does.Contain("0부터 100 사이의 숫자"));
    }

    [Test]
    public void WrongNumber_ShowsRange()
    {
        _session.Submit("9");
        Assert.That(GetScreen(), Does.Contain("1부터 7 사이의 번호"));
    }

    [Test]
    public void Logout_IsNamedByLoginAndHandedToHost()
    {
        // 계정으로 시작했으면 로그아웃이라고 보임
        _host.IsLocal = false;
        _session.Submit("1");
        Assert.That(GetLine("[4]"), Does.Contain("로그아웃"));

        // 고르면 저장 중임을 보이고 더 입력받지 않음
        _session.Submit("4");
        Assert.That(_host.LogoutCount, Is.EqualTo(1));
        Assert.That(GetScreen(), Does.Contain("저장하는 중"));
        _session.Submit("5");
        Assert.That(_host.QuitCount, Is.EqualTo(0));
    }

    [Test]
    public void Quit_IsHandedToHost()
    {
        _session.Submit("5");
        Assert.That(_host.QuitCount, Is.EqualTo(1));
        Assert.That(_host.LogoutCount, Is.EqualTo(0));
    }

    [Test]
    public void Reset_NeedsYesAfterShowingWhatIsLost()
    {
        _session.Submit("6");
        Assert.That(GetScreen(), Does.Contain("되돌릴 수 없습니다").And.Contain("재화, 스킬, 버그"));
        Assert.That(_session.LineInputPrompt, Does.Contain("yes/no"));
        Assert.That(_host.ResetCount, Is.EqualTo(0));

        _session.Submit("yes");
        Assert.That(_host.ResetCount, Is.EqualTo(1));
        Assert.That(GetScreen(), Does.Contain("초기화하는 중"));

        // 기다리는 동안에는 더 받지 않음
        _session.Submit("5");
        Assert.That(_host.QuitCount, Is.EqualTo(0));
    }

    [TestCase("no")]
    [TestCase("")]
    [TestCase("6")]
    public void Reset_IsCanceledByOtherAnswer(string answer)
    {
        _session.Submit("6");
        _session.Submit(answer);
        Assert.That(_host.ResetCount, Is.EqualTo(0));
        Assert.That(GetScreen(), Does.Contain("취소").And.Contain("[1]"));

        // 다시 메뉴 번호를 받음
        _session.Submit("1");
        Assert.That(_settings.IsTypingSoundOn, Is.False);
    }

    [Test]
    public void Reset_IsRefusedWhenSavingStopped()
    {
        _host.CanReset = false;
        _session.Submit("6");
        _session.Submit("yes");
        Assert.That(_host.ResetCount, Is.EqualTo(0));
    }

    [Test]
    public void Reset_FitsQuarterPane()
    {
        _session.Columns = 34;
        _session.Submit("6");
        foreach (string line in _session.ScreenLines)
        {
            // 한글은 한 글자가 2칸
            string text = Regex.Replace(line, "<[^>]*>", string.Empty);
            Assert.That(text.Sum(c => c >= '가' && c <= '힣' ? 2 : 1), Is.LessThanOrEqualTo(34), text);
        }
    }

    [Test]
    public void NewSave_HasNoProgressAndNewPassword()
    {
        BalanceData balance = AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath);
        GameState old = new(balance);
        old.MarkReadmeRead();
        old.MarkGuideRead();
        old.RaiseSkill(SkillType.Tmux);
        old.Add(ResourceType.Money, 100d);
        old.RecordBuild();

        // 저장했다가 불러온 것처럼 새 진행을 적용
        GameState state = new(balance);
        state.Restore(SaveJson.Deserialize(SaveJson.Serialize(GameManager.CreateNewSave(balance))));
        Assert.That(state.BuildCount, Is.EqualTo(0));
        Assert.That(state.HasSkill(SkillType.Tmux), Is.False);
        Assert.That(state.GetAmount(ResourceType.Money), Is.EqualTo(0d));
        Assert.That(new UnlockRules(state).IsProgramUnlocked(ProgramNames.Code), Is.False);
        Assert.That(state.Secret.Password, Is.Not.EqualTo(old.Secret.Password));
    }

    [Test]
    public void Settings_StayAfterReopening()
    {
        // 나갔다가 다시 열어도 바꾼 설정이 그대로
        _session.Submit("1");
        _session.InterruptProgram();
        Assert.That(_settings.IsTypingSoundOn, Is.False);
        _session.Submit("./option");
        Assert.That(GetLine("[1]"), Does.Contain("꺼짐"));
    }

    private string GetScreen()
    {
        return string.Join("\n", _session.ScreenLines);
    }

    private string GetLine(string marker)
    {
        foreach (string line in _session.ScreenLines)
        {
            if (line.Contains(marker))
            {
                return line;
            }
        }

        return string.Empty;
    }

    // 로그아웃과 종료 요청 횟수만 세는 가짜 저장 담당
    private class FakeHost : IOptionHost
    {
        public bool IsLocal { get; set; } = true;
        public int LogoutCount { get; private set; }
        public int QuitCount { get; private set; }
        public int ResetCount { get; private set; }
        public bool CanReset { get; set; } = true;

        public void Logout()
        {
            LogoutCount++;
        }

        public void Quit()
        {
            QuitCount++;
        }

        public void ResetProgress()
        {
            ResetCount++;
        }
    }
}
