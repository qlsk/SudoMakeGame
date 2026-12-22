using System.Collections.Generic;

// 터미널 세션 정보
public class TerminalSession
{
    private const int MaxOutputLines = 500;
    // 현재 실행중인 프로그램
    public IProgram CurrentProgram { get; private set; }

    // 아웃풋
    private readonly Queue<string> _outputLines = new();

    // 사용한 명령어
    private readonly List<string> _commandHistory = new();
    private int _historyIndex;

    // TODO: 다음 분할 방향 flag 필요
}
