using System.Collections.Generic;

// 관리자 암호로 최종 게임을 빌드하는 명령어(sudo make game만 받음)
public class SudoCommand : ICommand
{
    private const string MakeCommand = "make";
    private const string GameTarget = "game";

    private readonly GameState _state;

    public string Name => "sudo";
    public string Usage => "sudo make game";
    public string Description => "관리자 권한으로 최종 게임 빌드";

    public SudoCommand(GameState state)
    {
        _state = state;
    }

    public void Execute(TerminalSession session, IReadOnlyList<string> args)
    {
        // 실행할 명령어가 없으면 사용법 안내
        if (args.Count == 0)
        {
            session.AppendOutput($"usage: {Usage}");
            return;
        }

        // make 말고는 관리자 권한으로 실행할 명령어가 없음
        if (args[0] != MakeCommand)
        {
            session.AppendOutput($"sudo: <noparse>{args[0]}</noparse>: command not found");
            return;
        }

        // make의 대상은 game 하나뿐
        if (args.Count == 1)
        {
            session.AppendOutput("make: *** No targets specified and no makefile found.  Stop.");
            return;
        }

        if (args[1] != GameTarget || args.Count > 2)
        {
            string target = args[1] != GameTarget ? args[1] : args[2];
            session.AppendOutput($"make: *** No rule to make target '<noparse>{target}</noparse>'.  Stop.");
            return;
        }

        // 관리자 암호를 입력받음
        session.StartProgram(new SudoProgram(_state));
    }
}
