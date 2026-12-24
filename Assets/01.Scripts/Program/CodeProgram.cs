using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 아무 키나 누르면 소스 코드가 자동으로 써지고 코드 재화를 얻는 프로그램
public class CodeProgram : IProgram, IFlowProgram
{
    // 키 1번에 써지는 글자 수
    private const int CharactersPerKey = 3;

    // 상태 줄을 줄이지 않고 다 보이는 최소 폭
    private const int FullStatusColumns = 50;

    // 크리티컬로 얻은 코드를 상태 줄에 보이는 시간(초), 크리티컬과 몰입 폭발의 색
    private const float CriticalSeconds = 1.5f;
    private const string CriticalColor = "#E3B341";

    // 커서 옆에 띄우는 코드에서 소수점을 빼기 시작하는 값
    private const double PopupIntegerFrom = 10d;

    // 크리티컬이 터질 때 화면이 흔들리는 거리와 데미지를 끝까지 키웠을 때 더해지는 거리, 시간(초)
    private const float ShakeDistance = 2f;
    private const float ShakeDistanceRange = 2f;
    private const float ShakeSeconds = 0.12f;

    // 몰입이 가득할 때 상태 줄에 보이는 글자
    private const string FlowText = "FLOW";

    // 화면에 보이는 소스 코드
    private readonly SourceWriter _source = new();
    private readonly CodeScreen _screen = new();

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

    // 모든 프로그램이 함께 쓰는 게임 상태
    private readonly GameState _state;

    private TerminalSession _session;

    // 얻은 코드가 올라가며 보이게 하는 숫자
    private readonly RollingNumber _code;

    // 상태 줄에 표시 중인 코드(소수점은 버림)와 키당 코드
    private double _shownCode;
    private double _shownCodePerKey;

    // 상태 줄에 표시 중인 몰입 폭발의 남은 시간(초, 올림)
    private double _shownBurstSeconds;

    // 상태 줄에 몰입이 가득하다고 표시 중인지 여부
    private bool _shownFlowFull;

    // 상태 줄에 보일 마지막 크리티컬(없으면 빈 문자열)과 지우기까지 남은 시간
    private string _critical = string.Empty;
    private float _criticalSeconds;

    // 치는 키마다 몰입이 참
    public bool FillsFlow => true;

    public CodeProgram(GameState state)
    {
        _state = state;
        _code = new RollingNumber(state.GetAmount(ResourceType.Code));
    }

    public void Start(TerminalSession session)
    {
        // 커서만 있는 첫 화면과 상태 줄 표시
        _session = session;
        Render();
        ShowStatus();
    }

    public void HandleKey(Key key)
    {
        // 코드를 얻고 화면에 소스를 이어 씀
        CodeGain gain = _state.WriteCode();
        _source.Write(CharactersPerKey);
        if (gain.Bonus > 0d)
        {
            _source.CompleteLine();
        }

        Render();

        // 자동 완성까지 합쳐 이번 키로 얻은 코드를 커서 옆에 띄움
        _session.ShowPopup(FormatPopup(gain.Amount + gain.Bonus), gain.IsCritical, _state.CodeCriticalStrength);

        // 연달아 터지면 마지막 것만 보임
        if (gain.IsCritical)
        {
            _critical = $"+{TerminalFormat.Compact(gain.Amount)}";
            _criticalSeconds = CriticalSeconds;
            _session.Shake(ShakeDistance + _state.CodeCriticalStrength * ShakeDistanceRange, ShakeSeconds);
        }

        ShowStatus();
    }

    public void HandleLine(string line)
    {
        // 입력줄을 켜지 않으므로 받을 줄이 없음
    }

    public void Tick(float deltaTime)
    {
        // 화면은 pane 크기가 달라졌을 때만 다시 그림(상태 줄도 폭에 맞춤)
        bool isChanged = false;
        if (!_screen.HasSameSize(_session.Columns, _session.Rows))
        {
            Render();
            isChanged = true;
        }

        // 다른 pane이나 AI가 바꾼 코드까지 올라가며 보임
        _code.SetTarget(_state.GetAmount(ResourceType.Code));
        _code.Tick(deltaTime);

        // 시간이 지난 크리티컬 표시를 지움
        if (_criticalSeconds > 0f)
        {
            _criticalSeconds -= deltaTime;
            if (_criticalSeconds <= 0f)
            {
                _critical = string.Empty;
                isChanged = true;
            }
        }

        // 보이는 값이 달라졌을 때만 상태 줄을 다시 그림
        if (isChanged
            || Math.Floor(_code.Value) != _shownCode
            || _state.CodePerKey != _shownCodePerKey
            || _state.IsFlowFull != _shownFlowFull
            || Math.Ceiling(_state.FlowBurstSeconds) != _shownBurstSeconds)
        {
            ShowStatus();
        }
    }

    public void Interrupt()
    {
        // 정리할 것이 없음
    }

    // 지금까지 써진 소스로 화면을 그린다
    private void Render()
    {
        _screen.Build(_lines, _session.Columns, _session.Rows, _source);
        _session.SetScreen(_lines);
    }

    // 현재 코드와 키당 코드, 크리티컬, 몰입 폭발을 상태 줄에 표시한다
    private void ShowStatus()
    {
        _code.SetTarget(_state.GetAmount(ResourceType.Code));
        _shownCode = Math.Floor(_code.Value);
        _shownCodePerKey = _state.CodePerKey;
        _shownFlowFull = _state.IsFlowFull;
        _shownBurstSeconds = Math.Ceiling(_state.FlowBurstSeconds);

        // 좁은 pane에서는 오른쪽 종료 안내와 겹치지 않게 이름을 뺌
        bool isFull = _session.Columns >= FullStatusColumns;
        string code = TerminalFormat.Number(_shownCode);
        _session.SetStatus(isFull ? $"코드 {code}  {GetDetail(true)}" : $"{code} {GetDetail(false)}");
    }

    // 이어 뜨는 글자가 겹치지 않게 10부터는 소수점을 뺀다
    private static string FormatPopup(double amount)
    {
        return amount < PopupIntegerFrom ? $"+{TerminalFormat.Compact(amount)}" : $"+{TerminalFormat.Number(amount)}";
    }

    // 몰입 폭발, 크리티컬, 키당 코드 중 하나만 고른다
    private string GetDetail(bool isFull)
    {
        // 폭발 중에는 모든 키가 크리티컬이므로 남은 시간을 먼저 보임
        if (_shownBurstSeconds > 0d)
        {
            return ScreenFrame.Colorize($"몰입 폭발 {_shownBurstSeconds:0}초", CriticalColor);
        }

        // 몰입이 가득하면 뒤에 표시(좁은 pane에서는 테두리 색으로만 알림)
        string flow = isFull && _shownFlowFull ? $"  {ScreenFrame.Colorize(FlowText, CriticalColor)}" : string.Empty;
        string detail = _critical.Length > 0
            ? ScreenFrame.Colorize(isFull ? $"CRITICAL! {_critical}" : _critical, CriticalColor)
            : $"키당 {TerminalFormat.Compact(_shownCodePerKey)}";
        return detail + flow;
    }
}
