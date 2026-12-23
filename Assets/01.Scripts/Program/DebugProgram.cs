using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 명령어로 버그를 확인하고 타이핑으로 고치는 프로그램
public class DebugProgram : IProgram
{
    // 화면에 남기는 최대 줄 수(좁은 화면에서 버그 100개가 두 줄씩 보여도 남는 양)
    private const int MaxLines = 260;

    private const string Prompt = "(debug)";
    private const string InfoCommand = "info";
    private const string BugsArgument = "bugs";
    private const string FixCommand = "fix";
    private const string WontfixCommand = "wontfix";

    private static readonly char[] Separators = { ' ', '\t' };

    private readonly GameState _state;
    private readonly BugFixer _fixer;
    private readonly DebugScreen _screen;

    // 명령어와 결과가 쌓이는 줄, 화면에 그릴 줄, 이번에 받은 보상
    private readonly List<string> _lines = new();
    private readonly List<string> _screenLines = new();
    private readonly List<ResourceAmount> _rewards = new();

    private TerminalSession _session;

    // 고치는 중인 버그(명령어를 받는 중이면 null)와 화면에 보이는 진행량
    private Bug _bug;
    private double _shownProgress;

    // 수정 화면 아래에 보이는 안내
    private string _fixMessage = string.Empty;

    // 수정이 끝나 Enter를 기다리는 중인지 여부
    private bool _isWaitingEnter;

    // 상태 줄에 표시 중인 버그 수(표시하기 전에는 -1)
    private int _shownBugs = -1;

    public DebugProgram(GameState state)
    {
        _state = state;
        _fixer = new BugFixer(state);
        _screen = new DebugScreen(state);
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
        if (_isWaitingEnter)
        {
            if (key == Key.Enter || key == Key.NumpadEnter)
            {
                _bug = null;
                ShowPrompt();
            }

            return;
        }

        // 다른 곳에서 먼저 없어진 버그는 고칠 수 없음
        if (_bug.State != BugState.Open)
        {
            FinishFix(GetClosedMessage(_bug));
            return;
        }

        if (_fixer.Type(_bug, _rewards))
        {
            FinishFix(DebugScreen.FormatFixed(_state, _bug, _rewards));
            return;
        }

        ShowFix("아무 키나 눌러 고치세요.");
    }

    public void HandleLine(string line)
    {
        string[] tokens = line.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return;
        }

        // 입력한 명령어를 남기고 실행(fix가 시작되면 수정 화면이 보임)
        _lines.Add($"{Prompt} <noparse>{line}</noparse>");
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

        if (_bug == null || _isWaitingEnter)
        {
            return;
        }

        // 다른 pane의 빌드에 들어갔거나 다른 곳에서 고쳤으면 중단
        if (_bug.State != BugState.Open)
        {
            FinishFix(GetClosedMessage(_bug));
        }
        else if (_bug.FixProgress != _shownProgress)
        {
            ShowFix("아무 키나 눌러 고치세요.");
        }
    }

    public void Interrupt()
    {
        // 진행량은 버그에 남으므로 정리할 것이 없음
    }

    // 명령어를 이름과 인자에 맞게 실행한다
    private void Execute(string[] tokens)
    {
        if (tokens.Length == 2 && tokens[0] == InfoCommand && tokens[1] == BugsArgument)
        {
            AddBugs();
            return;
        }

        if (tokens[0] != FixCommand && tokens[0] != WontfixCommand)
        {
            _lines.Add($"알 수 없는 명령어입니다: <noparse>{string.Join(" ", tokens)}</noparse>");
            return;
        }

        // fix와 wontfix는 ID가 하나 필요(#을 붙여도 됨)
        if (tokens.Length != 2 || !int.TryParse(tokens[1].TrimStart('#'), out int id))
        {
            _lines.Add($"<noparse>사용법: {tokens[0]} <id></noparse>");
            return;
        }

        Bug bug = _state.Bugs.Find(id);
        if (bug == null)
        {
            _lines.Add($"#{id} 버그가 없습니다.");
        }
        else if (tokens[0] == FixCommand)
        {
            StartFix(bug);
        }
        else
        {
            Wontfix(bug);
        }
    }

    // 남아 있는 버그를 모두 넣는다
    private void AddBugs()
    {
        if (_state.Bugs.Items.Count == 0)
        {
            _lines.Add("남은 버그가 없습니다.");
            return;
        }

        _screen.AddBugs(_lines, _state.Bugs.Items, _session.Columns);
    }

    // 버그를 기능이라고 선언하고 결과를 넣는다
    private void Wontfix(Bug bug)
    {
        if (_fixer.TryWontfix(bug, out double ideas))
        {
            _lines.Add($"#{bug.Id} 버그가 아니라 기능입니다.");
            _lines.Add($"{ResourceText.FormatReward(_state.GetResource(ResourceType.Idea), ideas)}"
                + $"  다음 배포 팬 {BugText.FormatFanLoss(_state.WontfixFanMultiplier)}");
            return;
        }

        // 쓸 수 없는 이유를 알려 줌
        _lines.Add(_state.HasKnowledge(KnowledgeType.IssueTracker)
            ? $"{BugText.GetSeverityName(bug.Severity)} 버그는 넘길 수 없습니다. (upgrade 버그 분류 필요)"
            : "아직 쓸 수 없습니다. (learn 이슈 트래커 필요)");
    }

    // 수정 화면으로 바꾸고 키를 받기 시작한다
    private void StartFix(Bug bug)
    {
        _bug = bug;
        _isWaitingEnter = false;
        _session.DisableLineInput();
        ShowFix("아무 키나 눌러 고치세요.");
    }

    // 수정이 끝난 결과를 보이고 Enter를 기다린다
    private void FinishFix(string result)
    {
        _isWaitingEnter = true;
        _lines.Add(result);
        ShowFix($"{result}\nEnter를 누르면 돌아갑니다.");
        RefreshStatus();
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

    private void ShowLines()
    {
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

    // 고치는 중에 버그가 없어진 이유를 만든다
    private static string GetClosedMessage(Bug bug)
    {
        return bug.State switch
        {
            BugState.Shipped => $"#{bug.Id} 이미 출시됨",
            BugState.Wontfix => $"#{bug.Id} 이미 wontfix로 넘김",
            _ => $"#{bug.Id} 이미 고쳐짐",
        };
    }
}
