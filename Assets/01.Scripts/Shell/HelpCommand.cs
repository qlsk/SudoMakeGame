using System.Collections.Generic;

// 사용할 수 있는 명령어와 설명을 출력하는 명령어
public class HelpCommand : ICommand
{
    // README의 명령어 목록과 같은 칸 너비
    private const int UsageColumnWidth = 18;

    private readonly CommandShell _shell;

    public string Name => "help";
    public string Usage => "help";
    public string Description => "사용 가능한 명령어 보기";

    public HelpCommand(CommandShell shell)
    {
        _shell = shell;
    }

    public void Execute(TerminalSession session, IReadOnlyList<string> args)
    {
        // 등록된 명령어를 사용법과 설명 두 칸으로 출력
        foreach (ICommand command in _shell.Commands)
        {
            session.AppendOutput($"{command.Usage.PadRight(UsageColumnWidth)}{command.Description}");
        }
    }
}
