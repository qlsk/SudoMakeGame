using System;
using System.Collections.Generic;

// 사용할 수 있는 명령어와 설명을 출력하는 명령어
public class HelpCommand : ICommand
{
    // README의 명령어 목록과 같은 칸 너비
    private const int UsageColumnWidth = 18;

    // 한글 음절 범위(한 글자가 2칸을 차지)
    private const char HangulFirst = '가';
    private const char HangulLast = '힣';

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
        // 쓸 수 있는 명령어를 사용법과 설명 두 칸으로 출력(사용법의 <폴더>가 태그로 처리되지 않게 함)
        foreach (ICommand command in _shell.Commands)
        {
            if (!_shell.IsAvailable(command))
            {
                continue;
            }

            // 사용법이 칸보다 길어도 최소 한 칸은 띄움
            string padding = new(' ', Math.Max(1, UsageColumnWidth - GetDisplayWidth(command.Usage)));
            session.AppendOutput($"<noparse>{command.Usage}{padding}</noparse>{command.Description}");
        }
    }

    // 화면에서 차지하는 칸 수를 센다(한글은 2칸, 나머지는 1칸)
    private static int GetDisplayWidth(string text)
    {
        int width = 0;
        foreach (char c in text)
        {
            width += c >= HangulFirst && c <= HangulLast ? 2 : 1;
        }

        return width;
    }
}
