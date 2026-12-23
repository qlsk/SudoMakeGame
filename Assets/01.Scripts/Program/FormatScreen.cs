using System;
using System.Collections.Generic;
using System.Globalization;

// format에서 포맷 조건과 포맷 업그레이드 표의 줄을 만드는 클래스
public class FormatScreen
{
    // 테두리가 있는 표에서 이름, 비용, 효과, 상태가 시작하는 칸
    private const int NameColumn = 6;
    private const int CostColumn = 15;
    private const int EffectColumn = 29;
    private const int StateColumn = 57;

    // 좁은 화면에서 시작하는 칸(효과는 다음 줄)
    private const int CompactNameColumn = 2;
    private const int CompactCostColumn = 9;
    private const int CompactStateColumn = 17;

    // 현황과 명령어 안내에서 값이 시작하는 칸
    private const int ValueColumn = 13;
    private const int CompactValueColumn = 10;

    private const int BarLength = 20;

    private const string SuccessColor = "#3FB950";

    // 맨 위에 그리는 format 글자와 대표 색(지워진 디스크처럼 흰색)
    private const string TitleColor = "#F0F6FC";
    private static readonly string[] Art =
    {
        "  __                    _",
        " / _|___ _ _ _ __  __ _| |_",
        "|  _/ _ \\ '_| '  \\/ _` |  _|",
        "|_| \\___/_| |_|_|_\\__,_|\\__|",
    };

    private readonly ScreenFrame _frame = new(ProgramNames.Format, Art, TitleColor);
    private readonly GameState _state;
    private readonly FormatRules _rules;
    private readonly FormatShop _shop;

    public FormatScreen(GameState state)
    {
        _state = state;
        _rules = new FormatRules(state);
        _shop = new FormatShop(state);
    }

