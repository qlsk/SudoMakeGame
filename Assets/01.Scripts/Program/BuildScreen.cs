using System;
using System.Collections.Generic;
using System.Globalization;

// build에서 규모를 고르는 화면과 빌드 진행, 결과의 줄을 만드는 클래스
public class BuildScreen
{
    // 테두리가 있는 표에서 이름, 코드, 시간, 생산 개수가 시작하는 칸
    private const int NameColumn = 6;
    private const int CodeColumn = 20;
    private const int TimeColumn = 34;
    private const int PackageColumn = 50;

    // 좁은 화면에서 시작하는 칸
    private const int CompactNameColumn = 2;
    private const int CompactCodeColumn = 10;
    private const int CompactTimeColumn = 18;
    private const int CompactPackageColumn = 28;

    // 빌드 진행 막대의 길이
    private const int BarLength = 40;
    private const int CompactBarLength = 10;

    private const string SuccessColor = "#3FB950";
    private const string CriticalColor = "#E3B341";

    // 맨 위에 그리는 build 글자와 대표 색
    private const string TitleColor = "#F0883E";
    private static readonly string[] Art =
    {
        " _         _ _    _",
        "| |__ _  _(_) |__| |",
        "| '_ \\ || | | / _` |",
        "|_.__/\\_,_|_|_\\__,_|",
    };

    // 빌드 크리티컬이 터졌을 때 결과 위에 그리는 글자
    private static readonly string[] CriticalArt =
    {
        "  ___ ___ ___ _____ ___ ___   _   _    _",
        " / __| _ \\_ _|_   _|_ _/ __| /_\\ | |  | |",
        "| (__|   /| |  | |  | | (__ / _ \\| |__|_|",
        " \\___|_|_\\___| |_| |___\\___/_/ \\_\\____(_)",
    };

    private readonly ScreenFrame _frame = new(ProgramNames.Build, Art, TitleColor);

    private readonly GameState _state;

    public BuildScreen(GameState state)
    {
        _state = state;
    }

    // 화면에 보일 규모 이름을 돌려준다
    public static string GetScaleName(GameScale scale)
    {
        return scale switch
        {
            GameScale.Mini => "미니게임",
            GameScale.Indie => "인디",
            GameScale.Medium => "중형",
            GameScale.TripleA => "AAA",
            _ => throw new ArgumentOutOfRangeException(nameof(scale), scale, "이름이 없는 규모입니다."),
        };
    }

    // 마지막으로 그린 뒤 pane의 크기가 그대로인지 확인한다
    public bool HasSameSize(int columns, int rows)
    {
        return _frame.HasSameSize(columns, rows);
    }

    // 고를 수 있는 규모를 지금 빌드할 때의 수치와 함께 넣는다(결과나 안내는 맨 아래에 보임)
    public void BuildScales(
        List<string> lines, int columns, int rows, IReadOnlyList<GameScaleBalance> scales, IReadOnlyList<string> notes)
    {
        _frame.Begin(lines, columns, rows);
        _frame.AddBorder("현황");
        _frame.AddFramed($"보유 코드 {TerminalFormat.Number(_state.GetAmount(ResourceType.Code))}");
        if (_state.HasSkill(SkillType.ContinuousIntegration))
        {
            _frame.AddFramed(_state.IsCiEnabled
                ? $"CI {ScreenFrame.Colorize("켜짐", SuccessColor)}  {_frame.Accent("C")} 입력으로 끄기"
                : $"CI {ScreenFrame.Colorize("꺼짐", CostText.DimColor)}  {_frame.Accent("C")} 입력으로 켜기");
        }

        _frame.AddBorder("규모");
        string header = FormatRow("#", "규모", "코드", "시간", _frame.IsCompact ? "개수" : "패키지");
        _frame.AddFramed(ScreenFrame.Colorize(header, CostText.DimColor));
        for (int i = 0; i < scales.Count; i++)
        {
            AddScale(scales[i], i + 1);
        }

        _frame.AddBorder();
        lines.AddRange(notes);
        _frame.InsertFittingHeader();
    }

