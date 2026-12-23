using System;
using System.Collections.Generic;

// 버그를 직접 고쳐 보상을 주거나 wontfix로 넘기는 클래스
public class BugFixer
{
    private readonly GameState _state;

    public BugFixer(GameState state)
    {
        _state = state;
    }

    // 키 1번만큼 고치고, 다 고쳤으면 실제로 받은 보상을 목록에 담고 true를 돌려준다
    public bool Type(Bug bug, List<ResourceAmount> rewards)
    {
        rewards.Clear();
        if (bug.State != BugState.Open)
        {
            return false;
        }

        // 카페인과 몰입은 code에서 타이핑할 때와 같이 바뀜
        _state.RecordKeystroke();
        bug.FixProgress++;
        if (bug.FixProgress < bug.Balance.FixAmount)
        {
            return false;
        }

        Complete(bug, false, rewards);
        return true;
    }

    // 다 고친 버그를 목록에서 빼고 심각도에 맞는 보상을 준다(AI가 고치면 노하우는 없음)
    public void Complete(Bug bug, bool isByAgent, List<ResourceAmount> rewards)
    {
        rewards.Clear();
        _state.Bugs.Remove(bug, BugState.Fixed);
        AddReward(rewards, ResourceType.Code, _state.CodePerKey * bug.Balance.FixCodeKeys);
        foreach (ResourceAmount reward in bug.Balance.FixRewards)
        {
            if (!isByAgent || reward.Type != ResourceType.KnowHow)
            {
                AddReward(rewards, reward.Type, reward.Amount);
            }
        }
    }

    // 버그 분류 레벨에서 wontfix를 쓸 수 있는 가장 높은 심각도를 구한다(0레벨 경미, 1레벨 보통, 2레벨 치명)
    public static BugSeverity GetMaxWontfixSeverity(int triageLevel)
    {
        return (BugSeverity)Math.Min(triageLevel, (int)BugSeverity.Critical);
    }

    // 이 심각도의 버그를 wontfix로 넘길 수 있는지 확인한다
    public bool CanWontfix(BugSeverity severity)
    {
        return _state.HasKnowledge(KnowledgeType.IssueTracker)
            && severity <= GetMaxWontfixSeverity(_state.GetUpgradeLevel(UpgradeType.BugTriage));
    }

    // 버그를 기능이라고 선언해 없애고 실제로 받은 아이디어를 돌려준다(쓸 수 없는 심각도면 false)
    public bool TryWontfix(Bug bug, out double ideas)
    {
        ideas = 0d;
        if (bug.State != BugState.Open || !CanWontfix(bug.Severity))
        {
            return false;
        }

        _state.Bugs.Remove(bug, BugState.Wontfix);
        ideas = _state.Add(ResourceType.Idea, _state.Balance.WontfixIdeaReward);
        return true;
    }

    // 보상을 주고 한계치 안에서 실제로 받은 양을 담는다
    private void AddReward(List<ResourceAmount> rewards, ResourceType type, double amount)
    {
        if (amount > 0d)
        {
            rewards.Add(new ResourceAmount(type, _state.Add(type, amount)));
        }
    }
}
