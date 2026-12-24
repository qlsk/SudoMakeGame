using System;
using System.Collections.Generic;

// 소스 코드가 이어서 써지는 화면 줄을 만드는 클래스(code가 씀)
public class SourceWriter
{
    // 화면에 남기는 최대 줄 수(전체 화면 pane을 채우고 남는 양)
    private const int MaxLines = 60;

    private const string Cursor = "_";

    // 화면에 보이는 줄(마지막 줄은 쓰는 중인 줄)
    private readonly List<string> _lines = new() { Cursor };

    // 쓰고 있는 소스 줄과 그 줄에서 써진 글자 수
    private int _sourceLine;
    private int _sourceColumn;

    public IReadOnlyList<string> Lines => _lines;

    // 화면에 남은 첫 줄의 줄 번호(오래된 줄이 지워질 때마다 커짐)
    public int FirstLineNumber { get; private set; } = 1;

    // 소스 코드를 글자 수만큼 이어 쓴다
    public void Write(int characterCount)
    {
        while (characterCount > 0)
        {
            string line = CodeSourceText.Lines[_sourceLine];

            // 줄을 다 썼으면 커서를 떼고 다음 줄로 넘어감
            if (_sourceColumn >= line.Length)
            {
                _lines[^1] = FormatSource(line);
                StartNextLine();
                continue;
            }

            // 남은 글자와 줄 끝 중 가까운 곳까지 씀
            int written = Math.Min(characterCount, line.Length - _sourceColumn);
            _sourceColumn += written;
            characterCount -= written;
        }

        // 쓰는 중인 줄 끝에 커서를 붙임
        string currentLine = CodeSourceText.Lines[_sourceLine].Substring(0, _sourceColumn);
        _lines[^1] = FormatSource(currentLine) + Cursor;
    }

    // 쓰던 줄의 남은 글자를 한꺼번에 쓴다(이미 다 썼으면 다음 줄을 완성)
    public void CompleteLine()
    {
        if (_sourceColumn >= CodeSourceText.Lines[_sourceLine].Length)
        {
            Write(1);
        }

        Write(CodeSourceText.Lines[_sourceLine].Length - _sourceColumn);
    }

    // 다음 소스 줄로 넘어간다(끝이면 처음부터, 들여쓰기는 자동으로 채움)
    private void StartNextLine()
    {
        _sourceLine = (_sourceLine + 1) % CodeSourceText.Lines.Count;
        string line = CodeSourceText.Lines[_sourceLine];
        _sourceColumn = line.Length - line.TrimStart(' ').Length;

        // 새 줄을 넣고 제한을 넘은 오래된 줄을 지움
        _lines.Add(string.Empty);
        if (_lines.Count > MaxLines)
        {
            _lines.RemoveAt(0);
            FirstLineNumber++;
        }
    }

    // 소스 속 <, > 가 태그로 처리되지 않게 한다
    private static string FormatSource(string text)
    {
        return $"<noparse>{text}</noparse>";
    }
}
