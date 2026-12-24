using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 명령어로 버그를 확인하고 타이핑으로 고치는 프로그램
public class DebugProgram : IProgram, IFlowProgram
{
    // 화면에 남기는 최대 줄 수(좁은 화면에서 버그 100개가 두 줄씩 보여도 남는 양)
    private const int MaxLines = 260;

    private const string Prompt = "(debug)";
    private const string InfoCommand = "info";
    private const string BugsArgument = "bugs";
    private const string FixCommand = "fix";

    // 수정 화면 아래에 보이는 조작 안내
    private const string TypingGuide = "아무 키나 눌러 고치세요.";
    private const string ReturnGuide = "Enter를 누르면 돌아갑니다.";
    private const string WaitingGuide = "새 버그를 기다리는 중입니다.";

    private static readonly char[] Separators = { ' ', '\t' };

    private readonly GameState _state;
    private readonly BugFixer _fixer;
    private readonly DebugScreen _screen = new();

    // 쌓인 명령어와 결과(버그 목록은 폭에 맞춰 다시 그리도록 줄 대신 버그를 담음)
    private readonly List<(string Text, List<Bug> Bugs)> _log = new();

    // 지금 폭에 맞춘 결과와 화면에 그릴 줄, 결과 하나를 줄로 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();
    private readonly List<string> _screenLines = new();
    private readonly List<string> _entryLines = new();

    private TerminalSession _session;

    // 고치는 중인 버그(명령어를 받는 중이면 null)와 화면에 보이는 진행량
    private Bug _bug;
    private double _shownProgress;

    // 수정 화면 아래에 보이는 안내
    private string _fixMessage = string.Empty;

    // 수정이 끝나 Enter를 기다리는 중인지 여부
    private bool _isWaitingEnter;

    // 다음 버그로 이어진 뒤 첫 키를 기다리는 중인지 여부(이때는 Enter로 돌아갈 수 있음)
    private bool _isNextReady;

    // 다음 버그를 기다리거나 고치는 동안 남겨 두는 앞 버그의 결과(없으면 빈 문자열)
    private string _lastResult = string.Empty;

    // 상태 줄에 표시 중인 버그 수(표시하기 전에는 -1)
    private int _shownBugs = -1;

    // 버그를 고치는 동안 치는 키만 몰입을 채움
    public bool FillsFlow => _bug != null;

    public DebugProgram(GameState state)
    {
        _state = state;
        _fixer = new BugFixer(state);
    }

    public void Start(TerminalSession session)
    {
        // 쓸 수 있는 명령어를 알려 주고 입력을 받음
        _session = session;
        ShowPrompt();
        RefreshStatus();
    }

    public void HandleKey(Key key)
    {
        // 명령어는 입력줄로 받으므로 수정 화면에서만 키를 씀
        if (_bug == null)
        {
            return;
        }

        // 고치던 손으로 명령어 입력줄에 글자가 들어가지 않게 Enter를 눌러야 돌아감
        bool isEnter = key == Key.Enter || key == Key.NumpadEnter;
        if (isEnter && (_isWaitingEnter || _isNextReady))
        {
            SetBug(null);
            ShowPrompt();
            return;
        }

        if (_isWaitingEnter)
        {
            return;
        }

        // 다음 버그를 치기 시작하면 Enter도 고치는 키가 됨
        _isNextReady = false;

        // 다른 곳에서 먼저 없어진 버그는 고칠 수 없음
        if (_bug.State != BugState.Open)
        {
            FinishFix(GetClosedMessage(_bug));
            return;
        }

        if (_fixer.Type(_bug, out double reward))
        {
            FinishFix(DebugScreen.FormatFixed(_bug, reward));
            return;
        }

        ShowTyping();
    }

    public void HandleLine(string line)
    {
        string[] tokens = line.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return;
        }

        // 입력한 명령어를 남기고 실행(fix가 시작되면 수정 화면이 보임)
        AddLog($"{Prompt} <noparse>{line}</noparse>");
        Execute(tokens);
        if (_bug == null)
        {
            ShowLines();
        }

