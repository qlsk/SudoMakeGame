using System.Collections.Generic;

// 지금 배포하면 받을 값과 마지막 배포 결과로 release 화면의 줄을 만드는 클래스
public class ReleaseScreen
{
    // 값이 시작하는 칸(좁은 화면에는 테두리가 없음)
    private const int ValueColumn = 16;
    private const int CompactValueColumn = 12;

    private const string SuccessColor = "#3FB950";
    private const string LiveColor = "#E3B341";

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

    // 미리보기와 마지막 결과를 상자로 넣는다(결과가 없으면 null, 안내가 있으면 맨 아래에 보임)
    // resultRatio는 결과의 숫자를 얼마나 올려 보일지 정하는 비율(0~1)
    public void Build(
        List<string> lines,
        int columns,
        int rows,
        ReleaseResult preview,
        ReleaseResult lastResult,
        double resultRatio,
        LiveStream liveStream,
        string message)
    {
        _frame.Begin(lines, columns, rows);
        AddPreview(preview);
        if (lastResult != null)
        {
            AddResult(lastResult, resultRatio);
        }

        // 방송 중에만 남은 시간과 얻은 팬을 보임
        if (liveStream.IsLive)
        {
            AddLiveStream(liveStream);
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
        AddValue("예상 수익", $"+{TerminalFormat.Number(preview.Revenue)}");
        AddValue("예상 팬", $"+{TerminalFormat.Number(preview.Fans)}");
    }

    // 마지막 배포의 결과를 넣는다
    private void AddResult(ReleaseResult result, double ratio)
    {
        _frame.AddBorder("배포 완료", SuccessColor);
        AddValue("판매량", $"{TerminalFormat.Number(result.Packages * ratio)}개");
        AddValue("수익", ScreenFrame.Colorize($"+{TerminalFormat.Number(result.Revenue * ratio)}", SuccessColor));
        AddValue("획득 팬", ScreenFrame.Colorize($"+{TerminalFormat.Number(result.Fans * ratio)}", SuccessColor));
    }

    // 진행 중인 라이브 방송을 넣는다
    private void AddLiveStream(LiveStream liveStream)
    {
        _frame.AddBorder("라이브 방송", LiveColor);
        AddValue("남은 시간", TerminalFormat.Duration(liveStream.RemainingSeconds));
        AddValue("늘어난 팬", ScreenFrame.Colorize($"+{TerminalFormat.Number(liveStream.GainedFans)}", LiveColor));
    }

    private void AddValue(string name, string value)
    {
        int column = _frame.IsCompact ? CompactValueColumn : ValueColumn;
        _frame.AddFramed($"{name}{TerminalColumns.At(column)}{value}");
    }
}
