using System.Collections.Generic;

// 파일 내용을 출력하는 명령어
public class CatCommand : ICommand
{
    private const char LineSeparator = '\n';

    // 출력할 줄을 모을 때 재사용하는 목록
    private readonly List<string> _lines = new();

    private readonly GameState _state;

    public string Name => "cat";
    public string Usage => "cat <파일>";
    public string Description => "파일 내용 읽기";

    public CatCommand(GameState state)
    {
        _state = state;
    }

    public void Execute(TerminalSession session, IReadOnlyList<string> args)
    {
        // 파일 이름이 없으면 안내
        if (args.Count == 0)
        {
            session.AppendOutput("cat: missing file operand");
            return;
        }

        // 인자로 받은 파일을 순서대로 출력
        _lines.Clear();
        foreach (string path in args)
        {
            AddFileLines(session, path);
        }

        session.AppendOutputLines(_lines);
    }

    // 파일 하나의 내용 또는 오류 안내를 출력 목록에 넣는다
    private void AddFileLines(TerminalSession session, string path)
    {
        // 없는 파일과 폴더는 안내만 넣음
        VirtualFile file = session.FileSystem.Resolve(session.CurrentDirectory, path);
        if (file == null)
        {
            _lines.Add($"cat: <noparse>{path}</noparse>: No such file or directory");
            return;
        }

        if (file.IsDirectory)
        {
            _lines.Add($"cat: <noparse>{path}</noparse>: Is a directory");
            return;
        }

        // README.txt와 GUIDE.txt를 둘 다 읽으면 code가 열림
        if (file == session.FileSystem.Readme)
        {
            _state.MarkReadmeRead();
        }
        else if (file == session.FileSystem.Guide)
        {
            _state.MarkGuideRead();
        }

        // 내용 속 <, > 가 태그로 처리되지 않도록 줄마다 그대로 표시
        foreach (string line in file.Content.Split(LineSeparator))
        {
            _lines.Add($"<noparse>{line}</noparse>");
        }
    }
}
