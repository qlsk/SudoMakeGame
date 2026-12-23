// AI Agent가 배포한 결과를 보여 주는 화면
public class AgentReleaseProgram : AgentProgram
{
    protected override AgentTask Task => AgentTask.Release;

    public AgentReleaseProgram(GameState state) : base(state)
    {
    }

    protected override void Subscribe()
    {
        Work.Released += OnReleased;
    }

    protected override void Unsubscribe()
    {
        Work.Released -= OnReleased;
    }

    protected override string GetActivity()
    {
        return AgentText.GetActivity(State, Task);
    }

    private void OnReleased(ReleaseResult result)
    {
        if (result == null)
        {
            Log("배포할 패키지가 없습니다.");
            return;
        }

        Log($"<color={SuccessColor}>배포 {TerminalFormat.Number(result.Packages)}개</color>"
            + $"  수익 +{TerminalFormat.Number(result.Revenue)}  팬 +{TerminalFormat.Number(result.Fans)}");
    }
}
