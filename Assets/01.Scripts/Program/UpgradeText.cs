using System;
using System.Collections.Generic;
using System.Globalization;

// upgrade에서 보일 이득과 패널티 문구를 현재 게임 상태로 만드는 클래스(문구 기준은 GDD 3.6, 8.4)
public class UpgradeText
{
    private const double SecondsPerHour = 3600d;

    private readonly GameState _state;

    public UpgradeText(GameState state)
    {
        _state = state;
    }

    // 지금 레벨에서 얻는 이득을 돌려준다(아직 사지 않았으면 1레벨 기준, 한계치는 다음 레벨과 비교)
    public string GetGain(UpgradeBalance upgrade)
    {
        // 버그 분류는 레벨마다 심각도가 바뀌어 문구를 따로 만듦
        int level = GetShownLevel(upgrade.Type);
        if (upgrade.Type == UpgradeType.BugTriage)
        {
            return $"wontfix {BugText.GetSeverityName(BugFixer.GetMaxWontfixSeverity(level))}까지";
        }

        return string.IsNullOrEmpty(upgrade.GainText)
            ? GetProductionGain(upgrade.Type, level) ?? GetLimitGain(upgrade.Type)
            : FillValues(upgrade.GainText, upgrade.EffectPerLevel, level);
    }

    // 지금 레벨에서 붙는 패널티를 돌려준다(아직 사지 않았으면 1레벨 기준, 없으면 빈 글자)
    public string GetPenalty(UpgradeBalance upgrade)
    {
        int level = GetShownLevel(upgrade.Type);
        if (upgrade.Type == UpgradeType.BugTriage)
        {
            return GetTriagePenalty(level);
        }

        // 버그는 QA 지식을 배운 뒤부터 생김
        if (upgrade.Type == UpgradeType.OpenSource && !_state.HasKnowledge(KnowledgeType.QualityAssurance))
        {
            return string.Empty;
        }

        return string.IsNullOrEmpty(upgrade.PenaltyText)
            ? GetProductionPenalty(upgrade.Type, level)
            : FillValues(upgrade.PenaltyText, upgrade.PenaltyPerLevel, level);
    }

    // 문구의 표시를 레벨만큼 쌓인 값으로 바꾼다(부호는 문구에 적음)
    private static string FillValues(string text, double perLevel, int level)
    {
        // {reduction}은 레벨마다 곱하는 감소, 나머지는 레벨마다 더하는 값
        double total = perLevel * level;
        double reduction = 1d - Math.Pow(1d - perLevel, level);
        return text
            .Replace("{percent}", Format("{0:#,0.#}%", total * 100d))
            .Replace("{reduction}", Format("{0:#,0.#}%", reduction * 100d))
            .Replace("{amount}", Format("{0:#,0.##}", total))
            .Replace("{perHour}", Format("{0:#,0.##}/시간", total * SecondsPerHour));
    }

    // 새로 쓸 수 있는 심각도의 개당 팬 감소를 릴리스 노트까지 반영해 만든다
    private string GetTriagePenalty(int level)
    {
        BugSeverity severity = BugFixer.GetMaxWontfixSeverity(level);
        foreach (BugSeverityBalance bug in _state.Balance.BugSeverities)
        {
            if (bug.Severity == severity)
            {
                double penalty = bug.WontfixFanPenalty * _state.GetReductionMultiplier(UpgradeType.ReleaseNotes);
                string loss = Format("{0:+#,0.#;-#,0.#;0}%", -penalty * 100d);
                return $"{BugText.GetSeverityName(severity)}당 팬 {loss}";
            }
        }

        return string.Empty;
    }

    // 이득과 패널티를 계산할 레벨을 구한다
    private int GetShownLevel(UpgradeType type)
    {
        return Math.Max(1, _state.GetUpgradeLevel(type));
    }

    // 초당 생산하는 업그레이드의 이득을 만든다(생산하지 않으면 null)
    private string GetProductionGain(UpgradeType type, int level)
    {
        ProductionBalance production = FindProduction(type);
        return production == null || production.OutputPerLevel == 0d
            ? null
            : FormatRate(production.Output, _state.GetProductionRate(production, level));
    }

    // 초당 재화가 줄어드는 패널티를 만든다(없으면 빈 글자)
    private string GetProductionPenalty(UpgradeType type, int level)
    {
        ProductionBalance production = FindProduction(type);
        return production == null || production.DrainPerLevel == 0d
            ? string.Empty
            : FormatRate(production.Drain, -production.DrainPerLevel * level);
    }

    // 한계치 업그레이드의 지금 한계치와 다음 레벨의 한계치를 만든다
    private string GetLimitGain(UpgradeType type)
    {
        foreach (ResourceBalance resource in _state.Balance.Resources)
        {
            // 올릴 수 없는 한계치는 업그레이드 칸을 쓰지 않으므로 다음 레벨과 값이 같음
            int level = _state.GetUpgradeLevel(type);
            double current = _state.GetLimitAtLevel(resource.Type, level);
            double next = _state.GetLimitAtLevel(resource.Type, level + 1);
            if (resource.LimitUpgrade == type && next > current)
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} {1:#,0.##} > {2:#,0.##}",
                    resource.DisplayName,
                    current,
                    next);
            }
        }

        throw new ArgumentOutOfRangeException(nameof(type), type, "이득 설명이 없는 업그레이드입니다.");
    }

    private ProductionBalance FindProduction(UpgradeType type)
    {
        IReadOnlyList<ProductionBalance> productions = _state.Balance.Productions;
        foreach (ProductionBalance production in productions)
        {
            if (production.Upgrade == type)
            {
                return production;
            }
        }

        return null;
    }

    // 초당 증감량을 만든다(돈과 코드는 초당, 천천히 쌓이는 나머지는 시간당)
    private string FormatRate(ResourceType type, double perSecond)
    {
        string rate = type is ResourceType.Money or ResourceType.Code
            ? Format("{0:+#,0.###;-#,0.###;0}/초", perSecond)
            : FormatPerHour(perSecond);
        return $"{_state.GetResource(type).DisplayName} {rate}";
    }

    private static string FormatPerHour(double perSecond)
    {
        return Format("{0:+#,0.##;-#,0.##;0}/시간", perSecond * SecondsPerHour);
    }

    private static string Format(string format, double value)
    {
        return string.Format(CultureInfo.InvariantCulture, format, value);
    }
}
