using System.Collections.Generic;
using UnityEngine.InputSystem;

// 지식 목록을 보여 주고 방향키로 고른 지식을 Enter로 배우는 프로그램
public class LearnProgram : IProgram, ISelectionProgram
{
    // 재화 값을 다시 그리는 간격(초)
    private const float RefreshSeconds = 0.2f;

    // 배운 지식 수와 조작 안내를 상태 줄에 함께 넣을 수 있는 최소 폭
    private const int FullStatusColumns = 56;
    private const string FullKeyHint = "↑ / ↓ 이동  Enter 해금";
    private const string CompactKeyHint = "Enter 해금";

    private readonly GameState _state;
    private readonly LearnScreen _screen;
    private readonly CostText _costText;

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

    private TerminalSession _session;

    // 마지막 Enter의 결과로 화면 아래에 보일 안내
    private string _message = string.Empty;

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
        // 첫 화면을 그림(키를 하나씩 받으므로 입력줄은 켜지 않음)
        _session = session;
        Render();
    }

    public void HandleKey(Key key)
    {
        switch (key)
        {
            case Key.UpArrow:
                MoveSelection(-1);
                break;
            case Key.DownArrow:
                MoveSelection(1);
                break;
            case Key.Enter:
            case Key.NumpadEnter:
                // 배운 결과나 안내를 화면에 바로 반영
                _message = Learn(_screen.Selected);
                Render();
                break;
        }
    }

    public void HandleLine(string line)
    {
        // 입력줄을 쓰지 않음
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

    // 고른 지식을 옮기고 지난 안내를 지운다
    public void MoveSelection(int direction)
    {
        _message = string.Empty;
        _screen.MoveSelection(direction);
        Render();
    }

    // 고른 지식을 배우고 결과 안내를 돌려준다
    private string Learn(KnowledgeBalance knowledge)
    {
        // 다른 pane에서 방금 배웠으면 비용을 두 번 내지 않음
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

        // 배운 지식은 맨 아래로 내려가므로 이어서 배울 수 있게 옆 항목을 고름
        _screen.SelectNeighbor();
        _state.AddKnowledge(knowledge.Type);
        return $"학습 완료: {name}";
    }

    // 현재 값으로 화면을 그린다
    private void Render()
    {
        _elapsedSeconds = 0f;
        _screen.Build(_session.Columns, _session.Rows, _message, _lines);
        _session.SetScreen(_lines);
        ShowStatus();
    }

    // 배운 지식 수와 조작 안내를 상태 줄에 표시한다(좁으면 안내만)
    private void ShowStatus()
    {
        string status = _session.Columns >= FullStatusColumns
            ? $"learn  {_screen.LearnedCount} / {_state.Balance.Knowledge.Count}  {FullKeyHint}"
            : CompactKeyHint;
        if (status != _session.StatusText)
        {
            _session.SetStatus(status);
        }
    }
}
