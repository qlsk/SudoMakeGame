using System;
using System.Collections.Generic;
using System.Text;

// 파일에서 검색어가 들어간 줄을 찾아 검색어를 색으로 표시하는 명령어(포맷 업그레이드 grep을 사야 쓸 수 있음)
public class GrepCommand : ICommand
{
    private const char LineSeparator = '\n';
    private const string MatchColor = "#F85149";
    private const string FileNameColor = "#BC8CFF";

    // 검색어를 감쌌다면 벗겨 낼 따옴표
    private static readonly char[] Quotes = { '"', '\'' };

    // 출력할 줄과 한 줄을 만들 때 재사용하는 버퍼
    private readonly List<string> _lines = new();
    private readonly StringBuilder _lineBuilder = new();

    public string Name => "grep";
    public string Usage => "grep <검색어> <파일>";
    public string Description => "파일에서 검색어가 들어간 줄 찾기";

    public void Execute(TerminalSession session, IReadOnlyList<string> args)
    {
        // 검색어와 파일이 모두 있어야 함
        if (args.Count < 2)
        {
            session.AppendOutput($"<noparse>usage: {Usage}</noparse>");
            return;
        }

        // 파일마다 찾고, 파일이 여럿이면 줄 앞에 파일 이름을 붙임
        string pattern = Unquote(args[0]);
        bool showsFileName = args.Count > 2;
        _lines.Clear();
        for (int i = 1; i < args.Count; i++)
        {
            AddMatches(session, args[i], pattern, showsFileName);
        }

        // 찾은 줄이 없으면 실제 grep처럼 아무것도 출력하지 않음
        if (_lines.Count > 0)
        {
            session.AppendOutputLines(_lines);
        }
    }

    // 파일 하나에서 찾은 줄이나 오류 안내를 출력 목록에 넣는다
    private void AddMatches(TerminalSession session, string path, string pattern, bool showsFileName)
    {
        // 없는 파일과 폴더는 안내만 넣음
        VirtualFile file = session.FileSystem.Resolve(session.CurrentDirectory, path);
        if (file == null)
        {
            _lines.Add($"grep: <noparse>{path}</noparse>: No such file or directory");
            return;
        }

        if (file.IsDirectory)
        {
            _lines.Add($"grep: <noparse>{path}</noparse>: Is a directory");
            return;
        }

        // 검색어가 들어간 줄만 넣음
        foreach (string line in file.Content.Split(LineSeparator))
        {
            if (pattern.Length > 0 && line.Contains(pattern, StringComparison.Ordinal))
            {
                _lines.Add(Highlight(line, pattern, showsFileName ? path : null));
            }
        }
    }

    // 줄 속 검색어를 모두 색으로 표시한다(파일 이름이 있으면 앞에 붙임)
    private string Highlight(string line, string pattern, string fileName)
    {
        _lineBuilder.Clear();
        if (fileName != null)
        {
            _lineBuilder.Append($"<color={FileNameColor}><noparse>{fileName}</noparse></color>:");
        }

        // 검색어 앞부분과 검색어를 번갈아 붙임(줄 속 글자가 태그로 처리되지 않게 함)
        int start = 0;
        int index;
        while ((index = line.IndexOf(pattern, start, StringComparison.Ordinal)) >= 0)
        {
            AppendText(line.Substring(start, index - start));
            _lineBuilder.Append($"<color={MatchColor}><noparse>{pattern}</noparse></color>");
            start = index + pattern.Length;
        }

        AppendText(line.Substring(start));
        return _lineBuilder.ToString();
    }

    // 태그로 처리되지 않게 감싸서 붙인다
    private void AppendText(string text)
    {
        if (text.Length > 0)
        {
            _lineBuilder.Append($"<noparse>{text}</noparse>");
        }
    }

    // 검색어를 감싼 같은 따옴표 한 쌍을 벗긴다(예: "BUILD_ID")
    private static string Unquote(string text)
    {
        bool isQuoted = text.Length >= 2
            && Array.IndexOf(Quotes, text[0]) >= 0
            && text[^1] == text[0];
        return isQuoted ? text.Substring(1, text.Length - 2) : text;
    }
}
