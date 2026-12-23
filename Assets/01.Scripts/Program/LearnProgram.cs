using System.Collections.Generic;
using UnityEngine.InputSystem;

// 지식 목록을 보여 주고, 해금 모드에서 번호로 배우고 상세 보기 모드에서 내용을 살펴보는 프로그램
public class LearnProgram : IProgram, IModeProgram
{
    // 재화 값을 다시 그리는 간격(초)
    private const float RefreshSeconds = 0.2f;

    private const string Prompt = "배울 번호:";

    // 배운 지식 수와 모드 전환 안내를 상태 줄에 함께 넣을 수 있는 최소 폭
    private const int FullStatusColumns = 56;
    private const string FullModeHint = "Ctrl + Q 모드 전환";
    private const string CompactModeHint = "Ctrl+Q 모드 전환";

    private readonly GameState _state;
    private readonly LearnScreen _screen;
    private readonly CostText _costText;

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

    private TerminalSession _session;

    // 마지막 입력의 결과로 화면 아래에 보일 안내
    private string _message = string.Empty;

    // 상세 보기 모드인지 여부(아니면 해금 모드)
    private bool _isDetailMode;

    // 마지막으로 그린 뒤 흐른 시간
    private float _elapsedSeconds;

    public LearnProgram(GameState state)
    {
        _state = state;
        _screen = new LearnScreen(state);
        _costText = new CostText(state);
    }

    public void Start(TerminalSession session)
    {
        // 첫 화면을 그리고 번호를 입력받음
        _session = session;
        Render();
        _session.EnableLineInput(Prompt);
    }

    public void HandleKey(Key key)
    {
        // 입력줄이 없는 상세 보기 모드에서만 ↑, ↓로 살펴볼 지식을 옮김
        if (!_isDetailMode || key is not (Key.UpArrow or Key.DownArrow))
        {
            return;
        }

        _screen.MoveSelection(key == Key.UpArrow ? -1 : 1);
        Render();
    }

    public void SwitchMode()
    {
        // 해금 모드에서만 번호 입력줄을 보이고, 지난 안내는 지움
        _isDetailMode = !_isDetailMode;
        _message = string.Empty;
        if (_isDetailMode)
        {
            _session.DisableLineInput();
        }
        else
        {
            _session.EnableLineInput(Prompt);
        }

        Render();
    }

    public void HandleLine(string line)
    {
        // 배운 결과나 안내를 화면에 바로 반영
        _message = Learn(line);
        Render();
    }

    public void Tick(float deltaTime)
    {
        // 정해진 간격마다 최신 재화 값으로 다시 그림
        _elapsedSeconds += deltaTime;
        if (_elapsedSeconds >= RefreshSeconds)
        {
            Render();
        }
    }

    public void Interrupt()
    {
        // 정리할 것이 없음
    }

    // 입력한 번호의 지식을 배우고 결과 안내를 돌려준다
    private string Learn(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return string.Empty;
        }

        // 화면에 보이는 번호로 지식을 찾음
        IReadOnlyList<KnowledgeBalance> choices = _screen.Choices;
        if (choices.Count == 0)
        {
            return "배울 수 있는 지식이 없습니다.";
        }

        if (!int.TryParse(line.Trim(), out int number) || number < 1 || number > choices.Count)
        {
            return $"1부터 {choices.Count} 사이의 번호를 입력하세요.";
        }

        // 다른 pane에서 방금 배웠으면 비용을 두 번 내지 않음
        KnowledgeBalance knowledge = choices[number - 1];
        string name = knowledge.DisplayName;
        if (_state.HasKnowledge(knowledge.Type))
        {
            return $"이미 배운 지식입니다: {name}";
        }

        // 한계치가 모자라면 더 모아도 살 수 없으므로 재화 부족과 나눠 알림
        if (_state.ExceedsLimit(knowledge.Costs))
        {
            return $"용량이 부족합니다: {_costText.GetOverLimit(knowledge.Costs)}";
        }

        if (!_state.TrySpend(knowledge.Costs))
        {
            return $"재화가 부족합니다: {_costText.GetShortage(knowledge.Costs)}";
        }

        _state.AddKnowledge(knowledge.Type);
        return $"학습 완료: {name}";
    }

    // 현재 값으로 화면을 그린다
    private void Render()
    {
        _elapsedSeconds = 0f;
        if (_isDetailMode)
        {
            _screen.BuildDetail(_session.Columns, _session.Rows, _lines);
        }
        else
        {
            _screen.BuildUnlock(_session.Columns, _session.Rows, _message, _lines);
        }

        _session.SetScreen(_lines);
        ShowStatus();
    }

    // 배운 지식 수와 모드 전환 안내를 상태 줄에 표시한다(좁으면 안내만)
    private void ShowStatus()
    {
        string status = _session.Columns >= FullStatusColumns
            ? $"learn  {_screen.LearnedCount} / {_state.Balance.Knowledge.Count}  {FullModeHint}"
            : CompactModeHint;
        if (status != _session.StatusText)
        {
            _session.SetStatus(status);
        }
    }
}
