using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// 부팅 화면의 메뉴, 로그인, 회원가입, 로컬 시작이 GDD대로 동작하는지 확인하는 테스트
public class BootProgramTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";
    private const string Id = "dev_01";
    private const string Password = "hunter22";
    private const string HelpGuide = "<color=#6E7681>'help'를 입력해 사용할 수 있는 명령어를 확인하세요.</color>";
    private const string Tutorial = HelpGuide + "\n"
        + "<color=#6E7681>'cat docs/README.txt'로 게임 안내를 읽어 보세요.</color>";

    private string _path;
    private SaveFolder _folder;
    private FakeSupabase _server;
    private TerminalSession _session;

    // 게임을 시작하면서 받은 값
    private ISaveStore _readyStore;
    private SaveData _readyData;
    private string _readyNotice;

    // 게임 종료를 고른 횟수
    private int _quitCount;

    [SetUp]
    public void SetUp()
    {
        _path = FileUtil.GetUniqueTempPathInProject();
        _folder = new SaveFolder(_path);
        _server = new FakeSupabase();
        Boot();
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_path))
        {
            Directory.Delete(_path, true);
        }
    }

    [Test]
    public void Menu_ShowsLogoBootLogAndChoices()
    {
        Assert.That(GetScreen(), Does.StartWith(
            GetLogo(25)
            + "\n" + GetTitle(0)
            + "\n[  OK  ] Started Terminal Service.\n"
            + "[  OK  ] Mounted /home.\n"
            + "[  OK  ] Reached target SudoMakeGame.\n"
            + "\n 1. 로그인\n 2. 회원가입\n 3. 로컬\n 4. 게임 종료\n"));
        Assert.That(_session.LineInputPrompt, Is.EqualTo("선택:"));

        // 터미널 명령어는 번호로 받아들이지 않음
        Submit("ls");
        Assert.That(GetScreen(), Does.Contain("1부터 4 사이의 번호"));
        Assert.That(_readyStore, Is.Null);
    }

    [Test]
    public void Quit_IsChosenFromMenu()
    {
        Submit("4");
        Assert.That(_quitCount, Is.EqualTo(1));
        Assert.That(_readyStore, Is.Null);
    }

    [Test]
    public void Quit_IsHiddenWhereGameCannotBeClosed()
    {
        // 웹에서는 끌 수 없으므로 메뉴에 없고 번호도 받지 않음
        Boot(false);
        Assert.That(GetScreen(), Does.Contain(" 3. 로컬\n").And.Not.Contain("게임 종료"));
        Submit("4");
        Assert.That(GetScreen(), Does.Contain("1부터 3 사이의 번호"));
        Assert.That(_quitCount, Is.EqualTo(0));
    }

    [Test]
    public void Logo_StaysCenteredWhenWidthChanges()
    {
        // 폭이 바뀌면 다시 가운데에 맞춤
        _session.Columns = 126;
        _session.Tick(0f);
        Assert.That(GetScreen(), Does.StartWith(GetLogo(48) + "\n" + GetTitle(22)));

        // 로고보다 좁으면 왼쪽에 붙임
        _session.Columns = 20;
        _session.Tick(0f);
        Assert.That(GetScreen(), Does.StartWith(GetLogo(0)));
    }

    [Test]
    public void Logo_DarkensFromTopLeftToBottomRight()
    {
        // 첫 줄은 육각형 위쪽(파랑), 다섯째 줄 가운데는 G(초록), 마지막 줄은 아래쪽(노랑)
        Color[] top = GetColors(0);
        Color[] letter = GetColors(4)[4..14];
        Color[] bottom = GetColors(15);
        Assert.That(top, Has.Length.EqualTo(16).And.All.Matches<Color>(c => c.b > c.g && c.g > c.r));
        Assert.That(letter, Has.All.Matches<Color>(c => c.g > c.r && c.g > c.b));
        Assert.That(bottom, Has.Length.EqualTo(16).And.All.Matches<Color>(c => c.r > c.g && c.g > c.b));

        // 같은 색 안에서는 오른쪽으로 갈수록 진해짐
        foreach (Color[] colors in new[] { top, letter, bottom })
        {
            Assert.That(colors[^1].grayscale, Is.LessThan(colors[0].grayscale));
        }
    }

    [Test]
    public void Title_PaintsEachWordInItsOwnColor()
    {
        // 로고 16줄과 빈 줄 다음의 다섯째 줄(밑줄이 단어의 처음부터 끝까지 있음)
        Color[] colors = GetColors(21);
        Assert.That(colors[0].b, Is.GreaterThan(colors[0].r));
        Assert.That(colors, Has.Some.Matches<Color>(c => c.r > c.g && c.g > c.b));
        Assert.That(colors[^1].g, Is.GreaterThan(colors[^1].r).And.GreaterThan(colors[^1].b));
    }

    [Test]
    public void Gradient_PassesThroughThreeColors()
    {
        TextGradient gradient = new(Color.white, Color.red, Color.black);
        Assert.That(gradient.Evaluate(0f), Is.EqualTo((Color32)Color.white));
        Assert.That(gradient.Evaluate(0.5f), Is.EqualTo((Color32)Color.red));
        Assert.That(gradient.Evaluate(1f), Is.EqualTo((Color32)Color.black));
    }

    [Test]
    public void Local_StartsWithoutServer()
    {
        _server.IsOffline = true;
        Submit("3");
        Assert.That(_readyStore, Is.InstanceOf<LocalSaveStore>());
        Assert.That(_readyData, Is.Null);
        Assert.That(_readyNotice, Is.EqualTo(Tutorial));
        Assert.That(_server.Requests, Is.Empty);

        // 저장한 진행이 있으면 다음에 이어짐
        _readyStore.SaveToDisk(new SaveData { BuildCount = 3 });
        Boot();
        Submit("3");
        Assert.That(_readyData.BuildCount, Is.EqualTo(3));
        Assert.That(_readyNotice, Is.EqualTo(HelpGuide));
    }

    [Test]
    public void OutdatedSave_ShowsNoticeAndTutorial()
    {
        // 예전 저장이 있어도 새 게임이므로 help 안내가 함께 나옴
        _folder.Write("save.json", "{\"version\":1}");
        Submit("3");
        Assert.That(_readyData, Is.Null);
        Assert.That(_readyNotice, Does.StartWith("게임이 크게 바뀌어").And.EndWith($"\n{Tutorial}"));
    }

    [Test]
    public void SignUpThenLogin_StartsNewGame()
    {
        Submit("2");
        Submit(Id);
        Assert.That(_session.IsLineInputSecret, Is.True);
        Submit(Password);
        Submit(Password);
        Assert.That(GetScreen(), Does.Contain("계정을 만들었습니다"));
        Assert.That(_session.IsLineInputSecret, Is.False);
        Assert.That(_readyStore, Is.Null);

        Login(Password);
        Assert.That(_readyStore, Is.InstanceOf<CloudSaveStore>());
        Assert.That(_readyData, Is.Null);
        Assert.That(_readyNotice, Is.EqualTo(Tutorial));

        // 진행을 저장한 계정으로 이어서 하면 help만 안내함
        _readyStore.SaveAsync(new SaveData()).Wait();
        Boot();
        Submit("1");
        Assert.That(_readyData, Is.Not.Null);
        Assert.That(_readyNotice, Is.EqualTo(HelpGuide));
    }

    [Test]
    public void InvalidId_IsReportedBeforePassword()
    {
        Submit("2");
        Submit("dev@example.com");
        Assert.That(GetScreen(), Does.Contain("아이디는 영문, 숫자, 밑줄(_)로 4~20자"));
        Assert.That(_session.LineInputPrompt, Is.EqualTo("선택:"));
        Assert.That(_server.Requests, Is.Empty);
    }

    [Test]
    public void SignUp_AsksPasswordTwice()
    {
        Submit("2");
        Submit(Id);
        Submit(Password);
        Submit("hunter23");
        Assert.That(GetScreen(), Does.Contain("비밀번호가 서로 다릅니다"));
        Assert.That(_server.Requests, Is.Empty);
    }

    [Test]
    public void SignUp_TellsWhenServerRequiresMail()
    {
        _server.RequiresConfirmation = true;
        SignUp();
        Assert.That(GetScreen(), Does.Contain("메일 인증이 켜져 있어"));
        Login(Password);
        Assert.That(GetScreen(), Does.Contain("메일 인증이 켜져 있어"));
    }

    [Test]
    public void FailedLogin_ReturnsToMenu()
    {
        SignUp();
        Login("wrong-password");
        Assert.That(GetScreen(), Does.Contain("아이디나 비밀번호가 맞지 않습니다").And.Contain(" 1. 로그인"));
        Assert.That(_session.LineInputPrompt, Is.EqualTo("선택:"));

        _server.IsOffline = true;
        Login(Password);
        Assert.That(GetScreen(), Does.Contain("서버에 연결할 수 없습니다"));
        Submit("3");
        Assert.That(_readyStore, Is.InstanceOf<LocalSaveStore>());
    }

    [Test]
    public void EmptyLine_ReturnsToMenu()
    {
        Submit("1");
        Submit(string.Empty);
        Assert.That(_session.LineInputPrompt, Is.EqualTo("선택:"));
        Submit("1");
        Submit(Id);
        Submit(string.Empty);
        Assert.That(_session.LineInputPrompt, Is.EqualTo("선택:"));
        Assert.That(_session.IsLineInputSecret, Is.False);
    }

    [Test]
    public void KeptLogin_SkipsTypingAndCanSignOut()
    {
        SignUp();
        Login(Password);
        _readyStore.SaveAsync(new SaveData { BuildCount = 2 }).Wait();

        // 다시 켜면 번호만 눌러 이어서 시작
        Boot();
        Assert.That(GetScreen(), Does.Contain($"1. 이어하기 ({Id})").And.Contain("2. 로그아웃"));
        Submit("1");
        Assert.That(_readyStore, Is.InstanceOf<CloudSaveStore>());
        Assert.That(_readyData.BuildCount, Is.EqualTo(2));

        Boot();
        Submit("2");
        Assert.That(GetScreen(), Does.Contain("로그아웃했습니다").And.Contain(" 1. 로그인"));
        Boot();
        Assert.That(GetScreen(), Does.Contain(" 1. 로그인"));
    }

    [Test]
    public void ExpiredLogin_AsksToLoginAgain()
    {
        SignUp();
        Login(Password);
        _server.RevokeRefreshTokens();
        Boot();
        Submit("1");
        Assert.That(GetScreen(), Does.Contain("로그인이 만료되었습니다").And.Contain(" 1. 로그인"));
        Assert.That(_readyStore, Is.Null);
    }

    [Test]
    public void BrokenSave_IsReportedAndNotStarted()
    {
        _folder.Write("save.json", "{");
        Submit("3");
        Assert.That(GetScreen(), Does.Contain("저장 데이터가 깨져서 읽을 수 없습니다"));
        Assert.That(_readyStore, Is.Null);
        Assert.That(_folder.Read("save.json"), Is.EqualTo("{"));
    }

    [Test]
    public void DiscardedProgress_IsNoticed()
    {
        SignUp();
        Login(Password);
        _readyStore.SaveToDisk(new SaveData { BuildCount = 9 });

        // 다른 PC에서 로그인해 접속 번호가 바뀐 상황
        _server.Rows[FakeSupabase.GetUserId(Id)]["session_id"] = "other-pc";
        Boot();
        Submit("1");
        Assert.That(_readyData, Is.Null);
        Assert.That(_readyNotice, Does.Contain("올리지 못한 진행은 사라졌습니다").And.EndWith($"\n{Tutorial}"));
    }

    // 게임을 새로 켠 것처럼 부팅 화면을 다시 띄운다
    private void Boot(bool canQuit = true)
    {
        _quitCount = 0;
        _readyStore = null;
        _readyData = null;
        _readyNotice = null;
        SupabaseClient client = new(FakeSupabase.CreateSettings(), _server);
        Account account = new(client, _folder);
        GameState state = new(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _session = new TerminalSession(new CommandShell(state), new VirtualFileSystem());
        _session.StartProgram(new BootProgram(
            account,
            new LocalSaveStore(_folder),
            new CloudSaveStore(client, account, _folder),
            (store, data, notice) =>
            {
                _readyStore = store;
                _readyData = data;
                _readyNotice = notice;
            },
            canQuit ? () => _quitCount++ : null));
    }

    private void SignUp()
    {
        Submit("2");
        Submit(Id);
        Submit(Password);
        Submit(Password);
    }

    private void Login(string password)
    {
        Submit("1");
        Submit(Id);
        Submit(password);
    }

    // 한 줄을 입력하고 서버의 답을 받을 만큼 시간을 흘린다(로그인은 요청이 두 번 이어짐)
    private void Submit(string line)
    {
        _session.Submit(line);
        _session.Tick(0.1f);
        _session.Tick(0.1f);
    }

    private string GetScreen()
    {
        return Regex.Replace(string.Join("\n", _session.ScreenLines), "</?(color|noparse)[^>]*>", string.Empty);
    }

    // 화면 한 줄에서 칠한 글자들의 색을 왼쪽부터 돌려준다
    private Color[] GetColors(int line)
    {
        MatchCollection matches = Regex.Matches(_session.ScreenLines[line], "<color=(#[0-9A-F]{6})>");
        Color[] colors = new Color[matches.Count];
        for (int i = 0; i < colors.Length; i++)
        {
            Assert.That(ColorUtility.TryParseHtmlString(matches[i].Groups[1].Value, out colors[i]));
        }

        return colors;
    }

    // 왼쪽을 indent칸 띄운 게임 이름
    private static string GetTitle(int indent)
    {
        string[] title =
        {
            @"               _                          _                                      ",
            @" ___ _   _  __| | ___     _ __ ___   __ _| | _____     __ _  __ _ _ __ ___   ___ ",
            @"/ __| | | |/ _` |/ _ \   | '_ ` _ \ / _` | |/ / _ \   / _` |/ _` | '_ ` _ \ / _ \",
            @"\__ \ |_| | (_| | (_) |  | | | | | | (_| |   <  __/  | (_| | (_| | | | | | |  __/",
            @"|___/\__,_|\__,_|\___/   |_| |_| |_|\__,_|_|\_\___|   \__, |\__,_|_| |_| |_|\___|",
            @"                                                      |___/                      ",
        };
        string space = new(' ', indent);
        return string.Concat(Array.ConvertAll(title, line => $"{space}{line}\n"));
    }

    // 왼쪽을 indent칸 띄운 로고
    private static string GetLogo(int indent)
    {
        string[] logo =
        {
            "       ################",
            "      ##################",
            "     ####            ####",
            "    ####              ####",
            "   ####   ##########   ####",
            "  ####   ############   ####",
            " ####    ###             ####",
            "####     ###   ######     ####",
            "####     ###   ######     ####",
            " ####    ###      ###    ####",
            "  ####   ############   ####",
            "   ####   ##########   ####",
            "    ####              ####",
            "     ####            ####",
            "      ##################",
            "       ################",
        };
        string space = new(' ', indent);
        return string.Concat(Array.ConvertAll(logo, line => $"{space}{line}\n"));
    }
}
