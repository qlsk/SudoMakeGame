using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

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
    public void Start_ShowsDefaultsAndSelectsFirst()
    {
        Assert.That(_session.IsProgramRunning, Is.True);
        Assert.That(_session.IsLineInputEnabled, Is.False);
        Assert.That(GetLine("타건음"), Does.Contain("켜짐").And.Contain("> "));
        Assert.That(GetLine("볼륨"), Does.Contain("70"));
        Assert.That(GetLine("배경음악"), Does.Contain("50"));
        Assert.That(GetScreen(), Does.Contain("시작 메뉴로").And.Contain("게임 종료").And.Contain("진행도 초기화"));
        Assert.That(GetLine("화면 흔들림"), Does.Contain("켜짐"));
        Assert.That(GetSelectedLine(), Does.Contain("타건음"));
    }

    [Test]
    public void Arrows_MoveInOrderAndStopAtEnds()
    {
        _session.HandleKey(Key.UpArrow);
        string[] names = { "타건음", "볼륨", "배경음악", "동기화", "시작 메뉴로", "게임 종료", "진행도 초기화", "화면 흔들림" };
        foreach (string name in names)
        {
            Assert.That(GetSelectedLine(), Does.Contain(name));
            _session.HandleKey(Key.DownArrow);
        }

        Assert.That(GetSelectedLine(), Does.Contain("화면 흔들림"));

        // 누르고 있을 때의 반복도 같은 항목을 옮김
        _session.RepeatSelection(-1);
        Assert.That(GetSelectedLine(), Does.Contain("진행도 초기화"));
    }

    [Test]
    public void TypingSound_TogglesEachTime()
    {
        _session.HandleKey(Key.Enter);
        Assert.That(_settings.IsTypingSoundOn, Is.False);
        Assert.That(GetLine("타건음"), Does.Contain("꺼짐"));

        _session.HandleKey(Key.Enter);
        Assert.That(_settings.IsTypingSoundOn, Is.True);
        Assert.That(GetLine("타건음"), Does.Contain("켜짐"));
    }

    [Test]
    public void ScreenShake_TogglesEachTime()
    {
        Select(OptionItem.ScreenShake);
        _session.HandleKey(Key.Enter);
        Assert.That(_settings.IsScreenShakeOn, Is.False);
        Assert.That(GetLine("화면 흔들림"), Does.Contain("꺼짐"));
        _session.HandleKey(Key.Enter);
        Assert.That(_settings.IsScreenShakeOn, Is.True);
    }

    [Test]
    public void Volume_ChangesByTenWithLeftAndRight()
    {
        Select(OptionItem.Volume);
        _session.HandleKey(Key.RightArrow);
        Assert.That(_settings.Volume, Is.EqualTo(80));
        Assert.That(GetLine("볼륨"), Does.Contain("80"));
        _session.HandleKey(Key.LeftArrow);
        _session.HandleKey(Key.LeftArrow);
        Assert.That(_settings.Volume, Is.EqualTo(60));
        Assert.That(_settings.MusicVolume, Is.EqualTo(50));
    }

    [Test]
    public void MusicVolume_ChangesOnlyMusic()
    {
        Select(OptionItem.MusicVolume);
        _session.HandleKey(Key.LeftArrow);
        Assert.That(_settings.MusicVolume, Is.EqualTo(40));
        Assert.That(GetLine("배경음악"), Does.Contain("40"));
        Assert.That(_settings.Volume, Is.EqualTo(70));
    }

    [TestCase(Key.LeftArrow, 0)]
    [TestCase(Key.RightArrow, 100)]
    public void Volume_StopsAtLimits(Key key, int expected)
    {
        Select(OptionItem.Volume);
        for (int i = 0; i < 12; i++)
        {
            _session.HandleKey(key);
        }

        Assert.That(_settings.Volume, Is.EqualTo(expected));
    }

    [TestCase(74, 70)]
    [TestCase(150, 100)]
    [TestCase(-5, 0)]
    public void SavedVolume_RoundsToTens(int saved, int expected)
    {
        OptionSettings settings = new(volume: saved, musicVolume: saved);
        Assert.That(settings.Volume, Is.EqualTo(expected));
        Assert.That(settings.MusicVolume, Is.EqualTo(expected));
    }

    [Test]
    public void LeftAndRight_DoNothingOutsideVolume()
    {
        foreach (OptionItem item in new[] { OptionItem.TypingSound, OptionItem.Quit, OptionItem.ScreenShake })
        {
            Select(item);
            _session.HandleKey(Key.LeftArrow);
            _session.HandleKey(Key.RightArrow);
        }

        Assert.That(_settings.IsTypingSoundOn, Is.True);
        Assert.That(_settings.IsScreenShakeOn, Is.True);
        Assert.That(_settings.Volume, Is.EqualTo(70));
        Assert.That(_settings.MusicVolume, Is.EqualTo(50));
        Assert.That(_host.QuitCount, Is.EqualTo(0));
    }

    [Test]
    public void Volume_EnterShowsHowToChange()
    {
        Select(OptionItem.Volume);
        _session.HandleKey(Key.Enter);
        Assert.That(GetScreen(), Does.Contain("← / → 로 조절"));
        Assert.That(_settings.Volume, Is.EqualTo(70));

        // 다른 항목으로 옮기면 안내를 지움
        _session.HandleKey(Key.DownArrow);
        Assert.That(GetScreen(), Does.Not.Contain("조절"));
    }

    [Test]
    public void Status_ShowsKeysThatFit()
    {
        Assert.That(_session.StatusText, Does.Contain("↑ / ↓").And.Contain("← / →").And.Contain("Enter"));

        // 좁으면 고른 항목에 쓰는 키만
        _session.Columns = 34;
        _session.Tick(0.1f);
        Assert.That(_session.StatusText, Is.EqualTo("Enter 선택"));
        _session.HandleKey(Key.DownArrow);
        Assert.That(_session.StatusText, Is.EqualTo("← / → 음량"));
    }

    [Test]
    public void Logout_IsNamedByLoginAndHandedToHost()
    {
        // 계정으로 시작했으면 로그아웃이라고 보임
        _host.IsLocal = false;
        Select(OptionItem.Logout);
        Assert.That(GetSelectedLine(), Does.Contain("로그아웃"));

        // 고르면 저장 중임을 보이고 더 입력받지 않음
        _session.HandleKey(Key.Enter);
        Assert.That(_host.LogoutCount, Is.EqualTo(1));
        Assert.That(GetScreen(), Does.Contain("저장하는 중"));
        _session.RepeatSelection(1);
        _session.HandleKey(Key.DownArrow);
        _session.HandleKey(Key.Enter);
        Assert.That(GetSelectedLine(), Does.Contain("로그아웃"));
        Assert.That(_host.LogoutCount, Is.EqualTo(1));
        Assert.That(_host.QuitCount, Is.EqualTo(0));
    }

    [Test]
    public void Quit_IsHandedToHost()
    {
        Select(OptionItem.Quit);
        _session.HandleKey(Key.Enter);
        Assert.That(_host.QuitCount, Is.EqualTo(1));
        Assert.That(_host.LogoutCount, Is.EqualTo(0));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Sync_LogsInAndNeedsYes(bool hasProgress)
    {
        _host.HasAccountProgress = hasProgress;
        LoginForSync();
        Assert.That(_host.SyncLogin, Is.EqualTo("dev_01/hunter22"));

        // 어느 계정인지 보이고, 계정에 진행이 있으면 사라진다고 알림
        Assert.That(GetScreen(), Does.Contain("dev_01"));
        Assert.That(GetScreen().Contains("계정에 있던 진행"), Is.EqualTo(hasProgress));
        Assert.That(_session.LineInputPrompt, Does.Contain("yes/no"));
        Assert.That(_host.SyncCount, Is.EqualTo(0));

        _session.Submit("yes");
        _session.Tick(0.1f);
        Assert.That(_host.SyncCount, Is.EqualTo(1));
        Assert.That(GetScreen(), Does.Contain("동기화했습니다").And.Contain("로컬 전용").And.Contain("로그아웃"));
        Assert.That(_session.IsLineInputEnabled, Is.False);

        // 계정으로 바뀐 뒤에는 다시 할 수 없음
        _session.HandleKey(Key.Enter);
        _session.Tick(0.1f);
        Assert.That(_session.IsLineInputEnabled, Is.False);
        Assert.That(GetScreen(), Does.Contain("로컬로 시작했을 때만"));
    }

    [Test]
    public void Sync_HidesOnlyPassword()
    {
        Select(OptionItem.Sync);
        _session.HandleKey(Key.Enter);
        _session.Tick(0.1f);
        Assert.That(_session.LineInputPrompt, Is.EqualTo("아이디:"));
        Assert.That(_session.IsLineInputSecret, Is.False);
        _session.Submit("dev_01");
        Assert.That(_session.LineInputPrompt, Is.EqualTo("비밀번호:"));
        Assert.That(_session.IsLineInputSecret, Is.True);
    }

    [Test]
    public void Sync_IsCanceledWithoutYes()
    {
        LoginForSync();
        _session.Submit("no");
        Assert.That(_host.SyncCount, Is.EqualTo(0));
        Assert.That(GetScreen(), Does.Contain("동기화를 취소했습니다"));
        Assert.That(GetSelectedLine(), Does.Contain("동기화"));

        // 아이디를 비워도 취소
        _session.HandleKey(Key.Enter);
        _session.Tick(0.1f);
        _session.Submit(string.Empty);
        Assert.That(GetScreen(), Does.Contain("동기화를 취소했습니다"));
        Assert.That(_session.IsLineInputEnabled, Is.False);
    }

    [Test]
    public void Sync_ShowsWhyItFailed()
    {
        _host.SyncError = new ServerException(ServerError.InvalidCredentials);
        LoginForSync();
        Assert.That(GetScreen(), Does.Contain("아이디나 비밀번호가 맞지 않습니다"));

        // 옮기다가 실패하면 로컬 그대로
        _host.SyncError = null;
        LoginForSync();
        _host.SyncError = new ServerException(ServerError.Offline);
        _session.Submit("yes");
        _session.Tick(0.1f);
        Assert.That(GetScreen(), Does.Contain("서버에 연결할 수 없습니다"));
        Assert.That(_host.IsLocal, Is.True);
    }

    [Test]
    public void Sync_ConfirmFitsQuarterPane()
    {
        _session.Columns = 34;
        _host.HasAccountProgress = true;
        LoginForSync();
        AssertFits(34);
    }

    [Test]
    public void Reset_NeedsYesAfterShowingWhatIsLost()
    {
        AskReset();
        Assert.That(GetScreen(), Does.Contain("되돌릴 수 없습니다").And.Contain("재화, 스킬, 버그"));
        Assert.That(_session.LineInputPrompt, Does.Contain("yes/no"));
        Assert.That(_session.StatusText, Is.EqualTo("option"));
        Assert.That(_host.ResetCount, Is.EqualTo(0));

        _session.Submit("yes");
        Assert.That(_host.ResetCount, Is.EqualTo(1));
        Assert.That(GetScreen(), Does.Contain("초기화하는 중"));

        // 기다리는 동안에는 더 받지 않음
        _session.HandleKey(Key.Enter);
        _session.Tick(0.1f);
        Assert.That(_session.IsLineInputEnabled, Is.False);
        Assert.That(_host.ResetCount, Is.EqualTo(1));
    }

    [Test]
    public void Reset_IsNotAnsweredByEnterThatChoseIt()
    {
        // 게임에서는 같은 Enter가 키 입력 다음에 입력줄 제출로도 들어옴
        Select(OptionItem.Reset);
        _session.HandleKey(Key.Enter);
        Assert.That(_session.IsLineInputEnabled, Is.False);
        _session.Submit(string.Empty);
        _session.Tick(0.1f);
        Assert.That(_session.IsLineInputEnabled, Is.True);
        Assert.That(GetScreen(), Does.Contain("되돌릴 수 없습니다"));

        // 묻는 동안 누르고 있던 방향키가 메뉴를 움직이지 않음
        _session.RepeatSelection(-1);
        _session.Submit("no");
        Assert.That(GetSelectedLine(), Does.Contain("진행도 초기화"));
    }

    [TestCase("no")]
    [TestCase("")]
    [TestCase("6")]
    public void Reset_IsCanceledByOtherAnswer(string answer)
    {
        AskReset();
        _session.Submit(answer);
        Assert.That(_host.ResetCount, Is.EqualTo(0));
        Assert.That(GetScreen(), Does.Contain("취소").And.Contain("타건음"));

        // 다시 방향키로 고름
        Assert.That(_session.IsLineInputEnabled, Is.False);
        Select(OptionItem.TypingSound);
        _session.HandleKey(Key.Enter);
        Assert.That(_settings.IsTypingSoundOn, Is.False);
    }

    [Test]
    public void Reset_IsRefusedWhenSavingStopped()
    {
        _host.CanReset = false;
        AskReset();
        Assert.That(GetScreen(), Does.Contain("초기화할 수 없습니다"));
        _session.Submit("yes");
        Assert.That(_host.ResetCount, Is.EqualTo(0));
    }

    [Test]
    public void Reset_FitsQuarterPane()
    {
        _session.Columns = 34;
        AskReset();
        AssertFits(34);
    }

    [Test]
    public void NewSave_HasNoProgressAndNewPassword()
    {
        BalanceData balance = AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath);
        GameState old = new(balance);
        old.MarkReadmeRead();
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
        _session.HandleKey(Key.Enter);
        _session.InterruptProgram();
        Assert.That(_settings.IsTypingSoundOn, Is.False);
        _session.Submit("./option");
        Assert.That(GetLine("타건음"), Does.Contain("꺼짐"));
    }

    // 맨 위로 올라간 뒤 항목까지 내려간다
    private void Select(OptionItem item)
    {
        for (int i = 0; i <= (int)OptionItem.ScreenShake; i++)
        {
            _session.HandleKey(Key.UpArrow);
        }

        for (int i = 0; i < (int)item; i++)
        {
            _session.HandleKey(Key.DownArrow);
        }
    }

    // 동기화를 고르고 로그인이 끝날 때까지 진행한다
    private void LoginForSync()
    {
        Select(OptionItem.Sync);
        _session.HandleKey(Key.Enter);
        _session.Tick(0.1f);
        _session.Submit("dev_01");
        _session.Submit("hunter22");
        _session.Tick(0.1f);
    }

    // 화면의 모든 줄이 폭 안에 들어가는지 확인한다
    private void AssertFits(int columns)
    {
        foreach (string line in _session.ScreenLines)
        {
            // 한글은 한 글자가 2칸
            string text = Regex.Replace(line, "<[^>]*>", string.Empty);
            Assert.That(text.Sum(c => c >= '가' && c <= '힣' ? 2 : 1), Is.LessThanOrEqualTo(columns), text);
        }
    }

    // 진행도 초기화를 고르고 다음 프레임까지 진행한다
    private void AskReset()
    {
        Select(OptionItem.Reset);
        _session.HandleKey(Key.Enter);
        _session.Tick(0.1f);
    }

    // 선택 표시가 있는 줄을 돌려준다
    private string GetSelectedLine()
    {
        return _session.ScreenLines.Single(line => Regex.Replace(line, "<[^>]*>", string.Empty).Contains("> "));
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
        public bool HasAccountProgress { get; set; }
        public ServerException SyncError { get; set; }
        public string SyncLogin { get; private set; }
        public int SyncCount { get; private set; }

        public Task<bool> SignInForSyncAsync(string id, string password)
        {
            SyncLogin = $"{id}/{password}";
            return SyncError != null ? Task.FromException<bool>(SyncError) : Task.FromResult(HasAccountProgress);
        }

        public Task SyncAsync()
        {
            if (SyncError != null)
            {
                return Task.FromException(SyncError);
            }

            SyncCount++;
            IsLocal = false;
            return Task.CompletedTask;
        }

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
