using System.Collections.Generic;

// 엔딩의 빌드 로그, 플레이 통계, 크레딧 줄을 만드는 클래스(GDD 1장 스토리)
public class EndingScreen
{
    // 엔딩 빌드 로그의 줄 수와 대상 이름
    public const int LogLineCount = 300;
    public const string SuccessLine = "Build succeeded: SudoMakeGame";

    private const string Target = "sudomakegame";
    private const string SuccessColor = "#3FB950";
    private const string Divider = "==============================";

    // 통계와 크레딧에서 값이 시작하는 칸
    private const int ValueColumn = 12;

    // 크레딧(이름과 값, 값이 없으면 한 줄짜리 문구)
    private static readonly (string Name, string Value)[] Credits =
    {
        ("SudoMakeGame", null),
        (string.Empty, null),
        ("엔진", "Unity"),
        ("글꼴", "Cascadia Mono"),
        (string.Empty, "D2Coding"),
        ("트윈", "DOTween"),
        (string.Empty, null),
        ("그리고 이 게임을 만든 당신", null),
        (string.Empty, null),
        ("Thank you for playing!", null),
    };

    private readonly GameState _state;

    // 크레딧 줄 수
    public static int CreditLineCount => Credits.Length;

    public EndingScreen(GameState state)
    {
        _state = state;
    }

    // index번째 빌드 로그 줄을 만든다
    public static string GetLogLine(int index)
    {
        return BuildLogText.GetLine(Target, LogLineCount, index);
    }

    // 빌드가 끝났음을 알리는 줄을 넣는다
    public static void AddSuccess(List<string> lines)
    {
        lines.Add($"<color={SuccessColor}>{SuccessLine}</color>");
    }

    // 플레이 통계 화면을 그린다(총 타이핑, 배포 수, 포맷 횟수)
    public void BuildStats(List<string> lines)
    {
        lines.Clear();
        lines.Add(Divider);
        AddSuccess(lines);
        lines.Add(Divider);
        lines.Add(string.Empty);
        lines.Add("플레이 통계");
        lines.Add(FormatRow("총 타이핑", $"{TerminalFormat.Number(_state.TotalKeystrokes)}회"));
        lines.Add(FormatRow("배포 수", $"{TerminalFormat.Number(_state.TotalReleases)}회"));
        lines.Add(FormatRow("포맷 횟수", $"{TerminalFormat.Number(_state.FormatCount)}회"));
    }

    // 크레딧을 앞에서부터 count줄까지 그린다
    public static void BuildCredits(List<string> lines, int count)
    {
        lines.Clear();
        for (int i = 0; i < count && i < Credits.Length; i++)
        {
            (string name, string value) = Credits[i];
            lines.Add(value == null ? name : FormatRow(name, value));
        }
    }

    private static string FormatRow(string name, string value)
    {
        return $"{name}{TerminalColumns.At(ValueColumn)}{value}";
    }
}
