using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 터미널 세션 정보
public class TerminalSession
{
    private const int MaxOutputLines = 500;
    private const int DefaultColumns = 80;
    private const int DefaultRows = 40;

    // 프로그램 화면에 공지를 보이는 시간(초)과 셸 출력에 남길 공지의 색
    private const float NoticeSeconds = 5f;
    private const string NoticeColor = "#E3B341";

    // 출력 내용이 바뀌었을 때 알림
    public event Action OutputChanged;

    // 현재 폴더가 바뀌었을 때 알림(프롬프트 갱신)
    public event Action DirectoryChanged;

    // 프로그램이 시작·종료되거나 입력줄이 켜지고 꺼졌을 때 알림
    public event Action ProgramChanged;

    // 프로그램 상태 줄의 정보가 바뀌었을 때 알림
    public event Action StatusChanged;

    // 상태 줄 아랫줄의 공지가 바뀌거나 사라졌을 때 알림
    public event Action NoticeChanged;

    // 커서 자리에 얻은 양을 띄워야 할 때 알림(글자, 크리티컬 여부, 크리티컬의 세기 0~1)
    public event Action<string, bool, float> PopupRequested;

    // 화면을 흔들어야 할 때 알림(거리, 초)
    public event Action<float, float> ShakeRequested;

    // 현재 실행중인 프로그램(없으면 셸)
    public IProgram CurrentProgram { get; private set; }

    // 셸에서 실행한 게임 프로그램의 이름(셸이거나 sudo, unzip처럼 명령어가 띄운 화면이면 null)
    public string ProgramName { get; private set; }

    // 프로그램이 실행 중인지 여부
    public bool IsProgramRunning => CurrentProgram != null;

    // 프로그램이 입력줄로 한 줄 입력을 받는 중인지 여부
    public bool IsLineInputEnabled { get; private set; }

    // 입력줄에 친 글자를 화면에 보이지 않을지 여부(비밀번호)
    public bool IsLineInputSecret { get; private set; }

    // 프로그램 입력줄 앞에 보일 프롬프트(예: (gdb))
    public string LineInputPrompt { get; private set; } = string.Empty;

    // 프로그램 화면 맨 아래 상태 줄에 보일 정보(예: 코드 0)
    public string StatusText { get; private set; } = string.Empty;

    // 프로그램 실행 중 상태 줄 아랫줄에 보일 공지(없으면 빈 글자)
    public string NoticeText { get; private set; } = string.Empty;

    // 한 줄에 들어가는 영문 글자 수(pane 크기가 바뀌면 갱신)
    public int Columns { get; set; } = DefaultColumns;

    // 스크롤 없이 한 화면에 보이는 줄 수(pane 크기가 바뀌면 갱신)
    public int Rows { get; set; } = DefaultRows;

    // 프로그램이 그린 화면 줄 목록(셸 출력과 따로 보관)
    public IReadOnlyList<string> ScreenLines => _screenLines;

    // 파일을 찾을 가상 파일 시스템(모든 세션이 공유)
    public VirtualFileSystem FileSystem { get; }

    // 현재 폴더(새 pane은 루트에서 시작)
    public VirtualFile CurrentDirectory { get; private set; }

    // 프롬프트에 보일 현재 경로(예: ~/docs)
    public string CurrentPath => FileSystem.GetPath(CurrentDirectory);

    // 프롬프트와 sudo에 보일 이름(로그인했으면 아이디, 로컬이면 user)
    public string UserName => _shell.UserName;

    // 출력된 줄 목록(오래된 줄부터)
    public IReadOnlyCollection<string> OutputLines => _outputLines;

    // 아웃풋
    private readonly Queue<string> _outputLines = new();

    // 프로그램 화면
    private readonly List<string> _screenLines = new();

    // 사용한 명령어
    private readonly List<string> _commandHistory = new();
    private int _historyIndex;

    // 기록을 탐색하기 전에 입력하던 줄(↓로 끝까지 내려오면 되돌림)
    private string _draftLine = string.Empty;

    // 공지가 사라지기까지 남은 시간(초)
    private float _noticeSeconds;

    // 명령어를 해석하고 실행하는 셸(모든 세션이 공유)
    private readonly CommandShell _shell;

