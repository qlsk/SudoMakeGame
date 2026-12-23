using System.Collections.Generic;

// AI Agent가 코드를 쓰는 모습을 보여 주는 화면
public class AgentCodeProgram : AgentProgram
{
    // 업무 속도 1일 때 1초에 써지는 글자 수
    private const double CharactersPerSecond = 15d;

    private readonly SourceWriter _source = new();

    // 아직 쓰지 못하고 남은 1글자 미만의 양
    private double _characters;

    protected override AgentTask Task => AgentTask.Coding;
    protected override IReadOnlyList<string> Lines => _source.Lines;

    public AgentCodeProgram(GameState state) : base(state)
    {
        MarkChanged();
    }

    protected override void Advance(float seconds)
    {
        // 유지비가 없으면 멈춤
        if (State.Agents.IsShortOfUpkeep)
        {
            return;
        }

        // 업무 속도만큼 빠르게 씀
        _characters += CharactersPerSecond * State.Agents.GetSpeed(Task) * seconds;
        int count = (int)_characters;
        if (count > 0)
        {
            _characters -= count;
            _source.Write(count);
            MarkChanged();
        }
    }

    protected override string GetActivity()
    {
        return AgentText.GetActivity(State, Task);
    }
}
