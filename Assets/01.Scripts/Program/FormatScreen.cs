using System;
using System.Collections.Generic;
using System.Globalization;

// format에서 포맷 조건과 포맷 업그레이드 표의 줄을 만드는 클래스
public class FormatScreen
{
    // 표에서 이름, 비용, 효과, 상태가 시작하는 칸
    private const int NameColumn = 4;
    private const int CostColumn = 14;
    private const int EffectColumn = 28;
    private const int StateColumn = 57;

    // 표를 넣을 수 있는 최소 폭과, 그보다 좁을 때 시작하는 칸(효과는 다음 줄)
    private const int FullColumns = 70;
    private const int CompactNameColumn = 2;
    private const int CompactCostColumn = 9;
    private const int CompactStateColumn = 17;

    // 현황에서 값이 시작하는 칸
    private const int ValueColumn = 10;

    private const string SuccessColor = "#3FB950";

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

    // 포맷 조건, 업그레이드 표, 명령어 안내를 넣는다
    public void Build(List<string> lines, int columns)
    {
        lines.Clear();
        AddSummary(lines);
        lines.Add(string.Empty);

        bool isCompact = columns < FullColumns;
        if (!isCompact)
        {
            lines.Add(FormatRow("#", "이름", "비용", "효과", "상태"));
        }

        IReadOnlyList<FormatUpgradeBalance> upgrades = _state.Balance.FormatUpgrades;
        for (int i = 0; i < upgrades.Count; i++)
        {
            AddUpgrade(lines, upgrades[i], i + 1, isCompact);
        }

        lines.Add(string.Empty);
        lines.Add("format  포맷");
        lines.Add("buy     다음 업그레이드 구매");
    }

    // 포맷하기 전에 사라지는 것과 남는 것을 알려 준다
    public void BuildConfirm(List<string> lines)
    {
        lines.Clear();
        lines.Add("포맷하면 처음부터 다시 시작합니다.");
        lines.Add(string.Empty);
        lines.Add($"<color={CostText.ShortageColor}>사라짐</color>");
        lines.Add("  재화, 능력치, 팬");
        lines.Add("  업그레이드, AI Agent");
        lines.Add("  진행 중인 빌드, 버그");
        lines.Add($"<color={SuccessColor}>남음</color>");
        lines.Add("  배운 지식, build.log");
        lines.Add("  권한 조각, 포맷 업그레이드");
        lines.Add(string.Empty);
        lines.Add($"권한 조각 +{_rules.GetFragments()}");
    }

    // 포맷 횟수, 누적 팬, 권한 조각을 넣는다
    private void AddSummary(List<string> lines)
    {
        string fans = $"{TerminalFormat.Number(_state.GetAmount(ResourceType.Fans))}"
            + $" / {TerminalFormat.Number(_rules.RequiredFans)}";
        string fragments = TerminalFormat.Number(_state.GetAmount(ResourceType.PermissionFragment));
        if (_rules.CanFormat)
        {
            fans = $"<color={SuccessColor}>{fans}</color>";
            fragments += $" (포맷하면 +{_rules.GetFragments()})";
        }

        lines.Add($"포맷 {_state.FormatCount}회");
        AddValue(lines, "누적 팬", fans);
        if (!_rules.CanFormat)
        {
            AddValue(lines, "남은 팬", FormatMissingFans());
        }

        AddValue(lines, "권한 조각", fragments);
    }

    // 조건까지 남은 팬을 표시한다(1명 미만이 남거나 줄여서 표시해도 적어 보이지 않게 올림)
    public string FormatMissingFans()
    {
        return TerminalFormat.Compact(Math.Ceiling(_rules.MissingFans), "0", roundUp: true);
    }

    // 업그레이드 하나의 비용, 효과, 상태를 넣는다
    private void AddUpgrade(List<string> lines, FormatUpgradeBalance upgrade, int number, bool isCompact)
    {
        string name = GetName(upgrade.Type);
        if (isCompact)
        {
            lines.Add($"{number}{At(CompactNameColumn)}{name}{At(CompactCostColumn)}조각 {upgrade.Cost}"
                + $"{At(CompactStateColumn)}{GetState(upgrade)}");
            lines.Add($"{At(CompactNameColumn)}{GetEffect(upgrade)}");
            return;
        }

        lines.Add(FormatRow($"{number}", name, $"권한 조각 {upgrade.Cost}", GetEffect(upgrade), GetState(upgrade)));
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

    private static void AddValue(List<string> lines, string name, string value)
    {
        lines.Add($"{name}{At(ValueColumn)}{value}");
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