        RefreshStatus();
    }

    public void Tick(float deltaTime)
    {
        RefreshStatus();

        // pane 크기가 달라졌으면 상자를 새 폭에 맞춰 다시 그림
        if (!_screen.HasSameSize(_session.Columns, _session.Rows))
        {
            if (_bug == null)
            {
                ShowLines();
            }
            else
            {
                ShowFix(_fixMessage);
            }
        }

        if (_bug == null)
        {
            return;
        }

        // 다 고치고 기다리는 동안 새 버그가 생기면 이어서 고침
        if (_isWaitingEnter)
        {
            Bug next = _fixer.FindNext();
            if (next != null)
            {
                StartFix(next, _lastResult);
            }

            return;
        }

        // 다른 pane에서 먼저 고쳤으면 중단
        if (_bug.State != BugState.Open)
        {
            FinishFix(GetClosedMessage(_bug));
        }
        else if (_bug.FixProgress != _shownProgress)
        {
            ShowTyping();
        }
    }

    public void Interrupt()
    {
        // 진행량은 버그에 남고, 다른 화면에서 친 키로는 더 고치지 않음
        SetBug(null);
    }

    // 명령어를 이름과 인자에 맞게 실행한다
    private void Execute(string[] tokens)
    {
        if (tokens.Length == 2 && tokens[0] == InfoCommand && tokens[1] == BugsArgument)
        {
            AddBugs();
            return;
        }

        if (tokens[0] != FixCommand)
        {
            AddLog($"알 수 없는 명령어입니다: <noparse>{string.Join(" ", tokens)}</noparse>");
            return;
        }

        // fix는 ID가 하나 필요(#을 붙여도 됨)
        if (tokens.Length != 2 || !int.TryParse(tokens[1].TrimStart('#'), out int id))
        {
            AddLog($"<noparse>사용법: {FixCommand} <id></noparse>");
            return;
        }

        Bug bug = _state.Bugs.Find(id);
        if (bug == null)
        {
            AddLog($"#{id} 버그가 없습니다.");
        }
        else
        {
            StartFix(bug);
        }
    }

    // 남아 있는 버그를 모두 넣는다
    private void AddBugs()
    {
        if (_state.Bugs.Items.Count == 0)
        {
            AddLog("남은 버그가 없습니다.");
            return;
        }

        // 나중에 고쳐도 출력했을 때의 목록이 남도록 복사함
        AddLog(string.Empty, new List<Bug>(_state.Bugs.Items));
    }

    // 고치는 버그를 바꾸고, 다른 화면에서 친 키도 그 버그를 고치게 한다(그만 고치면 null)
    private void SetBug(Bug bug)
    {
        _state.SideFixer.Remove(_bug);
        _bug = bug;
        if (bug != null)
        {
            _state.SideFixer.Add(bug);
        }
    }

    // 수정 화면으로 바꾸고 키를 받기 시작한다(다른 버그에 이어서 고치면 그 결과를 함께 받음)
    private void StartFix(Bug bug, string lastResult = "")
    {
        SetBug(bug);
        _lastResult = lastResult;
        _isNextReady = lastResult.Length > 0;
        _isWaitingEnter = false;
        _session.DisableLineInput();
        ShowTyping();
    }

    // 수정이 끝난 결과를 보이고, 이어서 고칠 버그가 있으면 시작하고 없으면 Enter를 기다린다
    private void FinishFix(string result)
    {
        AddLog(result);
        Bug next = _fixer.FindNext();
        if (next != null)
        {
            StartFix(next, result);
        }
        else
        {
            _isWaitingEnter = true;
            _lastResult = result;
            ShowFix(_fixer.CanContinue
                ? $"{result}\n{WaitingGuide}\n{ReturnGuide}"
                : $"{result}\n{ReturnGuide}");
        }

        RefreshStatus();
    }

    // 타이핑해서 고치는 화면을 안내와 함께 그린다
    private void ShowTyping()
    {
        string message = _lastResult.Length > 0 ? $"{_lastResult}\n{TypingGuide}" : TypingGuide;
        ShowFix(_isNextReady ? $"{message}\n{ReturnGuide}" : message);
    }

    // 고치는 버그와 진행 막대, 안내를 그린다
    private void ShowFix(string message)
    {
        _shownProgress = _bug.FixProgress;
        _fixMessage = message;
        _screen.BuildFix(_screenLines, _session.Columns, _session.Rows, _bug, message);
        _session.SetScreen(_screenLines);
    }

    // 지금까지의 명령어와 결과를 보이고 명령어를 입력받는다
    private void ShowPrompt()
    {
        _session.EnableLineInput(Prompt);
        ShowLines();
    }

    // 명령어나 결과를 쌓고, 화면에 보일 수 없을 만큼 오래된 것은 지운다
    private void AddLog(string text, List<Bug> bugs = null)
    {
        _log.Add((text, bugs));
        if (_log.Count > MaxLines)
        {
            _log.RemoveAt(0);
        }
    }

    private void ShowLines()
    {
        // 최근 결과부터 지금 폭에 맞춰 줄로 만들고, 제한을 채우면 멈춤
        _lines.Clear();
        for (int i = _log.Count - 1; i >= 0 && _lines.Count < MaxLines; i--)
        {
            _entryLines.Clear();
            if (_log[i].Bugs == null)
            {
                _entryLines.Add(_log[i].Text);
            }
            else
            {
                _screen.AddBugs(_entryLines, _log[i].Bugs, _session.Columns);
            }

            _lines.InsertRange(0, _entryLines);
        }

        // 제한을 넘은 오래된 줄은 지움
        if (_lines.Count > MaxLines)
        {
            _lines.RemoveRange(0, _lines.Count - MaxLines);
        }

        _screen.BuildPrompt(_screenLines, _session.Columns, _session.Rows, _lines);
        _session.SetScreen(_screenLines);
    }

    // 버그 수가 바뀌었을 때만 상태 줄을 다시 그린다
    private void RefreshStatus()
    {
        int count = _state.Bugs.Items.Count;
        if (count != _shownBugs)
        {
            _shownBugs = count;
            _session.SetStatus($"버그 {count}");
        }
    }

    // 고치는 중에 버그가 없어진 이유를 만든다(멀티태스킹으로 고쳤으면 직접 고친 것처럼 받은 코드를 보임)
    private static string GetClosedMessage(Bug bug)
    {
        return bug.SideReward > 0d ? DebugScreen.FormatFixed(bug, bug.SideReward) : $"#{bug.Id} 이미 고쳐짐";
    }
}
