using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// 프로그램 화면이 함께 쓰는 아스키 아트 머리글, 상자, 막대를 그리는 클래스
public class ScreenFrame
{
    // 상자의 폭과, 이보다 좁으면 좌우 테두리를 빼는 폭(좌우로 나눈 pane에는 들어감)
    private const int DefaultMaxColumns = 76;
    private const int DefaultFramedColumns = 70;

    // 아스키 아트를 넣을 수 있는 최소 폭과, 머리글을 고정한 화면에서 아트를 넣을 수 있는 최소 높이
    private const int ArtColumns = 64;
    private const int PinnedArtRows = 24;

    // 좌우 테두리가 있을 때 내용이 시작하는 칸
    private const int ContentColumn = 2;

    // 소수 오차로 막대가 한 칸 덜 차지 않게 하는 허용치
    private const double BarTolerance = 1e-6;

    // 폭을 잴 때 빼는 태그
    private static readonly Regex Tags = new("</?(color|noparse)[^>]*>", RegexOptions.Compiled);

    private readonly string _name;
    private readonly string[] _art;
    private readonly string _color;
    private readonly int _maxColumns;
    private readonly int _framedColumns;

    // 지금 만들고 있는 화면과 pane의 크기
    private List<string> _lines;
    private int _columns;
    private int _rows;

    // 좌우 테두리를 넣을 수 없는 좁은 화면인지 여부
    public bool IsCompact => _columns < _framedColumns;

    // 상자의 폭
    private int Width => Math.Max(1, Math.Min(_columns, _maxColumns));

    public ScreenFrame(
        string name,
        string[] art,
        string color,
        int maxColumns = DefaultMaxColumns,
        int framedColumns = DefaultFramedColumns)
    {
        _name = name;
        _art = art;
        _color = color;
        _maxColumns = maxColumns;
        _framedColumns = framedColumns;
    }

    // 빈 화면을 만들기 시작한다
    public void Begin(List<string> lines, int columns, int rows)
    {
        _lines = lines;
        _columns = columns;
        _rows = rows;
        _lines.Clear();
    }

    // 마지막으로 그린 뒤 pane의 크기가 그대로인지 확인한다
    public bool HasSameSize(int columns, int rows)
    {
        return _columns == columns && _rows == rows;
    }

    // 프로그램 이름을 넣는다(좁으면 아스키 아트 대신 한 줄)
    public void AddHeader()
    {
        InsertHeader(0, _columns >= ArtColumns);
    }

    // 다 만든 화면의 맨 위에 이름을 넣는다(아스키 아트까지 한 화면에 들어가지 않으면 한 줄)
    public void InsertFittingHeader()
    {
        InsertHeader(0, _columns >= ArtColumns && _lines.Count + _art.Length <= _rows);
    }

    // 아래 내용이 늘어나도 밀려나지 않는 화면의 이름을 넣는다(낮은 pane에서는 내용이 보이게 한 줄)
    public void AddPinnedHeader()
    {
        InsertHeader(_lines.Count, FitsArt(_columns, _rows));
    }

    // 큰 글자를 함께 넣어도 내용이 가려지지 않을 만큼 넓고 높은 화면인지 확인한다
    public static bool FitsArt(int columns, int rows)
    {
        return columns >= ArtColumns && rows >= PinnedArtRows;
    }

    // 폭에 맞는 구분선을 넣는다
    public void AddRule()
    {
        _lines.Add(new string('=', Width));
    }

    // 가로 테두리를 넣는다(제목이 있으면 왼쪽에 끼워 넣고, 색을 정하지 않으면 대표 색)
    public void AddBorder(string title = "", string color = "")
    {
        // 제목이 있으면 한 칸 띄우고 다음 칸부터 선을 이어 그림
        int start = 1;
        string head = "+";
        if (title.Length > 0)
        {
            start = TerminalColumns.Measure($"+- {title}") + 1;
            head = $"+- {Colorize(title, color.Length > 0 ? color : _color)}{TerminalColumns.At(start)}";
        }

        _lines.Add($"{head}{new string('-', Math.Max(0, Width - 1 - start))}+");
    }

    // 좌우 테두리 사이에 내용을 넣는다(좁으면 테두리 없이 내용만)
    public void AddFramed(string content)
    {
        _lines.Add(IsCompact
            ? content
            : $"|{TerminalColumns.At(ContentColumn)}{content}{TerminalColumns.At(Width - 1)}|");
    }

    // 남은 높이에 들어가는 만큼 마지막 줄들을 넣는다
    public void AddTail(IReadOnlyList<string> source)
    {
        // 폭을 넘어 줄이 바뀌는 것까지 세며 아래에서부터 올라감
        int room = _rows - _lines.Count;
        int first = source.Count;
        while (first > 0)
        {
            room -= CountRows(source[first - 1]);
            if (room < 0 && first < source.Count)
            {
                break;
            }

            first--;
        }

        for (int i = first; i < source.Count; i++)
        {
            _lines.Add(source[i]);
        }
    }

    // 글자를 프로그램의 대표 색으로 칠한다
    public string Accent(string text)
    {
        return Colorize(text, _color);
    }

    // 찬 비율만큼 #으로 채운 막대를 대표 색으로 만든다
    public string BuildBar(double ratio, int length)
    {
        int filled = (int)(Math.Max(0d, Math.Min(1d, ratio)) * length + BarTolerance);
        return Accent($"[{new string('#', filled)}{new string('-', length - filled)}]");
    }

    public static string Colorize(string text, string color)
    {
        return new ColoredText(text, color).ToString();
    }

    private void InsertHeader(int index, bool usesArt)
    {
        if (!usesArt)
        {
            _lines.Insert(index, Accent(_name));
            return;
        }

        for (int i = 0; i < _art.Length; i++)
        {
            _lines.Insert(index + i, Accent(_art[i]));
        }
    }

    // 폭을 넘으면 줄이 바뀌므로 화면에서 차지하는 줄 수를 센다
    private int CountRows(string line)
    {
        int width = TerminalColumns.Measure(Tags.Replace(line, string.Empty));
        return Math.Max(1, (width + _columns - 1) / Math.Max(1, _columns));
    }
}
