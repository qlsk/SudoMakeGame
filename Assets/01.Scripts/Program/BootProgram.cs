using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

// 게임을 켜면 처음 나오는 부팅 화면(로그인, 회원가입, 로컬 중에서 골라 진행을 불러옴)
public class BootProgram : IProgram
{
    private const string SuccessColor = "#3FB950";
    private const string MenuPrompt = "선택:";
    private const string MenuGuide = "번호를 입력하세요.";
    private const string Status = "boot";

    // 셸에 들어갈 때마다 보일 안내와, 저장된 진행 없이 처음 시작할 때만 덧붙일 안내
    private const string HelpText = "'help'를 입력해 사용할 수 있는 명령어를 확인하세요.";
    private const string DocsText = "'cat docs/README.txt'로 게임 안내를 읽어 보세요.";

    // 이어서 할 수 없는 예전 저장이 있을 때 셸에 보일 안내
    private const string OutdatedText =
        "게임이 크게 바뀌어 예전 저장은 이어서 할 수 없습니다. 이 PC에 따로 보관하고 새 게임으로 시작합니다.";

    // 다른 PC의 진행을 불러와 이 PC의 진행이 사라졌을 때 셸에 보일 안내
    private const string DiscardedText =
        "다른 PC에서 새로 진행한 기록을 불러왔습니다. 이 PC에서 올리지 못한 진행은 사라졌습니다.";

    // 메뉴 번호
    private const string FirstMenu = "1";
    private const string SecondMenu = "2";
    private const string LocalMenu = "3";
    private const string QuitMenu = "4";

    // 로고와 게임 이름의 색(육각형 위쪽과 sudo는 파랑, 아래쪽과 make는 노랑, G와 game은 초록)
    private static readonly TextGradient Blue = new(
        new Color32(165, 214, 255, 255), new Color32(88, 166, 255, 255), new Color32(31, 111, 235, 255));
    private static readonly TextGradient Yellow = new(
        new Color32(248, 224, 142, 255), new Color32(227, 179, 65, 255), new Color32(219, 123, 43, 255));
    private static readonly TextGradient Green = new(
        new Color32(140, 242, 154, 255), new Color32(63, 185, 80, 255), new Color32(31, 138, 59, 255));

    // 로고의 그라데이션이 가로로 진해지는 비율(나머지는 세로)과, G가 로고 안에서 차지하는 구간
    private const float LogoHorizontalRatio = 0.65f;
    private const float LetterStart = 0.25f;
    private const float LetterEnd = 0.75f;

    // 화면 위쪽 가운데에 보일 게임 로고(육각형 안의 G)와 가장 넓은 줄의 글자 수
    // 글자는 색을 뜻하고(b 파랑, y 노랑, g 초록) 화면에는 모두 #으로 나옴
    private const int LogoWidth = 30;

    private static readonly string[] Logo =
    {
        "       bbbbbbbbbbbbbbbb",
        "      bbbbbbbbbbbbbbbbbb",
        "     bbbb            bbbb",
        "    bbbb              bbbb",
        "   bbbb   gggggggggg   bbbb",
        "  bbbb   gggggggggggg   bbbb",
        " bbbb    ggg             bbbb",
        "bbbb     ggg   gggggg     bbbb",
        "yyyy     ggg   gggggg     yyyy",
        " yyyy    ggg      ggg    yyyy",
        "  yyyy   gggggggggggg   yyyy",
        "   yyyy   gggggggggg   yyyy",
        "    yyyy              yyyy",
        "     yyyy            yyyy",
        "      yyyyyyyyyyyyyyyyyy",
        "       yyyyyyyyyyyyyyyy",
    };

    // 로고 아래에 보일 게임 이름(줄마다 sudo, make, game)과 한 줄의 글자 수
    private const int TitleWidth = 81;
    private const string TitleGap = "  ";

