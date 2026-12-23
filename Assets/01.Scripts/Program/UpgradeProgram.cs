using System.Collections.Generic;
using UnityEngine.InputSystem;

// 상점 표를 보여 주고 번호로 업그레이드를 사는 프로그램
public class UpgradeProgram : IProgram
{
    // 재화 값을 다시 그리는 간격(초)
    private const float RefreshSeconds = 0.2f;

    private const string StatusText = "upgrade";

    private readonly GameState _state;
    private readonly UpgradeShop _shop;
    private readonly UpgradeScreen _screen;
    private readonly CostText _costText;

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

    private TerminalSession _session;

    // 마지막 입력의 결과로 화면 아래에 보일 안내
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
        // 첫 화면을 그리고 번호를 입력받음
        _session = session;
        _session.SetStatus(StatusText);
        Render();
        _session.EnableLineInput("살 번호:");
    }

    public void HandleKey(Key key)
    {
        // 번호는 입력줄로 받으므로 키 하나씩은 쓰지 않음
    }

    public void HandleLine(string line)
    {
        // 산 결과나 안내를 화면에 바로 반영
        _message = Buy(line);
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

    // 입력한 번호의 업그레이드를 사고 결과 안내를 돌려준다
    private string Buy(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return string.Empty;
        }

        // 화면에 보이는 번호로 업그레이드를 찾음
        IReadOnlyList<UpgradeBalance> choices = _screen.Choices;
        if (!int.TryParse(line.Trim(), out int number) || number < 1 || number > choices.Count)
        {
            return $"1부터 {choices.Count} 사이의 번호를 입력하세요.";
        }

        UpgradeBalance upgrade = choices[number - 1];
        string name = UpgradeText.GetName(upgrade.Type);
        if (_shop.TryBuy(upgrade))
        {
            return $"구매 완료: {name} Lv.{_state.GetUpgradeLevel(upgrade.Type)}";
        }

        // 다른 pane에서 방금 최대 레벨까지 샀을 수도 있음
        return _shop.IsMaxLevel(upgrade)
            ? $"이미 최대 레벨입니다: {name}"
            : $"재화가 부족합니다: {_costText.GetShortage(_shop.GetCosts(upgrade))}";
    }

    // 현재 값으로 화면을 그린다
    private void Render()
    {
        _elapsedSeconds = 0f;
        _screen.Build(_session.Columns, _message, _lines);
        _session.SetScreen(_lines);
    }
}
