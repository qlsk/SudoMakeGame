using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 터미널들을 관리하는 클래스
public class TerminalManager : MonoBehaviour
{
    [SerializeField] private InputHandler _inputHandler;

    // pane 프리팹과 pane을 띄울 영역(TerminalCanvas의 Body)
    [SerializeField] private TerminalPane _panePrefab;
    [SerializeField] private RectTransform _paneRoot;

    // 현재 포커싱 되어있는 pane
    private TerminalPane _focusedPane;

    // 현재 생성되어 있는 pane 리스트(화면 위치 순서, 포커스 전환 순서)
    private readonly List<TerminalPane> _panes = new();

    // 화면 분할 트리
    private readonly PaneLayout _layout = new();

    // pane 수 한도를 정하는 게임 상태
    private GameState _state;

    // 모든 세션이 함께 쓰는 명령어 셸
    private CommandShell _shell;

    // 모든 세션이 함께 쓰는 가상 파일 시스템
    private readonly VirtualFileSystem _fileSystem = new();

    // 해금된 프로그램을 루트에 넣는 설치 담당
    private ProgramInstaller _programInstaller;

    private void Awake()
    {
        // GameManager가 먼저 만든 게임 상태를 명령어, 프로그램, 해금이 함께 씀
        _state = GameManager.Instance.State;
        _shell = new CommandShell(_state);
        _programInstaller = new ProgramInstaller(_state, _fileSystem);
    }

    private void OnEnable()
    {
        _inputHandler.SubmitRequested += Submit;
        _inputHandler.AutoCompleteRequested += AutoComplete;
        _inputHandler.HistoryPreviousRequested += ShowPreviousCommand;
        _inputHandler.HistoryNextRequested += ShowNextCommand;
        _inputHandler.HistoryKeyHeld += KeepCaretAtEnd;
        _inputHandler.ClearLineRequested += ClearLine;
        _inputHandler.ClearScreenRequested += ClearScreen;
        _inputHandler.KeyPressed += HandleKey;
        _inputHandler.InterruptRequested += Interrupt;
        _inputHandler.AddPaneRequested += AddPane;
        _inputHandler.ClosePaneRequested += ClosePane;
        _inputHandler.SwitchPaneRequested += SwitchPane;
    }

    private void OnDisable()
    {
        _inputHandler.SubmitRequested -= Submit;
        _inputHandler.AutoCompleteRequested -= AutoComplete;
        _inputHandler.HistoryPreviousRequested -= ShowPreviousCommand;
        _inputHandler.HistoryNextRequested -= ShowNextCommand;
        _inputHandler.HistoryKeyHeld -= KeepCaretAtEnd;
        _inputHandler.ClearLineRequested -= ClearLine;
        _inputHandler.ClearScreenRequested -= ClearScreen;
        _inputHandler.KeyPressed -= HandleKey;
        _inputHandler.InterruptRequested -= Interrupt;
        _inputHandler.AddPaneRequested -= AddPane;
        _inputHandler.ClosePaneRequested -= ClosePane;
        _inputHandler.SwitchPaneRequested -= SwitchPane;
    }

    private void Start()
    {
        // 첫 화면 생성 및 포커스
        AddPane();
    }

    private void Update()
    {
        // 모든 pane의 실행 중인 프로그램에 흐른 시간 전달(활성 pane이 아니어도 진행)
        foreach (TerminalPane pane in _panes)
        {
            pane.Session.Tick(Time.deltaTime);
        }

        // 조건을 채운 프로그램을 루트에 추가
        _programInstaller.Update();
    }

    // 활성 pane에 입력한 명령어를 실행한다
    private void Submit()
    {
        _focusedPane.Submit();
    }

    // 활성 pane에 입력 중인 단어를 자동 완성한다(Tab)
    private void AutoComplete()
    {
        _focusedPane.AutoComplete();
    }

    // 활성 pane에 이전 명령어를 불러온다(↑)
    private void ShowPreviousCommand()
    {
        _focusedPane.ShowPreviousCommand();
    }

    // 활성 pane에 다음 명령어를 불러온다(↓)
    private void ShowNextCommand()
    {
        _focusedPane.ShowNextCommand();
    }

    // ↑, ↓를 누르는 동안 활성 pane의 캐럿을 줄 끝에 유지한다
    private void KeepCaretAtEnd()
    {
        _focusedPane.MoveCaretToEnd();
    }

    // 활성 pane에 입력 중인 줄을 지운다(Ctrl+U)
    private void ClearLine()
    {
        _focusedPane.ClearLine();
    }

    // 활성 pane의 화면을 지운다(Ctrl+L)
    private void ClearScreen()
    {
        _focusedPane.ClearScreen();
    }

    // 활성 pane의 실행 중인 프로그램에 키를 전달한다
    private void HandleKey(Key key)
    {
        _focusedPane.Session.HandleKey(key);
    }

    // 활성 pane의 실행 중인 프로그램을 중단한다(Ctrl+X)
    private void Interrupt()
    {
        _focusedPane.Session.InterruptProgram();
    }

    // 활성 pane을 반으로 나눠 새 pane을 추가하고 포커스를 옮긴다
    private void AddPane()
    {
        // 한도(처음 1개, 터미널 지식과 RAM으로 최대 6개)를 넘으면 추가하지 않음
        if (_panes.Count >= _state.PaneCapacity)
        {
            return;
        }

        // pane 생성 후 새 세션 연결
        TerminalPane pane = Instantiate(_panePrefab, _paneRoot);
        pane.Bind(new TerminalSession(_shell, _fileSystem));

        // 활성 pane 모양에 따라 분할 방향 결정(가로가 길거나 같으면 좌우)
        bool isVerticalSplit = false;
        if (_focusedPane != null)
        {
            Rect rect = _focusedPane.RectTransform.rect;
            isVerticalSplit = rect.height > rect.width;
        }

        // 분할 트리에 넣고 배치
        _layout.Split(_focusedPane, pane, isVerticalSplit);
        _layout.Apply();
        _layout.CollectPanes(_panes);

        Focus(pane);
    }

    // 현재 포커싱 된 pane 제거
    private void ClosePane()
    {
        // pane의 수가 1개면 제거 x
        if (_panes.Count <= 1)
        {
            return;
        }

        // TODO: AI pane은 닫지 않음

        // 실행 중인 프로그램은 Ctrl+X와 같이 중단
        TerminalPane closingPane = _focusedPane;
        closingPane.Session.InterruptProgram();

        // 트리에서 제거하고 형제가 자리를 채움
        TerminalPane nextFocus = _layout.Remove(closingPane);
        _layout.Apply();
        _layout.CollectPanes(_panes);
        Destroy(closingPane.gameObject);

        // 자리를 채운 형제 pane으로 포커스 이동
        _focusedPane = null;
        Focus(nextFocus);
    }

    // 포커싱 pane을 화면 위치상 다음 pane으로 변경
    private void SwitchPane()
    {
        int index = _panes.IndexOf(_focusedPane);
        Focus(_panes[(index + 1) % _panes.Count]);
    }

    // 이전 pane의 포커스를 끄고 새 pane에 포커스를 준다
    private void Focus(TerminalPane pane)
    {
        if (_focusedPane != null)
        {
            _focusedPane.SetFocused(false);
        }

        _focusedPane = pane;
        _focusedPane.SetFocused(true);
    }
}
