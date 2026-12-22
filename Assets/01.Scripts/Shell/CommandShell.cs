using System;
using System.Collections.Generic;

// 입력한 줄을 명령어와 인자로 나누고 맞는 명령어를 실행하는 클래스
public class CommandShell
{
    private const string ExecutablePrefix = "./";

    private static readonly char[] Separators = { ' ', '\t' };

    // 이름으로 명령어를 찾는 표
    private readonly Dictionary<string, ICommand> _commands = new();

    // 명령어 한 줄을 해석해 실행한다
    public void Execute(TerminalSession session, string commandLine)
    {
        // 공백으로 나눠 첫 단어는 명령어, 나머지는 인자로 씀
        string[] tokens = commandLine.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return;
        }

        string name = tokens[0];
        string[] args = tokens[1..];

        // 프로그램은 ./이름으로만 실행하고 맨 이름은 기본 명령어로만 찾음
        if (name.StartsWith(ExecutablePrefix, StringComparison.Ordinal))
        {
            // TODO: 가상 파일 시스템이 생기면 실행 파일을 찾아 실행
            session.AppendOutput($"bash: <noparse>{name}</noparse>: No such file or directory");
            return;
        }

        // 이름에 맞는 명령어 실행
        if (_commands.TryGetValue(name, out ICommand command))
        {
            command.Execute(session, args);
            return;
        }

        // 없는 명령어 안내
        session.AppendOutput($"bash: <noparse>{name}</noparse>: command not found");
    }
}
