using System;
using System.Collections.Generic;

// 업그레이드의 다음 레벨 비용을 계산하고 구매를 처리하는 클래스(규칙은 GDD 3.6, 8.4)
public class UpgradeShop
{
    // 소수 오차로 패키지 비용이 1개 더 올라가지 않게 하는 허용치
    private const double RoundingTolerance = 1e-6;

    // 비용을 남기는 소수 자릿수
    private const int CostDecimals = 2;

    private readonly GameState _state;

    public UpgradeShop(GameState state)
    {
        _state = state;
    }

    // 더 살 수 없는 레벨인지 확인한다(최대 레벨이 0이면 제한 없음)
    public bool IsMaxLevel(UpgradeBalance upgrade)
    {
        return upgrade.MaxLevel > 0 && _state.GetUpgradeLevel(upgrade.Type) >= upgrade.MaxLevel;
    }

    // 다음 레벨을 사는 비용을 구한다
    public List<ResourceAmount> GetCosts(UpgradeBalance upgrade)
    {
        double growth = Math.Pow(upgrade.CostGrowth, _state.GetUpgradeLevel(upgrade.Type));
        List<ResourceAmount> costs = new();
        foreach (ResourceAmount cost in upgrade.Costs)
        {
            costs.Add(new ResourceAmount(cost.Type, GrowCost(cost, growth)));
        }

        return costs;
    }

    // 비용을 내고 레벨을 1 올린다(모자라거나 최대 레벨이면 아무것도 내지 않고 false)
    public bool TryBuy(UpgradeBalance upgrade)
    {
        if (IsMaxLevel(upgrade) || !_state.TrySpend(GetCosts(upgrade)))
        {
            return false;
        }

        _state.AddUpgradeLevel(upgrade.Type);
        return true;
    }

    // 레벨만큼 오른 비용 하나를 구한다
    private static double GrowCost(ResourceAmount cost, double growth)
    {
        return cost.Type switch
        {
            // 능력치 비용은 오르면 한계치를 넘어 살 수 없게 되므로 고정
            ResourceType.CodingPower or ResourceType.PlanningPower or ResourceType.MarketingPower => cost.Amount,

            // 패키지는 낱개로만 셀 수 있으므로 올림
            ResourceType.Package => Math.Ceiling(cost.Amount * growth - RoundingTolerance),
            _ => Math.Round(cost.Amount * growth, CostDecimals, MidpointRounding.AwayFromZero),
        };
    }
}
