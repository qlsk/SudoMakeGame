// AI Agent가 버그를 고친 결과를 보여 주는 화면
public class AgentDebugProgram : AgentProgram
{
    protected override AgentTask Task => AgentTask.Debugging;

    public AgentDebugProgram(GameState state) : base(state)
    {
    }

    protected override void Subscribe()
    {
        Work.BugFixed += OnBugFixed;
        Work.BugHallucinated += OnBugHallucinated;
    }

    protected override void Unsubscribe()
    {
        Work.BugFixed -= OnBugFixed;
        Work.BugHallucinated -= OnBugHallucinated;
    }

    protected override string GetActivity()
    {
        return AgentText.GetActivity(State, Task);
    }

    private void OnBugFixed(Bug bug, bool isHallucinationBlocked)
    {
        if (isHallucinationBlocked)
        {
            Log("테스트 케이스로 할루시네이션을 막았습니다.");
        }

        Log($"<color={SuccessColor}>#{bug.Id} 수정 완료</color>  {bug.Location}");
    }

    private void OnBugHallucinated(Bug bug, Bug created)
    {
        string result = created == null ? string.Empty : $"  새 버그 #{created.Id}";
        Log($"<color={WarningColor}>#{bug.Id} 수정 실패</color>{result}");
    }
}
