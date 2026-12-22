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

    // 현재 경로(새 pane은 루트에서 시작)
    public string CurrentPath { get; private set; } = "~";

    // 출력된 줄 목록(오래된 줄부터)
    public IReadOnlyCollection<string> OutputLines => _outputLines;

    // 아웃풋
    private readonly Queue<string> _outputLines = new();

    // 사용한 명령어
    private readonly List<string> _commandHistory = new();
    private int _historyIndex;

    // TODO: 다음 분할 방향 flag 필요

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
}
