using System;
using System.Globalization;
using UnityEngine.InputSystem;

// 아무 키나 누르면 소스 코드가 자동으로 써지고 코드 재화를 얻는 프로그램
public class CodeProgram : IProgram
{
    // 키 1번에 써지는 글자 수
    private const int CharactersPerKey = 3;

    // 화면에 보이는 소스 코드
    private readonly SourceWriter _source = new();

    // 모든 프로그램이 함께 쓰는 게임 상태
    private readonly GameState _state;

    private TerminalSession _session;

    // 상태 줄에 표시 중인 코드와 한계치(소수점은 버림)
    private double _shownCode;
    private double _shownLimit;

    public CodeProgram(GameState state)
    {
        _state = state;
    }

    public void Start(TerminalSession session)
    {
        // 커서만 있는 첫 화면과 상태 줄 표시
        _session = session;
        _session.SetScreen(_source.Lines);
        ShowStatus();
    }

    public void HandleKey(Key key)
    {
        // 코드를 얻고 화면에 소스를 이어 씀
        _state.WriteCode();
        _source.Write(CharactersPerKey);
        _session.SetScreen(_source.Lines);
        RefreshStatus();
    }

    public void HandleLine(string line)
    {
        // 입력줄을 켜지 않으므로 받을 줄이 없음
    }

    public void Tick(float deltaTime)
    {
        // 타이핑하지 않아도 업그레이드나 다른 pane 때문에 코드가 바뀔 수 있음
        RefreshStatus();
    }

    public void Interrupt()
    {
        // 정리할 것이 없음
    }

    // 표시할 값이 바뀌었을 때만 상태 줄을 다시 그린다
    private void RefreshStatus()
    {
        if (Math.Floor(_state.GetAmount(ResourceType.Code)) != _shownCode
            || Math.Floor(_state.GetLimit(ResourceType.Code)) != _shownLimit)
        {
            ShowStatus();
        }
    }

    // 현재 코드와 한계치를 상태 줄에 표시한다
    private void ShowStatus()
    {
        _shownCode = Math.Floor(_state.GetAmount(ResourceType.Code));
        _shownLimit = Math.Floor(_state.GetLimit(ResourceType.Code));
        _session.SetStatus(string.Format(CultureInfo.InvariantCulture, "코드 {0:N0} / {1:N0}", _shownCode, _shownLimit));
    }
}
