using System.Collections.Generic;
using UnityEngine;

// 터미널들을 관리하는 클래스
public class TerminalManager : MonoBehaviour
{
    // 선행 요소 있음
    [SerializeField] private InputHandler _inputHandler;

    // 현재 포커싱 되어있는 터미널
    private TerminalSession _focusedTerminal;
    // 현재 생성되어 있는 터미널 리스트
    private readonly List<TerminalSession> _terminalSessions = new();

    private void OnEnable()
    {
        _inputHandler.AddPaneRequested += AddPane;
        _inputHandler.ClosePaneRequested += ClosePane;
        _inputHandler.SwitchPaneRequested += SwitchPane;
    }

    private void OnDisable()
    {
        _inputHandler.AddPaneRequested -= AddPane;
        _inputHandler.ClosePaneRequested -= ClosePane;
        _inputHandler.SwitchPaneRequested -= SwitchPane;
    }

    private void Awake()
    {
        // 첫 화면 생성 및 포커스
        AddPane();
    }

    // 터미널 창 추가 후 포커스 전환
    private void AddPane()
    {
        _focusedTerminal = new TerminalSession();
        _terminalSessions.Add(_focusedTerminal);
        LogPanes();
        // TODO: UI 분할
    }

    // 현재 포커싱 된 창 제거
    private void ClosePane()
    {
        // 터미널의 수가 1개면 제거 x
        if (_terminalSessions.Count <= 1)
        {
            return;
        }

        // 터미널 제거
        int index = _terminalSessions.IndexOf(_focusedTerminal);
        _terminalSessions.RemoveAt(index);
        _focusedTerminal = _terminalSessions[Mathf.Min(index, _terminalSessions.Count - 1)];

        LogPanes();
        // TODO: UI 터미널 제거
    }

    // 포커싱 창 변경(터미널 창이 하나가 아닐 때만 가능)
    private void SwitchPane()
    {
        int index = _terminalSessions.IndexOf(_focusedTerminal);
        _focusedTerminal = _terminalSessions[(index + 1) % _terminalSessions.Count];
        LogPanes();
    }

    // 테스트용: 터미널 개수와 포커스 위치를 출력한다
    private void LogPanes()
    {
        Debug.Log($"pane {_terminalSessions.Count}개, 포커스 {_terminalSessions.IndexOf(_focusedTerminal)}");
    }
}
