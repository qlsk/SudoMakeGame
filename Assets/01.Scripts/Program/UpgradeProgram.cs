using System.Collections.Generic;
using UnityEngine.InputSystem;

// 상점 표를 보여 주고 방향키로 고른 업그레이드를 Enter로 사는 프로그램
public class UpgradeProgram : IProgram, ISelectionProgram
{
    // 재화 값을 다시 그리는 간격(초)
    private const float RefreshSeconds = 0.2f;

    // 프로그램 이름과 조작 안내를 상태 줄에 함께 넣을 수 있는 최소 폭
    private const int FullStatusColumns = 56;
    private const string FullStatus = "upgrade  ↑ / ↓ 이동  Enter 구매";
    private const string CompactStatus = "Enter 구매";

    private readonly GameState _state;
    private readonly UpgradeShop _shop;
    private readonly UpgradeScreen _screen;
    private readonly CostText _costText;

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

    private TerminalSession _session;

    // 마지막 Enter의 결과로 화면 아래에 보일 안내
    private string _message = string.Empty;

    // 마지막으로 그린 뒤 흐른 시간
    private float _elapsedSeconds;

    public UpgradeProgram(GameState state)
    {
        _state = state;
        _shop = new UpgradeShop(state);
        _screen = new UpgradeScreen(state);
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
                // 산 결과나 안내를 화면에 바로 반영
                _message = Buy(_screen.Selected);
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

    // 고른 업그레이드를 옮기고 지난 안내를 지운다
    public void MoveSelection(int direction)
    {
        _message = string.Empty;
        _screen.MoveSelection(direction);
        Render();
    }

    // 고른 업그레이드를 사고 결과 안내를 돌려준다
    private string Buy(UpgradeBalance upgrade)
    {
        if (upgrade == null)
        {
            return "살 수 있는 업그레이드가 없습니다.";
        }

        string name = upgrade.DisplayName;
        if (_shop.TryBuy(upgrade))
        {
            return $"구매 완료: {name} Lv.{_state.GetUpgradeLevel(upgrade.Type)}";
        }

        // 최대 레벨인 항목도 고를 수 있으므로 재화 부족과 나눠 알림
        return _shop.IsMaxLevel(upgrade)
            ? $"이미 최대 레벨입니다: {name}"
            : $"재화가 부족합니다: {_costText.GetShortage(_shop.GetCosts(upgrade))}";
    }

    // 현재 값으로 화면을 그린다
    private void Render()
    {
        _elapsedSeconds = 0f;
        _screen.Build(_session.Columns, _session.Rows, _message, _lines);
        _session.SetScreen(_lines);
        ShowStatus();
    }

    // 조작 안내를 상태 줄에 표시한다(좁으면 Enter 안내만)
    private void ShowStatus()
    {
        string status = _session.Columns >= FullStatusColumns ? FullStatus : CompactStatus;
        if (status != _session.StatusText)
        {
            _session.SetStatus(status);
        }
    }
}