    // 함께 해금되는 명령어 이름을 업그레이드 이름으로 쓴다
    public static string GetName(FormatUpgradeType type)
    {
        return type switch
        {
            FormatUpgradeType.ListAll => "ls -a",
            FormatUpgradeType.Unzip => "unzip",
            FormatUpgradeType.Grep => "grep",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "이름이 없는 포맷 업그레이드입니다."),
        };
    }

    // 포맷 조건, 업그레이드 표, 명령어 안내를 넣는다(결과가 있으면 맨 아래에 보임)
    public void Build(List<string> lines, int columns, int rows, string message)
    {
        _frame.Begin(lines, columns, rows);
        _frame.AddBorder("현황");
        AddSummary();

        _frame.AddBorder("포맷 업그레이드");
        if (!_frame.IsCompact)
        {
            string header = FormatRow("#", "이름", "비용", "효과", "상태");
            _frame.AddFramed(ScreenFrame.Colorize(header, CostText.DimColor));
        }

        IReadOnlyList<FormatUpgradeBalance> upgrades = _state.Balance.FormatUpgrades;
        for (int i = 0; i < upgrades.Count; i++)
        {
            AddUpgrade(upgrades[i], i + 1);
        }

        _frame.AddBorder("명령어");
        AddValue(_frame.Accent("format"), "포맷");
        AddValue(_frame.Accent("buy"), "다음 업그레이드 구매");
        Finish(lines, message);
    }

    // 포맷하기 전에 사라지는 것과 남는 것을 알려 준다
    public void BuildConfirm(List<string> lines, int columns, int rows, string message)
    {
        _frame.Begin(lines, columns, rows);
        lines.Add("포맷하면 처음부터 다시 시작합니다.");
        _frame.AddBorder("사라짐", CostText.ShortageColor);
        _frame.AddFramed("재화, 능력치, 팬");
        _frame.AddFramed("업그레이드, AI Agent");
        _frame.AddFramed("진행 중인 빌드, 버그");
        _frame.AddBorder("남음", SuccessColor);
        _frame.AddFramed("배운 지식, build.log");
        _frame.AddFramed("권한 조각, 포맷 업그레이드");
        _frame.AddBorder("받음");
        _frame.AddFramed($"권한 조각 +{_rules.GetFragments()}");
        Finish(lines, message);
    }

    // 마지막 상자를 닫고 결과와 맨 위 이름을 넣는다
    private void Finish(List<string> lines, string message)
    {
        _frame.AddBorder();
        if (message.Length > 0)
        {
            lines.Add(message);
        }

        _frame.InsertFittingHeader();
    }

    // 포맷 횟수, 누적 팬, 권한 조각을 넣는다
    private void AddSummary()
    {
        double currentFans = _state.GetAmount(ResourceType.Fans);
        string fans = $"{TerminalFormat.Number(currentFans)} / {TerminalFormat.Number(_rules.RequiredFans)}";
        string fragments = TerminalFormat.Number(_state.GetAmount(ResourceType.PermissionFragment));
        if (_rules.CanFormat)
        {
            fans = $"<color={SuccessColor}>{fans}</color>";
            fragments += $" (포맷하면 +{_rules.GetFragments()})";
        }

        // 넓으면 조건을 얼마나 채웠는지 막대로도 표시
        if (!_frame.IsCompact)
        {
            fans = $"{_frame.BuildBar(currentFans / _rules.RequiredFans, BarLength)}  {fans}";
        }

        _frame.AddFramed($"포맷 {_state.FormatCount}회");
        AddValue("누적 팬", fans);
        if (!_rules.CanFormat)
        {
            AddValue("남은 팬", FormatMissingFans());
        }

        AddValue("권한 조각", fragments);
    }

    // 조건까지 남은 팬을 표시한다(1명 미만이 남거나 줄여서 표시해도 적어 보이지 않게 올림)
    public string FormatMissingFans()
    {
        return TerminalFormat.Compact(Math.Ceiling(_rules.MissingFans), "0", roundUp: true);
    }

    // 업그레이드 하나의 비용, 효과, 상태를 넣는다
    private void AddUpgrade(FormatUpgradeBalance upgrade, int number)
    {
        string name = GetName(upgrade.Type);
        if (_frame.IsCompact)
        {
            _frame.AddFramed($"{_frame.Accent($"{number}")}{At(CompactNameColumn)}{name}"
                + $"{At(CompactCostColumn)}조각 {upgrade.Cost}{At(CompactStateColumn)}{GetState(upgrade)}");
            _frame.AddFramed($"{At(CompactNameColumn)}{GetEffect(upgrade)}");
            return;
        }

        string row = FormatRow(
            _frame.Accent($"{number}"), name, $"권한 조각 {upgrade.Cost}", GetEffect(upgrade), GetState(upgrade));
        _frame.AddFramed(row);
    }

    // 살 수 있는지, 없으면 무엇이 필요한지 표시한다
    private string GetState(FormatUpgradeBalance upgrade)
    {
        if (_state.HasFormatUpgrade(upgrade.Type))
        {
            return $"<color={SuccessColor}>구매함</color>";
        }

        int missingFormats = _shop.GetMissingFormats(upgrade);
        if (missingFormats > 0)
        {
            return $"<color={CostText.DimColor}>포맷 {missingFormats}번 뒤</color>";
        }

        return _shop.CanAfford(upgrade) ? "구매 가능" : $"<color={CostText.ShortageColor}>조각 부족</color>";
    }

    private string GetEffect(FormatUpgradeBalance upgrade)
    {
        return upgrade.Type == FormatUpgradeType.Grep
            ? $"할루시네이션 확률 {FormatPercent(_state.Balance.HallucinationChance)} -> {FormatPercent(upgrade.Effect)}"
            : string.Format(CultureInfo.InvariantCulture, "생산량 ×{0:0.##}", upgrade.Effect);
    }

    private static string FormatPercent(double value)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0:0.##}%", value * 100d);
    }

    private void AddValue(string name, string value)
    {
        _frame.AddFramed($"{name}{At(_frame.IsCompact ? CompactValueColumn : ValueColumn)}{value}");
    }

    private static string FormatRow(string number, string name, string cost, string effect, string state)
    {
        return $"{number}{At(NameColumn)}{name}{At(CostColumn)}{cost}{At(EffectColumn)}{effect}{At(StateColumn)}{state}";
    }

    private static string At(int column)
    {
        return TerminalColumns.At(column);
    }
}
