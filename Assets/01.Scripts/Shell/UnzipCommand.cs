using System.Collections.Generic;

// 압축 파일을 비밀번호로 푸는 명령어(포맷 업그레이드 unzip을 사야 쓸 수 있음)
public class UnzipCommand : ICommand
{
    private readonly GameState _state;

    public string Name => "unzip";
    public string Usage => "unzip <파일>";
    public string Description => "압축 파일 풀기";

    public UnzipCommand(GameState state)
    {
        _state = state;
    }

    public void Execute(TerminalSession session, IReadOnlyList<string> args)
    {
        // 파일 이름이 없으면 사용법 안내
        if (args.Count == 0)
        {
            session.AppendOutput($"<noparse>usage: {Usage}</noparse>");
            return;
        }

        // 없는 파일은 찾지 못했다고 안내
        string path = args[0];
        VirtualFile file = session.FileSystem.Resolve(session.CurrentDirectory, path);
        if (file == null)
        {
            session.AppendOutput($"<noparse>unzip:  cannot find or open {path}, {path}.zip or {path}.ZIP.</noparse>");
            return;
        }

        // 단서가 든 압축 파일이 아니면 풀 수 없음
        if (file != session.FileSystem.SecretZip)
        {
            session.AppendOutputLines(new[]
            {
                $"<noparse>Archive:  {path}</noparse>",
                "  End-of-central-directory signature not found.",
            });
            return;
        }

        // 비밀번호를 입력받아 풂
        session.StartProgram(new UnzipProgram(_state, path));
    }
}
