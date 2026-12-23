using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 아무 키나 누르면 소스 코드가 자동으로 써지고 코드 재화를 얻는 프로그램
public class CodeProgram : IProgram
{
    // 키 1번에 써지는 글자 수
    private const int CharactersPerKey = 3;

    private const string FullNotice = "코드가 가득 찼습니다.";

    // 화면에 보이는 소스 코드
    private readonly SourceWriter _source = new();
    private readonly CodeScreen _screen = new();

    // 화면 줄을 만들 때 재사용하는 목록
    private readonly List<string> _lines = new();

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
        Render();
        ShowStatus();

        // 다른 pane이나 업그레이드로 코드가 바뀌어도 그때만 상태 줄을 다시 그림
        _state.ResourceChanged += OnResourceChanged;
    }

    public void HandleKey(Key key)
    {
        // 코드가 가득 차 있으면 타이핑을 받지 않고 알림
        if (_state.IsCodeFull)
        {
            _session.ShowNotice(FullNotice);
            return;
        }

        // 코드를 얻고 화면에 소스를 이어 씀
        _state.WriteCode();
        _source.Write(CharactersPerKey);
        Render();
    }

    public void HandleLine(string line)
    {
        // 입력줄을 켜지 않으므로 받을 줄이 없음
    }

    public void Tick(float deltaTime)
    {
        // 상태 줄은 코드가 바뀔 때 알림을 받아 갱신하고, 화면은 pane 크기가 달라졌을 때만 다시 그림
        if (!_screen.HasSameSize(_session.Columns, _session.Rows))
        {
            Render();
        }
    }

    public void Interrupt()
    {
        // 끝난 화면이 알림을 계속 받지 않게 함
        _state.ResourceChanged -= OnResourceChanged;
    }

    // 지금까지 써진 소스로 화면을 그린다
    private void Render()
    {
        _screen.Build(_lines, _session.Columns, _session.Rows, _source);
        _session.SetScreen(_lines);
    }

    // 코드의 양이나 한계치가 바뀌었고 보이는 값(소수점 버림)이 달라졌을 때만 상태 줄을 다시 그린다
    private void OnResourceChanged(ResourceType type)
    {
        if (type == ResourceType.Code
            && (Math.Floor(_state.GetAmount(ResourceType.Code)) != _shownCode
                || Math.Floor(_state.GetLimit(ResourceType.Code)) != _shownLimit))
        {
            ShowStatus();
        }
    }

    // 현재 코드와 한계치를 상태 줄에 표시한다
    private void ShowStatus()
    {
        _shownCode = Math.Floor(_state.GetAmount(ResourceType.Code));
        _shownLimit = Math.Floor(_state.GetLimit(ResourceType.Code));
        _session.SetStatus($"코드 {TerminalFormat.Number(_shownCode)} / {TerminalFormat.Number(_shownLimit)}");
    }
}
