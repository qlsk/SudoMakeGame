using System.Collections.Generic;

// 써지고 있는 소스를 편집기처럼 줄 번호와 함께 보이는 code 화면의 줄을 만드는 클래스
public class CodeScreen
{
    private const string SourceTitle = "소스 코드";

    // 맨 위에 그리는 code 글자와 대표 색
    private const string TitleColor = "#7EE787";
    private static readonly string[] Art =
    {
        "             _",
        "  __ ___  __| |___",
        " / _/ _ \\/ _` / -_)",
        " \\__\\___/\\__,_\\___|",
    };

    private readonly ScreenFrame _frame = new(ProgramNames.Code, Art, TitleColor);

    // 줄 번호를 붙인 소스를 만들 때 재사용하는 목록
    private readonly List<string> _numberedLines = new();

    // 마지막으로 그린 뒤 pane의 크기가 그대로인지 확인한다
    public bool HasSameSize(int columns, int rows)
    {
        return _frame.HasSameSize(columns, rows);
    }

    // 이름과 제목 아래에 화면에 들어가는 만큼 소스의 끝부분을 넣는다
    public void Build(List<string> lines, int columns, int rows, SourceWriter source)
    {
        _frame.Begin(lines, columns, rows);
        _frame.AddPinnedHeader();
        _frame.AddBorder(SourceTitle);

        // 좁으면 소스가 잘 보이게 줄 번호를 뺌
        if (_frame.IsCompact)
        {
            _frame.AddTail(source.Lines);
            return;
        }

        _numberedLines.Clear();
        for (int i = 0; i < source.Lines.Count; i++)
        {
            string number = ScreenFrame.Colorize($"{source.FirstLineNumber + i,4}", CostText.DimColor);
            _numberedLines.Add($"{number}  {source.Lines[i]}");
        }

        _frame.AddTail(_numberedLines);
    }
}
