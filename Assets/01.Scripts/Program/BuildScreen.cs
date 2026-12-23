using System;
using System.Collections.Generic;
using System.Globalization;

// build에서 규모와 재료를 고르는 화면과 결과의 줄을 만드는 클래스
public class BuildScreen
{
    // 표에서 이름, 코드, 시간, 생산 개수, 노하우가 시작하는 칸
    private const int NameColumn = 4;
    private const int CodeColumn = 16;
    private const int TimeColumn = 28;
    private const int PackageColumn = 42;
    private const int KnowHowColumn = 54;

    // 표를 넣을 수 있는 최소 폭과, 그보다 좁을 때 시작하는 칸(노하우는 생략)
    private const int FullColumns = 64;
    private const int CompactNameColumn = 2;
    private const int CompactCodeColumn = 10;
    private const int CompactTimeColumn = 19;
    private const int CompactPackageColumn = 29;

    // 재료를 고르는 화면에서 값이 시작하는 칸
    private const int PlanValueColumn = 12;

    private const string WarningColor = "#F85149";
    private const string SuccessColor = "#3FB950";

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

    // 고를 수 있는 규모를 재료 없이 빌드할 때의 수치와 함께 넣는다
    public void AddScales(List<string> lines, IReadOnlyList<GameScaleBalance> scales, int columns)
    {
        bool isCompact = columns < FullColumns;
        lines.Add($"보유 코드 {TerminalFormat.Number(_state.GetAmount(ResourceType.Code))}");
        if (_state.Bugs.Items.Count > 0)
        {
            lines.Add($"남은 버그 {BugText.FormatCounts(_state.Bugs.Items)}");
        }

        lines.Add(string.Empty);
        lines.Add(FormatRow(isCompact, "#", "규모", "코드", "시간", isCompact ? "개수" : "패키지", "노하우"));

        for (int i = 0; i < scales.Count; i++)
        {
            BuildPlan plan = new(_state, scales[i], default);

            // 코드가 모자란 규모는 필요한 코드를 빨간색으로 표시
            string code = TerminalFormat.Number(plan.RequiredCode);
            if (!_state.CanAfford(plan.Costs))
            {
                code = $"<color={WarningColor}>{code}</color>";
            }

            string packages = TerminalFormat.Number(plan.Packages) + (isCompact ? string.Empty : "개");
            string knowHow = FormatDecimal("{0:0.##}", plan.KnowHow);
            string time = TerminalFormat.Duration(plan.Seconds);
            string name = GetScaleName(scales[i].Scale);
            lines.Add(FormatRow(isCompact, $"{i + 1}", name, code, time, packages, knowHow));
        }
    }

    // 지금까지 고른 재료로 빌드할 때의 수치를 넣는다
    public void AddPlan(List<string> lines, BuildPlan plan)
    {
        lines.Add($"{GetScaleName(plan.Scale.Scale)} 빌드");
        lines.Add(string.Empty);
        string valueStart = TerminalColumns.At(PlanValueColumn);
        lines.Add($"필요 코드{valueStart}{TerminalFormat.Number(plan.RequiredCode)}"
            + $" (보유 {TerminalFormat.Number(_state.GetAmount(ResourceType.Code))})");
        lines.Add($"빌드 시간{valueStart}{TerminalFormat.Duration(plan.Seconds)}");
        lines.Add($"품질{valueStart}{FormatDecimal("{0:0.00}", plan.Quality)}");
        lines.Add($"패키지{valueStart}{TerminalFormat.Number(plan.Packages)}개");
        if (plan.RemainingBugs.Count > 0)
        {
            lines.Add($"버그{valueStart}{BugText.FormatCounts(plan.RemainingBugs)}");
        }

        if (plan.BlockedBugs > 0)
        {
            lines.Add($"테스트{valueStart}버그 {plan.BlockedBugs}개 막음");
        }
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
    private static string FormatRow(
        bool isCompact, string number, string name, string code, string time, string packages, string knowHow)
    {
        if (isCompact)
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
