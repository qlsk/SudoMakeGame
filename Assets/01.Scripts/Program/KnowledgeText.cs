using System.Collections.Generic;
using System.Globalization;

// learn에서 보일 지식의 효과 설명을 밸런스 데이터로 만드는 클래스(GDD 3.5, 8.3)
public static class KnowledgeText
{
    // 배우면 얻는 효과와 해금되는 것을 이어서 돌려준다
    public static string GetEffect(KnowledgeBalance knowledge, BalanceData balance)
    {
        List<string> parts = new();
        if (!string.IsNullOrEmpty(knowledge.EffectText))
        {
            parts.Add(FillValues(knowledge.EffectText, knowledge.Effect, balance));
        }

        string unlocks = GetUnlocks(knowledge, balance);
        if (unlocks.Length > 0)
        {
            parts.Add($"{unlocks} 해금");
        }

        return string.Join(", ", parts);
    }

    // 이 지식으로 열리는 프로그램과 업그레이드를 이어서 돌려준다(없으면 빈 글자)
    private static string GetUnlocks(KnowledgeBalance knowledge, BalanceData balance)
    {
        List<string> unlocks = new();
        if (!string.IsNullOrEmpty(knowledge.UnlockText))
        {
            unlocks.Add(knowledge.UnlockText);
        }

        // 한계치 업그레이드는 재화와 함께 따라오는 것이라 문구가 길어지지 않게 뺌
        List<string> upgrades = new();
        foreach (UpgradeBalance upgrade in balance.Upgrades)
        {
            if (upgrade.UnlockCondition == UnlockCondition.Knowledge
                && upgrade.UnlockKnowledge == knowledge.Type
                && upgrade.Section != UpgradeSection.Limit)
            {
                upgrades.Add(upgrade.DisplayName);
            }
        }

        if (upgrades.Count > 0)
        {
            unlocks.Add($"upgrade {string.Join("·", upgrades)}");
        }

        return string.Join(", ", unlocks);
    }

    // 문구의 표시를 효과 수치로 바꾼다(부호는 문구에 적음)
    private static string FillValues(string text, double effect, BalanceData balance)
    {
        return text
            .Replace("{value}", Format("{0:0.##}", effect))
            .Replace("{increase}", Format("{0:0.##}%", (effect - 1d) * 100d))
            .Replace("{reduction}", Format("{0:0.##}%", (1d - effect) * 100d))
            .Replace("{panes}", Format("{0:0}", balance.BasePanes + effect));
    }

    private static string Format(string format, double value)
    {
        return string.Format(CultureInfo.InvariantCulture, format, value);
    }
}
