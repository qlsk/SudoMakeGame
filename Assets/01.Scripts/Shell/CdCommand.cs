using System.Collections.Generic;

// 현재 폴더를 옮기는 명령어
public class CdCommand : ICommand
{
    public string Name => "cd";
    public string Usage => "cd <폴더>";
    public string Description => "폴더 이동 (.. 는 상위 폴더)";

    public void Execute(TerminalSession session, IReadOnlyList<string> args)
    {
        // 인자는 하나까지만 받음
        if (args.Count > 1)
        {
            session.AppendOutput("bash: cd: too many arguments");
            return;
        }

        // 인자가 없으면 루트로 이동
        if (args.Count == 0)
        {
            session.ChangeDirectory(session.FileSystem.Root);
            return;
        }

        // 경로를 찾아 폴더일 때만 이동
        VirtualFile target = session.FileSystem.Resolve(session.CurrentDirectory, args[0]);
        if (target == null)
        {
            session.AppendOutput($"bash: cd: <noparse>{args[0]}</noparse>: No such file or directory");
            return;
        }

        if (!target.IsDirectory)
        {
            session.AppendOutput($"bash: cd: <noparse>{args[0]}</noparse>: Not a directory");
            return;
        }

        session.ChangeDirectory(target);
    }
}