    private static readonly (string Sudo, string Make, string Game)[] Title =
    {
        (@"               _       ", @"                 _        ", @"                            "),
        (@" ___ _   _  __| | ___  ", @" _ __ ___   __ _| | _____ ", @"  __ _  __ _ _ __ ___   ___ "),
        (@"/ __| | | |/ _` |/ _ \ ", @"| '_ ` _ \ / _` | |/ / _ \", @" / _` |/ _` | '_ ` _ \ / _ \"),
        (@"\__ \ |_| | (_| | (_) |", @"| | | | | | (_| |   <  __/", @"| (_| | (_| | | | | | |  __/"),
        (@"|___/\__,_|\__,_|\___/ ", @"|_| |_| |_|\__,_|_|\_\___|", @" \__, |\__,_|_| |_| |_|\___|"),
        (@"                       ", @"                          ", @" |___/                      "),
    };

    // 색은 바뀌지 않으므로 한 번만 칠해 두고 씀
    private static readonly string[] PaintedLogo = PaintLogo();
    private static readonly string[] PaintedTitle = Array.ConvertAll(Title, line =>
        PaintTitle(line.Sudo, Blue) + TitleGap + PaintTitle(line.Make, Yellow) + TitleGap
        + PaintTitle(line.Game, Green));

    private static readonly string[] BootLog =
    {
        "Started Terminal Service.",
        "Mounted /home.",
        "Reached target SudoMakeGame.",
    };

    private readonly Account _account;
    private readonly ISaveStore _localStore;
    private readonly CloudSaveStore _cloudStore;

    // 불러오기가 끝나면 저장할 곳과 불러온 진행(없으면 null), 안내(없으면 빈 문자열)를 넘김
    private readonly Action<ISaveStore, SaveData, string> _onReady;

    // 게임을 끔(끌 수 없는 웹에서는 null이고 메뉴에도 보이지 않음)
    private readonly Action _onQuit;

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

    private TerminalSession _session;

    // 지금 보이는 안내와 화면을 그릴 때의 폭(폭이 바뀌면 다시 그림)
    private string _message = string.Empty;
    private int _columns;

    // 지금 입력받는 것과 회원가입 중인지 여부, 지금까지 입력한 값
    private BootStep _step;
    private bool _isSigningUp;
    private string _id = string.Empty;
    private string _password = string.Empty;

    // 기다리는 요청과 끝나면 할 일
    private Task _task;
    private Action _onTaskCompleted;

    // 회색으로 칠한 help 안내
    private static string HelpGuide => ScreenFrame.Colorize(HelpText, CostText.DimColor);

    // 회색으로 칠한 help와 문서 안내(한 줄씩)
    private static string Tutorial => $"{HelpGuide}\n{ScreenFrame.Colorize(DocsText, CostText.DimColor)}";

    // 로그인을 유지하고 있는 계정이 있는지 여부(메뉴가 달라짐)
    private bool HasLogin => _account.Id != null;

    public BootProgram(
        Account account,
        ISaveStore localStore,
        CloudSaveStore cloudStore,
        Action<ISaveStore, SaveData, string> onReady,
        Action onQuit = null)
    {
        _account = account;
        _localStore = localStore;
        _cloudStore = cloudStore;
        _onReady = onReady;
        _onQuit = onQuit;
    }

    public void Start(TerminalSession session)
    {
        _session = session;
        _session.SetStatus(Status);
        ShowMenu(MenuGuide);
    }

    public void HandleKey(Key key)
    {
        // 번호와 글자는 입력줄로 받으므로 키 하나씩은 쓰지 않음
    }

    public void HandleLine(string line)
    {
        switch (_step)
        {
            case BootStep.Menu:
                SelectMenu(line.Trim());
                break;
            case BootStep.Id:
                EnterId(line.Trim());
                break;
            case BootStep.Password:
                EnterPassword(line);
                break;
            case BootStep.PasswordCheck:
                CheckPassword(line);
                break;
        }
    }

    public void Tick(float deltaTime)
    {
        // 폭이 바뀌면 로고를 다시 가운데에 맞춤
        if (_columns != _session.Columns)
        {
            Render(_message);
        }

        if (_task == null || !_task.IsCompleted)
        {
            return;
        }

        // 다음 요청을 시작할 수 있도록 먼저 비움
        Task task = _task;
        _task = null;
        try
        {
            // 실패한 요청이면 여기서 오류가 남
            task.GetAwaiter().GetResult();
            _onTaskCompleted();
        }
        catch (Exception exception)
        {
            ShowMenu(GetErrorText(exception));
        }
    }

    public void Interrupt()
    {
        // 부팅 화면은 중단할 수 없음(TerminalManager가 막음)
    }

    private void SelectMenu(string number)
    {
        switch (number)
        {
            case FirstMenu when HasLogin:
                Load(_cloudStore);
                break;
            case FirstMenu:
                AskId(false);
                break;
            case SecondMenu when HasLogin:
                Wait("로그아웃하는 중...", _account.SignOutAsync(), () => ShowMenu("로그아웃했습니다."));
                break;
            case SecondMenu:
                AskId(true);
                break;
            case LocalMenu:
                Load(_localStore);
                break;
            case QuitMenu when _onQuit != null:
                _onQuit();
                break;
            default:
                ShowMenu($"1부터 {(_onQuit != null ? QuitMenu : LocalMenu)} 사이의 번호를 입력하세요.");
                break;
        }
    }

    private void AskId(bool isSigningUp)
    {
        _isSigningUp = isSigningUp;
        _step = BootStep.Id;
        Render(isSigningUp
            ? "영문, 숫자, 밑줄(_)로 4~20자. 빈 줄을 입력하면 메뉴로 돌아갑니다."
            : "빈 줄을 입력하면 메뉴로 돌아갑니다.");
        _session.EnableLineInput("아이디:");
    }

    private void EnterId(string id)
    {
        if (id.Length == 0)
        {
            ShowMenu(MenuGuide);
            return;
        }

        // 비밀번호까지 치기 전에 형식부터 알려 줌
        if (!Account.IsValidId(id))
        {
            ShowMenu(ServerErrorText.Get(ServerError.InvalidId));
            return;
        }

        _id = id;
        _step = BootStep.Password;
        Render(_isSigningUp
            ? "6자 이상. 비밀번호는 입력해도 화면에 보이지 않습니다."
            : "비밀번호는 입력해도 화면에 보이지 않습니다.");
        _session.EnableLineInput("비밀번호:", true);
    }

    private void EnterPassword(string password)
    {
        if (password.Length == 0)
        {
            ShowMenu(MenuGuide);
        }
        else if (_isSigningUp)
        {
            // 보이지 않게 입력하므로 잘못 친 비밀번호로 가입하지 않게 한 번 더 물어봄
            _password = password;
            _step = BootStep.PasswordCheck;
            Render("같은 비밀번호를 한 번 더 입력하세요.");
            _session.EnableLineInput("비밀번호 확인:", true);
        }
        else
        {
            Wait("로그인하는 중...", _account.SignInAsync(_id, password), () => Load(_cloudStore));
        }
    }

    private void CheckPassword(string password)
    {
        if (password != _password)
        {
            ShowMenu("비밀번호가 서로 다릅니다. 다시 가입해 주세요.");
            return;
        }

        Wait(
            "계정을 만드는 중...",
            _account.SignUpAsync(_id, password),
            () => ShowMenu("계정을 만들었습니다. 로그인하세요."));
    }

    // 고른 곳에서 진행을 불러오고 게임을 시작한다
    private void Load(ISaveStore store)
    {
        Task<SaveData> task = LoadAsync(store);
        Wait("진행 데이터를 불러오는 중...", task, () => _onReady(store, task.Result, GetNotice(store, task.Result)));
    }

    // 바로 실패하는 저장소의 오류도 다른 실패와 똑같이 안내하도록 Task에 담는다
    private static async Task<SaveData> LoadAsync(ISaveStore store)
    {
        return await store.LoadAsync();
    }

    // 셸 첫머리에 보일 안내를 만든다(help 안내는 항상 들어감)
    private string GetNotice(ISaveStore store, SaveData data)
    {
        // 저장된 진행이 없으면 처음 시작하는 것이므로 문서도 함께 알려 줌
        string guide = data == null ? Tutorial : HelpGuide;

        // 진행에 관해 알려야 하는 일이 있으면 윗줄에 붙임
        if (store.HasOutdatedSave)
        {
            return $"{OutdatedText}\n{guide}";
        }

        if (store == _cloudStore && _cloudStore.HasDiscardedPending)
        {
            return $"{DiscardedText}\n{guide}";
        }

        return guide;
    }

    // 입력을 막고 요청이 끝나기를 기다린다
    private void Wait(string message, Task task, Action onCompleted)
    {
        _password = string.Empty;
        _step = BootStep.Waiting;
        _task = task;
        _onTaskCompleted = onCompleted;
        Render(message);
        _session.DisableLineInput();
    }

    private void ShowMenu(string message)
    {
        _password = string.Empty;
        _step = BootStep.Menu;
        Render(message);
        _session.EnableLineInput(MenuPrompt);
    }

    // 로고와 부팅 로그, 메뉴를 그리고 아래에 안내 한 줄을 붙인다
    private void Render(string message)
    {
        _message = message;
        _columns = _session.Columns;
        _lines.Clear();

        // 로고를 가로 가운데에 놓음
        string indent = new(' ', Mathf.Max(0, (_columns - LogoWidth) / 2));
        foreach (string line in PaintedLogo)
        {
            _lines.Add(indent + line);
        }

        // 로고 아래에 게임 이름을 단어마다 다른 색으로 놓음
        _lines.Add(string.Empty);
        indent = new string(' ', Mathf.Max(0, (_columns - TitleWidth) / 2));
        foreach (string line in PaintedTitle)
        {
            _lines.Add(indent + line);
        }

        _lines.Add(string.Empty);
        foreach (string line in BootLog)
        {
            _lines.Add($"[  <color={SuccessColor}>OK</color>  ] {line}");
        }

        // 로그인을 유지하고 있으면 아이디와 비밀번호를 묻지 않고 이어서 시작
        _lines.Add(string.Empty);
        _lines.Add(HasLogin ? $" 1. 이어하기 (<noparse>{_account.Id}</noparse>)" : " 1. 로그인");
        _lines.Add(HasLogin ? " 2. 로그아웃" : " 2. 회원가입");
        _lines.Add(" 3. 로컬");
        if (_onQuit != null)
        {
            _lines.Add(" 4. 게임 종료");
        }

        _lines.Add(string.Empty);
        _lines.Add(message);
        _session.SetScreen(_lines);
    }

    // 로고의 글자를 색에 맞는 #으로 바꾸고 왼쪽 위에서 오른쪽 아래로 진해지게 칠한다
    private static string[] PaintLogo()
    {
        string[] painted = new string[Logo.Length];
        StringBuilder builder = new();
        for (int row = 0; row < Logo.Length; row++)
        {
            builder.Clear();
            for (int column = 0; column < Logo[row].Length; column++)
            {
                // 로고 전체에서 이 글자가 있는 대각선 위치(0~1)
                float position = LogoHorizontalRatio * column / (LogoWidth - 1)
                    + (1f - LogoHorizontalRatio) * row / (Logo.Length - 1);
                switch (Logo[row][column])
                {
                    case 'b':
                        Blue.Append(builder, '#', position);
                        break;
                    case 'y':
                        Yellow.Append(builder, '#', position);
                        break;
                    case 'g':
                        // G는 가운데에만 있으므로 그 안에서 색이 끝까지 바뀌게 함
                        Green.Append(builder, '#', Mathf.InverseLerp(LetterStart, LetterEnd, position));
                        break;
                    default:
                        builder.Append(' ');
                        break;
                }
            }

            painted[row] = builder.ToString();
        }

        return painted;
    }

    // 게임 이름의 한 단어를 왼쪽에서 오른쪽으로 진해지게 칠한다
    private static string PaintTitle(string text, TextGradient gradient)
    {
        StringBuilder builder = new();
        for (int i = 0; i < text.Length; i++)
        {
            gradient.Append(builder, text[i], (float)i / (text.Length - 1));
        }

        return builder.ToString();
    }

    // 실패한 이유를 한 줄로 바꾼다(예상하지 못한 오류는 콘솔에도 남김)
    private static string GetErrorText(Exception exception)
    {
        switch (exception)
        {
            case SaveDataException:
                return exception.Message;
            case ServerException { Error: not ServerError.Unknown } server:
                return ServerErrorText.Get(server.Error);
            default:
                Debug.LogException(exception);
                return ServerErrorText.Get(ServerError.Unknown);
        }
    }
}
