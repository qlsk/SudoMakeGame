using System.Collections.Generic;
using UnityEngine.InputSystem;

// 명령어로 포맷하고 권한 조각으로 포맷 업그레이드를 사는 프로그램
public class FormatProgram : IProgram
{
    // 화면을 다시 그리는 간격(초)
    private const float RefreshSeconds = 0.2f;

    private const string Prompt = "(format)";
    private const string ConfirmPrompt = "포맷할까요? (yes/no):";
    private const string FormatCommand = "format";
    private const string BuyCommand = "buy";
    private const string ConfirmAnswer = "yes";

    private readonly GameState _state;
    private readonly FormatRules _rules;
    private readonly FormatShop _shop;
    private readonly FormatScreen _screen;

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

    private TerminalSession _session;

    // 포맷할지 묻는 중인지 여부
    private bool _isConfirming;

    // 마지막 명령어의 결과와 마지막으로 그린 뒤 흐른 시간
    private string _message = string.Empty;
    private float _elapsedSeconds;

    public FormatProgram(GameState state)
    {
        _state = state;
        _rules = new FormatRules(state);
        _shop = new FormatShop(state);
        _screen = new FormatScreen(state);
    }

    public void Start(TerminalSession session)
    {
        // 조건과 업그레이드를 보이고 명령어를 입력받음
        _session = session;
        _session.SetStatus(ProgramNames.Format);
        Render();
        _session.EnableLineInput(Prompt);
    }

    public void HandleKey(Key key)
    {
        // 명령어는 입력줄로 받으므로 키 하나씩은 쓰지 않음
    }

    public void HandleLine(string line)
    {
        string text = line.Trim();
        if (_isConfirming)
        {
            Answer(text);
        }
        else if (text.Length > 0)
        {
            Execute(text);
        }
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
        // 확인하기 전에는 아무것도 바뀌지 않으므로 정리할 것이 없음
    }

    // 명령어를 실행한다
    private void Execute(string command)
    {
        switch (command)
        {
            case FormatCommand when _rules.CanFormat:
                // 되돌릴 수 없으므로 한 번 더 물어봄
                _message = string.Empty;
                SetConfirming(true);
                return;
            case FormatCommand:
                _message = $"누적 팬이 {_screen.FormatMissingFans()}명 부족합니다.";
                break;
            case BuyCommand:
                _message = Buy();
                break;
            default:
                _message = $"알 수 없는 명령어입니다: <noparse>{command}</noparse>";
                break;
        }

        Render();
    }

    // yes면 포맷하고, 다른 답이면 취소한다
    private void Answer(string answer)
    {
        if (answer != ConfirmAnswer)
        {
            _message = "포맷을 취소했습니다.";
        }
        else if (_rules.TryFormat(out int fragments))
        {
            // 포맷하기 전의 셸 출력은 지움
            _message = $"포맷했습니다. 권한 조각 +{fragments}";
            _session.ClearOutput();
        }

        SetConfirming(false);
    }

    // 확인 화면을 켜거나 끄고 입력줄의 프롬프트를 바꾼다
    private void SetConfirming(bool isConfirming)
    {
        _isConfirming = isConfirming;
        Render();
        _session.EnableLineInput(isConfirming ? ConfirmPrompt : Prompt);
    }

    // 다음 포맷 업그레이드를 사고 결과를 돌려준다
    private string Buy()
    {
        FormatUpgradeBalance upgrade = _shop.Next;
        if (upgrade == null)
        {
            return "모두 구매했습니다.";
        }

        // 살 수 없으면 이유를 알려 줌
        string name = FormatScreen.GetName(upgrade.Type);
        if (_shop.TryBuyNext())
        {
            return $"구매 완료: {name}";
        }

        int missingFormats = _shop.GetMissingFormats(upgrade);
        return missingFormats > 0
            ? $"{name}: 포맷을 {missingFormats}번 더 해야 열립니다."
            : $"{name}: 권한 조각이 부족합니다.";
    }

    // 확인 중이면 확인 화면, 아니면 현황과 마지막 결과를 그린다
    private void Render()
    {
        _elapsedSeconds = 0f;
        if (_isConfirming)
        {
            _screen.BuildConfirm(_lines);
        }
        else
        {
            _screen.Build(_lines, _session.Columns);
        }

        if (_message.Length > 0)
        {
            _lines.Add(string.Empty);
            _lines.Add(_message);
        }

        _session.SetScreen(_lines);
    }
}
