using System;
using System.Collections.Generic;

// 버그를 직접 고쳐 보상을 주는 클래스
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

        // 목록에서 빼고 심각도에 맞는 보상을 줌
        _state.Bugs.Remove(bug, BugState.Fixed);
        AddReward(rewards, ResourceType.Code, _state.CodePerKey * bug.Balance.FixCodeKeys);
        foreach (ResourceAmount reward in bug.Balance.FixRewards)
        {
            AddReward(rewards, reward.Type, reward.Amount);
        }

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
