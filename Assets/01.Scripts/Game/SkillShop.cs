using System;

// 스킬의 다음 레벨 비용을 계산하고 구매를 처리하는 클래스(규칙은 GDD 3.5, 8.3)
public class SkillShop
{
    // 소수 오차로 비용이 1 더 올라가지 않게 하는 허용치
    private const double RoundingTolerance = 1e-6;

    private readonly GameState _state;
    private readonly UnlockRules _rules;

    public SkillShop(GameState state)
    {
        _state = state;
        _rules = new UnlockRules(state);
    }

    // 더 살 수 없는 레벨인지 확인한다
    public bool IsMaxLevel(SkillBalance skill)
    {
        return _state.GetSkillLevel(skill.Type) >= skill.MaxLevel;
    }

    // 이정표 스킬에 필요한 누적 팬을 채웠는지 확인한다(팬은 쓰지 않음)
    public bool HasEnoughFans(SkillBalance skill)
    {
        return _state.GetAmount(ResourceType.Fans) >= skill.RequiredFans;
    }

    // 다음 레벨을 사는 비용을 구한다(첫 비용 × 상승률^레벨, 소수는 올림)
    public ResourceAmount GetCost(SkillBalance skill)
    {
        double amount = skill.Cost.Amount * Math.Pow(skill.CostGrowth, _state.GetSkillLevel(skill.Type));
        return new ResourceAmount(skill.Cost.Type, Math.Ceiling(amount - RoundingTolerance));
    }

    // 지금 살 수 있는 스킬인지 확인한다
    public bool CanBuy(SkillBalance skill)
    {
        return _rules.IsSkillUnlocked(skill)
            && !IsMaxLevel(skill)
            && HasEnoughFans(skill)
            && _state.CanAfford(GetCost(skill));
    }

    // 비용을 내고 레벨을 1 올린다(살 수 없으면 아무것도 내지 않고 false)
    public bool TryBuy(SkillBalance skill)
    {
        if (!CanBuy(skill))
        {
            return false;
        }

        _state.TrySpend(GetCost(skill));
        _state.AddSkillLevel(skill.Type);
        _state.RaiseEffect(GameEffect.Purchase);
        return true;
    }
}
