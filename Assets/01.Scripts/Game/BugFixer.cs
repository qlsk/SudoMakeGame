// 버그를 키 수만큼 고치고 코드를 보상으로 주는 클래스(직접 타이핑과 자동 디버깅이 함께 씀)
public class BugFixer
{
    private readonly GameState _state;

    public BugFixer(GameState state)
    {
        _state = state;
    }

    // 직접 친 키 1번만큼 고치고, 다 고쳤으면 받은 코드를 reward에 담고 true를 돌려준다
    public bool Type(Bug bug, out double reward)
    {
        reward = 0d;
        if (bug.State != BugState.Open)
        {
            return false;
        }

        // 몰입은 code에서 타이핑할 때와 같이 참
        _state.RecordKeystroke();
        return Advance(bug, out reward);
    }

    // 타이핑 기록 없이 키 1번만큼 고치고, 다 고쳤으면 받은 코드를 reward에 담고 true를 돌려준다
    public bool Advance(Bug bug, out double reward)
    {
        reward = 0d;
        if (bug.State != BugState.Open)
        {
            return false;
        }

        bug.FixProgress++;
        if (bug.FixProgress < bug.Balance.FixAmount)
        {
            return false;
        }

        // 고친 순간의 키당 코드로 보상을 계산(크리티컬은 터뜨리지 않고 평균값으로 곱함)
        _state.Bugs.Remove(bug);
        reward = _state.CodePerKey
            * bug.Balance.RewardKeys
            * _state.CodeCriticalAverage
            * _state.BugRewardMultiplier;
        _state.Add(ResourceType.Code, reward);

        // 리팩터링은 이번 보상이 아니라 다음 키부터 붙음
        _state.StartRefactoring();
        return true;
    }

    // 이어서 고칠 가장 오래된 버그를 찾는다(이슈 트래커를 배우지 않았거나 남은 버그가 없으면 null)
    public Bug FindNext()
    {
        bool hasNext = _state.HasSkill(SkillType.IssueTracker) && _state.Bugs.Items.Count > 0;
        return hasNext ? _state.Bugs.Items[0] : null;
    }
}
