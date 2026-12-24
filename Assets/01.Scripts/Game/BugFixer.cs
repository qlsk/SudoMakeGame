// 버그를 타이핑으로 고치고 코드를 보상으로 주는 클래스
public class BugFixer
{
    private readonly GameState _state;

    public BugFixer(GameState state)
    {
        _state = state;
    }

    // 키 1번만큼 고치고, 다 고쳤으면 받은 코드를 reward에 담고 true를 돌려준다
    public bool Type(Bug bug, out double reward)
    {
        reward = 0d;
        if (bug.State != BugState.Open)
        {
            return false;
        }

        // 몰입은 code에서 타이핑할 때와 같이 참
        _state.RecordKeystroke();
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
}