    public TerminalSession(CommandShell shell, VirtualFileSystem fileSystem)
    {
        _shell = shell;
        FileSystem = fileSystem;
        CurrentDirectory = fileSystem.Root;
    }

    // 아웃풋 추가
    public void AppendOutput(string line)
    {
        // 줄 추가 후 변경 알림
        EnqueueLine(line);
        OutputChanged?.Invoke();
    }

    // 여러 줄을 한 번에 추가한다(화면은 한 번만 갱신)
    public void AppendOutputLines(IEnumerable<string> lines)
    {
        // 모든 줄 추가 후 변경 알림
        foreach (string line in lines)
        {
            EnqueueLine(line);
        }

        OutputChanged?.Invoke();
    }

    // 입력한 한 줄을 실행한다(프로그램 실행 중이면 프로그램 입력줄로 전달)
    public void Submit(string commandLine)
    {
        // 프로그램 실행 중에는 셸 명령어를 받지 않음
        if (IsProgramRunning)
        {
            if (IsLineInputEnabled)
            {
                CurrentProgram.HandleLine(commandLine);
            }

            return;
        }

        // 빈 줄이 아니면 명령어 기록에 추가
        if (!string.IsNullOrWhiteSpace(commandLine))
        {
            _commandHistory.Add(commandLine);
        }

        // 기록 탐색 위치를 맨 끝(새 입력)으로 되돌림
        _historyIndex = _commandHistory.Count;

        // 셸에서 명령어 실행
        _shell.Execute(this, commandLine);
    }

    // 한 단계 이전 명령어를 돌려준다(더 없으면 입력 중인 줄 그대로)
    public string GetPreviousCommand(string currentLine)
    {
        if (_historyIndex == 0)
        {
            return currentLine;
        }

        // 탐색을 시작할 때 입력하던 줄을 보관
        if (_historyIndex == _commandHistory.Count)
        {
            _draftLine = currentLine;
        }

        _historyIndex--;
        return _commandHistory[_historyIndex];
    }

    // 한 단계 다음 명령어를 돌려준다(마지막 다음은 탐색 전에 입력하던 줄)
    public string GetNextCommand(string currentLine)
    {
        // 탐색 중이 아니면 입력 중인 줄 그대로
        if (_historyIndex == _commandHistory.Count)
        {
            return currentLine;
        }

        _historyIndex++;
        return _historyIndex == _commandHistory.Count ? _draftLine : _commandHistory[_historyIndex];
    }

    // 캐럿 앞의 글자를 자동 완성해 채울 글자를 돌려주고 후보를 목록에 담는다
    public string Complete(string textBeforeCaret, List<string> candidates)
    {
        return _shell.Complete(this, textBeforeCaret, candidates);
    }

    // 키 하나를 실행 중인 프로그램에 전달한다(입력줄을 켠 동안에는 입력창이 받음)
    public void HandleKey(Key key)
    {
        if (IsProgramRunning && !IsLineInputEnabled)
        {
            CurrentProgram.HandleKey(key);
        }
    }

    // ↑, ↓를 누르고 있을 때 고른 항목을 옮긴다(code처럼 키를 세는 프로그램에는 전달하지 않음)
    public void RepeatSelection(int direction)
    {
        if (CurrentProgram is ISelectionProgram program)
        {
            program.MoveSelection(direction);
        }
    }

    // 실행 중인 프로그램에 흐른 시간을 전달하고, 시간이 다 된 공지를 지운다
    public void Tick(float deltaTime)
    {
        CurrentProgram?.Tick(deltaTime);
        if (_noticeSeconds > 0f)
        {
            _noticeSeconds -= deltaTime;
            if (_noticeSeconds <= 0f)
            {
                SetNotice(string.Empty, 0f);
            }
        }
    }

    // 게임에서 생긴 일을 알린다(셸이면 출력에 한 줄, 프로그램 실행 중이면 상태 줄 아랫줄에 잠시)
    public void ShowNotice(string text)
    {
        if (IsProgramRunning)
        {
            SetNotice(text, NoticeSeconds);
        }
        else
        {
            AppendOutput($"<color={NoticeColor}><noparse>{text}</noparse></color>");
        }
    }

