using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.InputSystem;

// 명령어로 AI Agent를 사고 업무에 배치하는 프로그램
public class AiProgram : IProgram
{
    // 화면을 다시 그리는 간격(초)
    private const float RefreshSeconds = 0.2f;

    private const string Prompt = "(ai)";
    private const string BuyCommand = "buy";
    private const string AssignCommand = "assign";

    private static readonly char[] Separators = { ' ', '\t' };

    private readonly GameState _state;
    private readonly CostText _costText;
    private readonly AiScreen _screen;

    // pane을 하나 더 띄울 수 있는지 알려 주는 함수
    private readonly Func<bool> _hasPaneRoom;

    // 새로 만든 화면 줄과 지금 보이는 화면 줄
    private List<string> _lines = new();
    private List<string> _shownLines = new();

    private TerminalSession _session;

    // 마지막으로 실행한 명령어의 결과와 마지막으로 그린 뒤 흐른 시간
    private string _message = string.Empty;
    private float _elapsedSeconds;

    public AiProgram(GameState state, Func<bool> hasPaneRoom)
    {
        _state = state;
        _costText = new CostText(state);
        _screen = new AiScreen(state);
        _hasPaneRoom = hasPaneRoom;
    }

    public void Start(TerminalSession session)
    {
        // 현황을 보이고 명령어를 입력받음
        _session = session;
        _session.SetStatus(ProgramNames.Ai);
        Render();
        _session.EnableLineInput(Prompt);
    }

    public void HandleKey(Key key)
    {
        // 명령어는 입력줄로 받으므로 키 하나씩은 쓰지 않음
    }

    public void HandleLine(string line)
    {
        string[] tokens = line.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return;
        }

        // 명령어를 실행하고 결과를 현황 아래에 보임
        _message = Execute(tokens);
        Render();
    }

    public void Tick(float deltaTime)
    {
        // 정해진 간격마다 최신 값으로 다시 그림
        _elapsedSeconds += deltaTime;
        if (_elapsedSeconds >= RefreshSeconds)
        {
            Render();
        }
    }

    public void Interrupt()
    {
        // 배치한 Agent는 계속 일하므로 정리할 것이 없음
    }

    // 명령어를 이름에 맞게 실행하고 결과를 돌려준다
    private string Execute(string[] tokens)
    {
        return tokens[0] switch
        {
            BuyCommand when tokens.Length == 1 => Buy(),
            AssignCommand => Assign(tokens),
            _ => $"알 수 없는 명령어입니다: <noparse>{string.Join(" ", tokens)}</noparse>",
        };
    }

    // Agent를 1명 사고 결과를 돌려준다
    private string Buy()
    {
        AgentTeam agents = _state.Agents;
        if (agents.Count >= agents.MaxCount)
        {
            return agents.MaxCount >= _state.Balance.MaxPanes
                ? $"Agent는 최대 {agents.MaxCount}명입니다."
                : "RAM이 부족합니다. (upgrade RAM 필요)";
        }

        string shortage = _costText.GetShortage(agents.GetCosts());
        return agents.TryBuy() ? $"Agent를 샀습니다. (보유 {agents.Count}명)" : $"부족: {shortage}";
    }

    // 업무에 배치한 Agent 수를 바꾸고 결과를 돌려준다
    private string Assign(string[] tokens)
    {
        if (tokens.Length != 3
            || !TryParseTask(tokens[1], out AgentTask task)
            || !int.TryParse(tokens[2], out int count)
            || count < 0)
        {
            return "사용법: assign build 2 (0이면 빼기)";
        }

        // 처음 배치하는 업무는 pane을 띄울 자리가 필요
        AgentTeam agents = _state.Agents;
        int assigned = agents.GetAssigned(task);
        if (count - assigned > agents.IdleCount)
        {
            return $"대기 중인 Agent가 부족합니다. (대기 {agents.IdleCount}명)";
        }

        if (assigned == 0 && count > 0 && !_hasPaneRoom())
        {
            return "화면 자리가 없습니다. Ctrl + W로 닫거나 RAM을 사세요.";
        }

        agents.TryAssign(task, count);
        string name = AgentText.GetName(task);
        return count > 0 ? $"{name}에 {count}명을 배치했습니다." : $"{name}에서 모두 뺐습니다.";
    }

    // 업무 이름(code, build, release, debug)을 업무로 바꾼다
    private static bool TryParseTask(string name, out AgentTask task)
    {
        foreach (AgentTask candidate in Enum.GetValues(typeof(AgentTask)))
        {
            if (AgentText.GetCommand(candidate) == name)
            {
                task = candidate;
                return true;
            }
        }

        task = default;
        return false;
    }

    // 달라진 내용이 있을 때만 현황과 마지막 결과를 그린다
    private void Render()
    {
        _elapsedSeconds = 0f;
        _screen.Build(_lines, _session.Columns);
        if (_message.Length > 0)
        {
            _lines.Add(string.Empty);
            _lines.Add(_message);
        }

        if (!_lines.SequenceEqual(_shownLines))
        {
            _session.SetScreen(_lines);
            (_lines, _shownLines) = (_shownLines, _lines);
        }
    }
}
