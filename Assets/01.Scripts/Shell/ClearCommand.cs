using System.Collections.Generic;

// 화면의 출력을 모두 지우는 명령어
public class ClearCommand : ICommand
{
    public string Name => "clear";
    public string Usage => "clear";
    public string Description => "화면 지우기";

    public void Execute(TerminalSession session, IReadOnlyList<string> args)
    {
        session.ClearOutput();
    }
}