    // 진행 막대를 위에 고정하고 그 아래에 로그의 끝부분을 넣는다
    public void BuildLog(List<string> lines, int columns, int rows, BuildJob job, IReadOnlyList<string> log)
    {
        _frame.Begin(lines, columns, rows);
        _frame.AddPinnedHeader();
        _frame.AddBorder($"{GetScaleName(job.Scale.Scale)} 빌드");
        string bar = _frame.BuildBar(job.Progress, _frame.IsCompact ? CompactBarLength : BarLength);
        _frame.AddFramed($"{bar} {(int)(job.Progress * 100d)}%  {TerminalFormat.Duration(job.RemainingSeconds)}");
        _frame.AddBorder();
        _frame.AddTail(log);
    }

    // 크리티컬이 터진 빌드의 결과를 큰 글자와 함께 넣는다(좁거나 낮으면 큰 글자는 뺌)
    public static void AddCriticalResult(
        List<string> lines, BuildResult result, int columns, int rows, double ratio = 1d)
    {
        if (ScreenFrame.FitsArt(columns, rows))
        {
            foreach (string line in CriticalArt)
            {
                lines.Add(ScreenFrame.Colorize(line, CriticalColor));
            }
        }

        AddResult(lines, result, ratio);
    }

    // 끝난 빌드로 얻은 패키지와 계산식을 넣는다(ratio는 패키지 수를 얼마나 올려 보일지 정하는 비율 0~1)
    public static void AddResult(List<string> lines, BuildResult result, double ratio = 1d)
    {
        // 1이 아닌 배율만 계산식에 보임
        string formula = $"기본 {TerminalFormat.Number(result.Scale.BasePackages)}"
            + FormatMultiplier("획득량", result.AmountMultiplier)
            + FormatMultiplier("획득률", result.RateMultiplier)
            + FormatMultiplier("크리티컬", result.CriticalMultiplier);
        string packages = $"패키지 {TerminalFormat.Number(result.Packages * ratio)}개 ({formula})";

        lines.Add(ScreenFrame.Colorize($"{GetScaleName(result.Scale.Scale)} 빌드 완료", SuccessColor));
        lines.Add(result.IsCritical ? ScreenFrame.Colorize($"CRITICAL! {packages}", CriticalColor) : packages);
    }

    // 규모 하나의 필요 코드, 시간, 생산 개수를 넣는다
    private void AddScale(GameScaleBalance scale, int number)
    {
        // 코드가 모자란 규모는 흐리게 하고 필요한 코드만 빨간색으로 표시
        bool canAfford = _state.CanAfford(BuildJob.GetCost(scale));
        string color = canAfford ? string.Empty : CostText.DimColor;
        string code = TerminalFormat.Number(scale.RequiredCode);
        string marker = _frame.IsCompact ? $"{number}" : $"[{number}]";
        string packages = TerminalFormat.Number(new BuildResult(_state, scale).Packages)
            + (_frame.IsCompact ? string.Empty : "개");
        _frame.AddFramed(FormatRow(
            canAfford ? _frame.Accent(marker) : ScreenFrame.Colorize(marker, color),
            ScreenFrame.Colorize(GetScaleName(scale.Scale), color),
            ScreenFrame.Colorize(code, canAfford ? string.Empty : CostText.ShortageColor),
            ScreenFrame.Colorize(TerminalFormat.Duration(BuildJob.GetSeconds(_state, scale)), color),
            ScreenFrame.Colorize(packages, color)));
    }

    // 표의 한 줄을 폭에 맞는 칸에 놓는다
    private string FormatRow(string number, string name, string code, string time, string packages)
    {
        return _frame.IsCompact
            ? $"{number}{At(CompactNameColumn)}{name}{At(CompactCodeColumn)}{code}"
                + $"{At(CompactTimeColumn)}{time}{At(CompactPackageColumn)}{packages}"
            : $"{number}{At(NameColumn)}{name}{At(CodeColumn)}{code}"
                + $"{At(TimeColumn)}{time}{At(PackageColumn)}{packages}";
    }

    private static string FormatMultiplier(string name, double multiplier)
    {
        return multiplier > 1d
            ? string.Format(CultureInfo.InvariantCulture, " × {0} {1:0.00}", name, multiplier)
            : string.Empty;
    }

    private static string At(int column)
    {
        return TerminalColumns.At(column);
    }
}
