using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 아무 키나 누르면 소스 코드가 자동으로 써지는 프로그램
public class CodeProgram : IProgram
{
    // 루트에 있는 실행 파일 이름
    public const string FileName = "code";

    // 키 1번에 써지는 글자 수
    private const int CharactersPerKey = 3;

    // 화면에 남기는 최대 줄 수(전체 화면 pane을 채우고 남는 양)
    private const int MaxLines = 60;

    private const string Cursor = "_";

    // TODO: 재화와 연결해 실제 코드량 표시
    private const string StatusText = "코드 0";

    // 화면에 보이는 줄(마지막 줄은 쓰는 중인 줄)
    private readonly List<string> _lines = new() { Cursor };

    private TerminalSession _session;

    // 쓰고 있는 소스 줄과 그 줄에서 써진 글자 수
    private int _sourceLine;
    private int _sourceColumn;

    public void Start(TerminalSession session)
    {
        // 커서만 있는 첫 화면과 상태 줄 표시
        _session = session;
        _session.SetScreen(_lines);
        _session.SetStatus(StatusText);
    }

    public void HandleKey(Key key)
    {
        // TODO: 재화와 연결해 코드 획득
        WriteSource(CharactersPerKey);
        _session.SetScreen(_lines);
    }

    public void HandleLine(string line)
    {
        // 입력줄을 켜지 않으므로 받을 줄이 없음
    }

    public void Tick(float deltaTime)
    {
        // 시간에 따라 바뀌는 것이 없음
    }

    public void Interrupt()
    {
        // 정리할 것이 없음
    }

    // 소스 코드를 글자 수만큼 이어 쓴다
    private void WriteSource(int characterCount)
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
        }
    }

    // 소스 속 <, > 가 태그로 처리되지 않게 한다
    private static string FormatSource(string text)
    {
        return $"<noparse>{text}</noparse>";
    }
}