    // 공지와 남은 시간을 바꾸고 알린다
    private void SetNotice(string text, float seconds)
    {
        NoticeText = text;
        _noticeSeconds = seconds;
        NoticeChanged?.Invoke();
    }

    // 저장할 때 켜져 있던 프로그램을 이름으로 다시 실행한다(아직 없는 프로그램이면 셸 그대로)
    public void ReopenProgram(string name)
    {
        _shell.OpenProgram(this, name);
    }

    // 프로그램을 실행해 pane 화면을 넘긴다(name은 실행 파일로 실행한 게임 프로그램만 넣음)
    public void StartProgram(IProgram program, string name = null)
    {
        // 빈 프로그램 화면으로 전환
        CurrentProgram = program;
        ProgramName = name;
        _screenLines.Clear();
        StatusText = string.Empty;
        ClearNotice();
        IsLineInputEnabled = false;
        IsLineInputSecret = false;
        ProgramChanged?.Invoke();

        // 프로그램이 첫 화면을 그림
        program.Start(this);
    }

    // 프로그램을 끝내고 셸로 돌아온다(실행 전 셸 출력이 다시 보임)
    public void ExitProgram()
    {
        if (!IsProgramRunning)
        {
            return;
        }

        // 프로그램 상태를 지우고 셸 화면으로 전환
        CurrentProgram = null;
        ProgramName = null;
        _screenLines.Clear();
        StatusText = string.Empty;
        ClearNotice();
        IsLineInputEnabled = false;
        IsLineInputSecret = false;
        ProgramChanged?.Invoke();
    }

    // 실행 중인 프로그램을 중단한다(Ctrl+X, pane 닫기)
    public void InterruptProgram()
    {
        if (!IsProgramRunning)
        {
            return;
        }

        // 프로그램이 정리한 뒤 셸로 돌아옴
        CurrentProgram.Interrupt();
        ExitProgram();
    }

    // 프로그램 화면을 통째로 바꾼다
    public void SetScreen(IEnumerable<string> lines)
    {
        _screenLines.Clear();
        _screenLines.AddRange(lines);
        OutputChanged?.Invoke();
    }

    // 프로그램 화면의 커서 자리에 얻은 양을 잠깐 띄운다
    public void ShowPopup(string text, bool isCritical, float strength = 0f)
    {
        PopupRequested?.Invoke(text, isCritical, strength);
    }

    // 이 pane의 출력을 잠깐 흔든다
    public void Shake(float distance, float seconds)
    {
        ShakeRequested?.Invoke(distance, seconds);
    }

    // 프로그램 상태 줄의 정보를 바꾼다(종료 안내는 pane이 항상 표시)
    public void SetStatus(string text)
    {
        StatusText = text;
        StatusChanged?.Invoke();
    }

    // 프로그램 입력줄을 켠다(Enter로 받은 줄은 HandleLine으로 전달, isSecret이면 친 글자를 숨김)
    public void EnableLineInput(string prompt, bool isSecret = false)
    {
        IsLineInputEnabled = true;
        IsLineInputSecret = isSecret;
        LineInputPrompt = prompt;
        ProgramChanged?.Invoke();
    }

    // 프로그램 입력줄을 끈다(다시 키 하나씩 받음)
    public void DisableLineInput()
    {
        IsLineInputEnabled = false;
        IsLineInputSecret = false;
        ProgramChanged?.Invoke();
    }

    // 현재 폴더를 바꾼다
    public void ChangeDirectory(VirtualFile directory)
    {
        CurrentDirectory = directory;
        DirectoryChanged?.Invoke();
    }

    // 출력을 모두 지운다
    public void ClearOutput()
    {
        _outputLines.Clear();
        OutputChanged?.Invoke();
    }

    // 화면이 바뀔 때 이전 화면의 공지를 지운다(ProgramChanged로 다시 그리므로 따로 알리지 않음)
    private void ClearNotice()
    {
        NoticeText = string.Empty;
        _noticeSeconds = 0f;
    }

    // 버퍼에 줄 하나를 넣고 제한을 넘은 오래된 줄을 지운다
    private void EnqueueLine(string line)
    {
        _outputLines.Enqueue(line);
        while (_outputLines.Count > MaxOutputLines)
        {
            _outputLines.Dequeue();
        }
    }
}
