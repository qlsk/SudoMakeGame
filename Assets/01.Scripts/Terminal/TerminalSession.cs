using System;
using System.Collections.Generic;

// 터미널 세션 정보
public class TerminalSession
{
    private const int MaxOutputLines = 500;

    // 출력 내용이 바뀌었을 때 알림
    public event Action OutputChanged;

    // 현재 실행중인 프로그램
    public IProgram CurrentProgram { get; private set; }

    // 파일을 찾을 가상 파일 시스템(모든 세션이 공유)
    public VirtualFileSystem FileSystem { get; }

    // 현재 폴더(새 pane은 루트에서 시작)
    public VirtualFile CurrentDirectory { get; private set; }

    // 프롬프트에 보일 현재 경로(예: ~/docs)
    public string CurrentPath => FileSystem.GetPath(CurrentDirectory);

    // 출력된 줄 목록(오래된 줄부터)
    public IReadOnlyCollection<string> OutputLines => _outputLines;

    // 아웃풋
    private readonly Queue<string> _outputLines = new();

    // 사용한 명령어
    private readonly List<string> _commandHistory = new();
    private int _historyIndex;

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
        // 줄 추가
        _outputLines.Enqueue(line);

        // 버퍼 제한을 넘은 오래된 줄 제거
        while (_outputLines.Count > MaxOutputLines)
        {
            _outputLines.Dequeue();
        }

        // 변경 알림
        OutputChanged?.Invoke();
    }

    // 입력한 명령어 한 줄을 기록하고 실행한다
    public void Submit(string commandLine)
    {
        // 빈 줄이 아니면 명령어 기록에 추가
        if (!string.IsNullOrWhiteSpace(commandLine))
        {
            _commandHistory.Add(commandLine);
        }

        // 기록 탐색 위치를 맨 끝(새 입력)으로 되돌림
        _historyIndex = _commandHistory.Count;

        // TODO: 프로그램 실행 중에는 셸 명령어를 받지 않고 키 입력을 프로그램이 처리

        // 셸에서 명령어 실행
        _shell.Execute(this, commandLine);
    }

    // 출력을 모두 지운다
    public void ClearOutput()
    {
        _outputLines.Clear();
        OutputChanged?.Invoke();
    }
}
