using System.Collections.Generic;
using System.Globalization;

// 지금 배포하면 받을 값과 마지막 배포 결과로 release 화면의 줄을 만드는 클래스
public class ReleaseScreen
{
    // 값이 시작하는 칸(좁은 화면에는 테두리가 없음)
    private const int ValueColumn = 16;
    private const int CompactValueColumn = 12;

    private const string SuccessColor = "#3FB950";

    // 맨 위에 그리는 release 글자와 대표 색
    private const string TitleColor = "#F778BA";
    private static readonly string[] Art =
    {
        "         _",
        " _ _ ___| |___ __ _ ___ ___",
        "| '_/ -_) / -_) _` (_-</ -_)",
        "|_| \\___|_\\___\\__,_/__/\\___|",
    };

    private readonly ScreenFrame _frame = new(ProgramNames.Release, Art, TitleColor);
    private readonly GameState _state;

    public ReleaseScreen(GameState state)
    {
        _state = state;
    }

    // 미리보기와 마지막 결과를 상자로 넣는다(결과가 없으면 null, 안내가 있으면 맨 아래에 보임)
    public void Build(
        List<string> lines, int columns, int rows, ReleaseResult preview, ReleaseResult lastResult, string message)
    {
        _frame.Begin(lines, columns, rows);
        AddPreview(preview);
        if (lastResult != null)
        {
            AddResult(lastResult);
        }

        _frame.AddBorder();
        lines.Add($"{_frame.Accent("Enter")}를 누르면 모두 배포합니다.");
        if (message.Length > 0)
        {
            lines.Add(message);
        }

        _frame.InsertFittingHeader();
    }

    // 지금 배포하면 받을 값을 넣는다
    private void AddPreview(ReleaseResult preview)
    {
        _frame.AddBorder("지금 배포하면");
        AddValue("패키지", $"{TerminalFormat.Number(preview.Packages)}개");
        AddWishlists(preview);
        AddValue("예상 수익", $"+{TerminalFormat.Number(preview.Revenue)}");
        AddValue("예상 팬", FormatFans(preview));
    }

    // 마지막 배포의 결과를 넣는다
    private void AddResult(ReleaseResult result)
    {
        _frame.AddBorder("배포 완료", SuccessColor);
        AddValue("판매량", $"{TerminalFormat.Number(result.Packages)}개");
        AddWishlists(result);
        AddValue("수익", ScreenFrame.Colorize($"+{TerminalFormat.Number(result.Revenue)}", SuccessColor));
        AddValue("획득 팬", ScreenFrame.Colorize(FormatFans(result), SuccessColor));
        AddValue("평판", FormatReputation(result));
    }

    // 위시리스트는 해금된 뒤에만 보임
    private void AddWishlists(ReleaseResult result)
    {
        if (_state.HasKnowledge(KnowledgeType.StoreListing))
        {
            AddValue("위시리스트", $"{TerminalFormat.Number(result.Wishlists)}개 사용");
        }
    }

    // 얻는 팬을 표시한다(wontfix로 줄었으면 줄어든 비율도 함께)
    private static string FormatFans(ReleaseResult result)
    {
        string fans = $"+{TerminalFormat.Number(result.Fans)}";
        if (result.WontfixMultiplier < 1d)
        {
            fans += $" (버그 많음 {BugText.FormatFanLoss(result.WontfixMultiplier)})";
        }

        return fans;
    }

    // 평판을 배포 전 -> 후 (변화량)으로 표시한다
    private static string FormatReputation(ReleaseResult result)
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "{0:0.##} -> {1:0.##} ({2:+0.##;-0.##;0})",
            result.PreviousReputation,
            result.CurrentReputation,
            result.CurrentReputation - result.PreviousReputation);
    }

    private void AddValue(string name, string value)
    {
        int column = _frame.IsCompact ? CompactValueColumn : ValueColumn;
        _frame.AddFramed($"{name}{TerminalColumns.At(column)}{value}");
    }
}
