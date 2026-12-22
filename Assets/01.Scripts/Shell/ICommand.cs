using System.Collections.Generic;

// 셸에서 이름으로 실행하는 명령어
public interface ICommand
{
    // 입력할 때 쓰는 이름(예: help)
    string Name { get; }

    // help에 보여 줄 사용법(예: cd <폴더>)
    string Usage { get; }

    // help에 보여 줄 설명
    string Description { get; }

    // 명령어 이름을 뺀 인자로 실행한다
    void Execute(TerminalSession session, IReadOnlyList<string> args);
}
