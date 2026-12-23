using System;
using System.Collections.Generic;
using System.Globalization;

// build에서 규모와 재료를 고르는 화면과 결과의 줄을 만드는 클래스
public class BuildScreen
{
    // 테두리가 있는 표에서 이름, 코드, 시간, 생산 개수, 노하우가 시작하는 칸
    private const int NameColumn = 6;
    private const int CodeColumn = 18;
    private const int TimeColumn = 30;
    private const int PackageColumn = 44;
    private const int KnowHowColumn = 56;

    // 좁은 화면에서 시작하는 칸(노하우는 생략)
    private const int CompactNameColumn = 2;
    private const int CompactCodeColumn = 10;
    private const int CompactTimeColumn = 19;
    private const int CompactPackageColumn = 29;

    // 재료를 고르는 화면에서 값이 시작하는 칸
    private const int PlanValueColumn = 14;
    private const int CompactPlanValueColumn = 12;

    // 빌드 진행 막대의 길이
    private const int BarLength = 40;
    private const int CompactBarLength = 10;

    private const string WarningColor = "#F85149";
    private const string SuccessColor = "#3FB950";

    // 맨 위에 그리는 build 글자와 대표 색
    private const string TitleColor = "#F0883E";
    private static readonly string[] Art =
    {
        " _         _ _    _",
        "| |__ _  _(_) |__| |",
        "| '_ \\ || | | / _` |",
        "|_.__/\\_,_|_|_\\__,_|",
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

    // 고를 수 있는 규모를 재료 없이 빌드할 때의 수치와 함께 넣는다(결과나 안내는 맨 아래에 보임)
    public void BuildScales(
        List<string> lines, int columns, int rows, IReadOnlyList<GameScaleBalance> scales, IReadOnlyList<string> notes)
    {
        _frame.Begin(lines, columns, rows);
        _frame.AddBorder("현황");
        _frame.AddFramed($"보유 코드 {TerminalFormat.Number(_state.GetAmount(ResourceType.Code))}");
        if (_state.Bugs.Items.Count > 0)
        {
            _frame.AddFramed($"남은 버그 {BugText.FormatCounts(_state.Bugs.Items)}");
        }

        _frame.AddBorder("규모");
        string header = FormatRow("#", "규모", "코드", "시간", _frame.IsCompact ? "개수" : "패키지", "노하우");
        _frame.AddFramed(ScreenFrame.Colorize(header, CostText.DimColor));
        for (int i = 0; i < scales.Count; i++)
        {
            AddScale(scales[i], i + 1);
        }

        _frame.AddBorder();
        lines.AddRange(notes);
        _frame.InsertFittingHeader();
    }

    // 지금까지 고른 재료로 빌드할 때의 수치와 지금 묻는 재료의 설명을 넣는다
    public void BuildPlanChoice(List<string> lines, int columns, int rows, BuildPlan plan, string hint, string message)
    {
        _frame.Begin(lines, columns, rows);
        _frame.AddBorder($"{GetScaleName(plan.Scale.Scale)} 빌드");
        AddValue("필요 코드", $"{TerminalFormat.Number(plan.RequiredCode)}"
            + $" (보유 {TerminalFormat.Number(_state.GetAmount(ResourceType.Code))})");
        AddValue("빌드 시간", TerminalFormat.Duration(plan.Seconds));
        AddValue("품질", FormatDecimal("{0:0.00}", plan.Quality));
        AddValue("패키지", $"{TerminalFormat.Number(plan.Packages)}개");
        if (plan.RemainingBugs.Count > 0)
        {
            AddValue("버그", ScreenFrame.Colorize(BugText.FormatCounts(plan.RemainingBugs), WarningColor));
        }

        if (plan.BlockedBugs > 0)
        {
            AddValue("테스트", $"버그 {plan.BlockedBugs}개 막음");
        }

        _frame.AddBorder("재료");
        _frame.AddFramed(hint);
        _frame.AddBorder();
        if (message.Length > 0)
        {
            lines.Add(message);
        }

        _frame.InsertFittingHeader();
    }

    // 진행 막대를 위에 고정하고 그 아래에 로그의 끝부분을 넣는다
    public void BuildLog(List<string> lines, int columns, int rows, BuildJob job, IReadOnlyList<string> log)
    {
        _frame.Begin(lines, columns, rows);
        _frame.AddPinnedHeader();
        _frame.AddBorder($"{GetScaleName(job.Plan.Scale.Scale)} 빌드");
        string bar = _frame.BuildBar(job.Progress, _frame.IsCompact ? CompactBarLength : BarLength);
        _frame.AddFramed($"{bar} {(int)(job.Progress * 100d)}%  {TerminalFormat.Duration(job.RemainingSeconds)}");
        _frame.AddBorder();
        _frame.AddTail(log);
    }

    // 규모 하나의 필요 코드, 시간, 생산 개수, 노하우를 넣는다
    private void AddScale(GameScaleBalance scale, int number)
    {
        // 코드가 모자란 규모는 흐리게 하고 필요한 코드만 빨간색으로 표시
        BuildPlan plan = new(_state, scale, default);
        bool canAfford = _state.CanAfford(plan.Costs);
        string color = canAfford ? string.Empty : CostText.DimColor;
        string code = ScreenFrame.Colorize(TerminalFormat.Number(plan.RequiredCode), canAfford ? string.Empty : WarningColor);
        string marker = _frame.IsCompact ? $"{number}" : $"[{number}]";
        string packages = TerminalFormat.Number(plan.Packages) + (_frame.IsCompact ? string.Empty : "개");
        _frame.AddFramed(FormatRow(
            canAfford ? _frame.Accent(marker) : ScreenFrame.Colorize(marker, color),
            ScreenFrame.Colorize(GetScaleName(scale.Scale), color),
            code,
            ScreenFrame.Colorize(TerminalFormat.Duration(plan.Seconds), color),
            ScreenFrame.Colorize(packages, color),
            ScreenFrame.Colorize(FormatDecimal("{0:0.##}", plan.KnowHow), color)));
    }

    private void AddValue(string name, string value)
    {
        int column = _frame.IsCompact ? CompactPlanValueColumn : PlanValueColumn;
        _frame.AddFramed($"{name}{TerminalColumns.At(column)}{value}");
    }

    // 끝난 빌드로 얻은 것을 넣는다
    public void AddResult(List<string> lines, BuildJob job)
    {
        // 1이 아닌 배율만 계산식에 보임
        BuildPlan plan = job.Plan;
        string formula = $"기본 {TerminalFormat.Number(plan.Scale.BasePackages)} × 품질 {FormatDecimal("{0:0.00}", plan.Quality)}";
        if (plan.ProductionFactor > 1d)
        {
            formula += $" × 생산량 {FormatDecimal("{0:0.00}", plan.ProductionFactor)}";
        }

        if (plan.EngineFactor > 1d)
        {
            formula += $" × 엔진 {FormatDecimal("{0:0.00}", plan.EngineFactor)}";
        }

        if (plan.BugFactor < 1d)
        {
            formula += $" × 치명 버그 {FormatDecimal("{0:0.00}", plan.BugFactor)}";
        }

        lines.Add($"<color={SuccessColor}>{GetScaleName(plan.Scale.Scale)} 빌드 완료</color>");
        lines.Add($"패키지 {TerminalFormat.Number(plan.Packages)}개 ({formula})");

        // 보관 한계치를 넘은 패키지는 버려졌다고 알림
        double wasted = plan.Packages - job.GainedPackages;
        if (wasted > 0d)
        {
            lines.Add($"<color={WarningColor}>보관할 곳이 없어 {TerminalFormat.Number(wasted)}개를 버렸습니다.</color>");
        }

        if (plan.IsHallucinating && !plan.IsHallucinationBlocked)
        {
            lines.Add($"<color={WarningColor}>할루시네이션으로 품질이 크게 떨어졌습니다.</color>");
        }

        AddBugResult(lines, plan);
        if (!plan.IsByAgent)
        {
            lines.Add($"노하우 {FormatDecimal("{0:+0.##;-0.##;0}", plan.KnowHow)}");
        }

        if (plan.Reputation != 0d)
        {
            lines.Add($"출시 대기 평판 {FormatDecimal("{0:+0.##;-0.##;0}", plan.Reputation)}");
        }
    }

    // 빌드에 들어간 버그와 테스트 케이스로 막은 버그를 넣는다
    private static void AddBugResult(List<string> lines, BuildPlan plan)
    {
        if (plan.RemainingBugs.Count > 0)
        {
            lines.Add($"<color={WarningColor}>함께 출시된 버그 {BugText.FormatCounts(plan.RemainingBugs)}</color>");
        }

        if (plan.BlockedBugs > 0)
        {
            lines.Add($"테스트 케이스로 버그 {plan.BlockedBugs}개를 막았습니다.");
        }
    }

    // 표의 한 줄을 폭에 맞는 칸에 놓는다
    private string FormatRow(
        string number, string name, string code, string time, string packages, string knowHow)
    {
        if (_frame.IsCompact)
        {
            return $"{number}{TerminalColumns.At(CompactNameColumn)}{name}"
                + $"{TerminalColumns.At(CompactCodeColumn)}{code}{TerminalColumns.At(CompactTimeColumn)}{time}"
                + $"{TerminalColumns.At(CompactPackageColumn)}{packages}";
        }

        return $"{number}{TerminalColumns.At(NameColumn)}{name}{TerminalColumns.At(CodeColumn)}{code}"
            + $"{TerminalColumns.At(TimeColumn)}{time}{TerminalColumns.At(PackageColumn)}{packages}"
            + $"{TerminalColumns.At(KnowHowColumn)}{knowHow}";
    }

    private static string FormatDecimal(string format, double value)
    {
        return string.Format(CultureInfo.InvariantCulture, format, value);
    }
}
