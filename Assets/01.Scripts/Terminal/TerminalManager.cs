using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 터미널들을 관리하는 클래스
public class TerminalManager : MonoBehaviour
{
    // 마우스 휠 한 칸에 스크롤하는 줄 수
    private const float LinesPerWheelTick = 3f;

    // 가장 작은 pane을 나누려고 할 때의 경고(가장 좁은 pane에도 한 줄에 들어가는 길이)
    private const string MinimumPaneText = "최소 칸이라 더 나눌 수 없습니다";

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
    private VirtualFileSystem _fileSystem;

    // 해금된 프로그램을 파일 시스템에 넣는 설치 담당
    private ProgramInstaller _programInstaller;

    // 저장 상태를 알려 주는 저장 담당(씬이 닫힐 때 먼저 없어져도 구독을 해제할 수 있게 보관)
    private SaveManager _saveManager;

    // 휠로 항목을 옮길 때 아직 한 칸이 되지 않은 양(터치패드는 한 칸보다 작게 들어옴)
    private float _selectionTicks;

    // 부팅 화면이 떠 있는지 여부
    private bool _isBooting = true;

    private void Awake()
    {
        // GameManager가 먼저 만든 게임 상태를 명령어, 프로그램, 해금이 함께 씀
        _state = GameManager.Instance.State;
        _fileSystem = GameManager.Instance.FileSystem;
        _saveManager = SaveManager.Instance;
        _shell = new CommandShell(_state, CreateOptionProgram, () => SaveManager.Instance.LoginId);
        _programInstaller = new ProgramInstaller(_state, _fileSystem);
        _saveManager.SetLayoutSource(CaptureLayout);
    }

    private void OnEnable()
    {
        _inputHandler.SubmitRequested += Submit;
        _inputHandler.AutoCompleteRequested += AutoComplete;
        _inputHandler.HistoryPreviousRequested += ShowPreviousCommand;
        _inputHandler.HistoryNextRequested += ShowNextCommand;
        _inputHandler.SelectionRepeated += RepeatSelection;
        _inputHandler.HistoryKeyHeld += KeepCaretAtEnd;
        _inputHandler.ClearLineRequested += ClearLine;
        _inputHandler.ClearScreenRequested += ClearScreen;
        _inputHandler.KeyPressed += HandleKey;
        _inputHandler.InterruptRequested += Interrupt;
        _inputHandler.AddPaneRequested += AddPane;
        _inputHandler.ClosePaneRequested += ClosePane;
        _inputHandler.SwitchPaneRequested += SwitchPane;
        _inputHandler.SwitchPanePreviousRequested += SwitchPanePrevious;
        _inputHandler.PageUpRequested += PageUp;
        _inputHandler.PageDownRequested += PageDown;
        _inputHandler.PointerPressed += FocusClickedPane;
        _inputHandler.PointerScrolled += ScrollPointedPane;
        _programInstaller.ProgramInstalled += NotifyProgramInstalled;
        _saveManager.SaveStatusChanged += BroadcastNotice;
        _saveManager.LoginIdChanged += RefreshPrompts;
    }

    private void OnDisable()
    {
        _inputHandler.SubmitRequested -= Submit;
        _inputHandler.AutoCompleteRequested -= AutoComplete;
        _inputHandler.HistoryPreviousRequested -= ShowPreviousCommand;
        _inputHandler.HistoryNextRequested -= ShowNextCommand;
        _inputHandler.SelectionRepeated -= RepeatSelection;
        _inputHandler.HistoryKeyHeld -= KeepCaretAtEnd;
        _inputHandler.ClearLineRequested -= ClearLine;
        _inputHandler.ClearScreenRequested -= ClearScreen;
        _inputHandler.KeyPressed -= HandleKey;
        _inputHandler.InterruptRequested -= Interrupt;
        _inputHandler.AddPaneRequested -= AddPane;
        _inputHandler.ClosePaneRequested -= ClosePane;
        _inputHandler.SwitchPaneRequested -= SwitchPane;
        _inputHandler.SwitchPanePreviousRequested -= SwitchPanePrevious;
        _inputHandler.PageUpRequested -= PageUp;
        _inputHandler.PageDownRequested -= PageDown;
        _inputHandler.PointerPressed -= FocusClickedPane;
        _inputHandler.PointerScrolled -= ScrollPointedPane;
        _programInstaller.ProgramInstalled -= NotifyProgramInstalled;
        _saveManager.SaveStatusChanged -= BroadcastNotice;
        _saveManager.LoginIdChanged -= RefreshPrompts;
    }

    private void Start()
    {
        // 첫 화면 생성 및 포커스
        AddPane();

        // 게임을 시작할 때까지 부팅 화면을 보임
        _focusedPane.SetExitHintVisible(false);
        _focusedPane.Session.StartProgram(SaveManager.Instance.CreateBootProgram());
    }

    private void Update()
    {
        // 모든 pane의 실행 중인 프로그램에 흐른 시간 전달(활성 pane이 아니어도 진행)
        foreach (TerminalPane pane in _panes)
        {
            pane.Session.Tick(Time.deltaTime);

            // 몰입을 채우는 화면을 치고 있는 pane만 몰입 단계만큼 밝힘
            bool fillsFlow = pane == _focusedPane && pane.Session.CurrentProgram is IFlowProgram { FillsFlow: true };
            pane.SetFlowStage(fillsFlow ? _state.FlowStage : 0);
        }

        if (_isBooting && GameManager.Instance.HasStarted)
        {
            FinishBoot();
        }

        // 조건을 채운 프로그램을 추가
        _programInstaller.Update();
    }

    // 부팅 화면을 닫고 셸로 넘어간다
    private void FinishBoot()
    {
        // 불러온 진행으로 이미 열려 있던 프로그램은 공지 없이 넣음
        _programInstaller.Update();
        _isBooting = false;
        _focusedPane.SetExitHintVisible(true);
        _focusedPane.Session.ExitProgram();

        // 저장할 때의 화면 배치로 되돌림
        if (_saveManager.StartLayout != null)
        {
            RestoreLayout(_saveManager.StartLayout, _focusedPane);
        }

        // 활성 pane이 프로그램이면 바로 보이도록 셸인 pane에 안내를 보임(모두 프로그램이면 나간 뒤에 보임)
        if (_saveManager.StartNotice.Length > 0)
        {
            TerminalPane pane = _focusedPane.Session.IsProgramRunning
                ? _panes.Find(other => !other.Session.IsProgramRunning) ?? _focusedPane
                : _focusedPane;
            pane.Session.AppendOutput(_saveManager.StartNotice);
        }
    }

    // 저장할 화면 배치를 담는다(부팅 중에는 불러온 배치를 그대로 돌려줌)
    private PaneSaveData CaptureLayout()
    {
        return _isBooting ? _saveManager.StartLayout : _layout.Capture(CapturePane);
    }

    // pane 하나에서 실행하던 프로그램과 활성 pane인지를 담는다
    private PaneSaveData CapturePane(TerminalPane pane)
    {
        // 게임을 끄거나 로그아웃할 때 켜 두는 option은 다시 열지 않음
        string program = pane.Session.ProgramName;
        return new PaneSaveData
        {
            Program = program == ProgramNames.Option ? null : program,
            IsFocused = pane == _focusedPane,
        };
    }

    // 저장된 칸을 pane 자리에 되돌린다(나뉜 칸이면 나눈 뒤 양쪽을 차례로 되돌림)
    private void RestoreLayout(PaneSaveData saved, TerminalPane pane)
    {
        if (saved.IsSplit && HasPaneRoom() && _layout.CanHalve(pane, saved.IsVerticalSplit))
        {
            TerminalPane newPane = OpenPane(pane, saved.IsVerticalSplit);
            RestoreLayout(saved.First, pane);
            RestoreLayout(saved.Second, newPane);
            return;
        }

        if (saved.Program != null)
        {
            pane.Session.ReopenProgram(saved.Program);
        }

        if (saved.IsFocused)
        {
            Focus(pane);
        }
    }

    // 새 프로그램이 생겼다고 알린다
    private void NotifyProgramInstalled(string name)
    {
        BroadcastNotice(ProgramInstaller.GetNotice(name));
    }

    // 모든 pane에 공지를 띄운다(부팅 중은 제외)
    private void BroadcastNotice(string text)
    {
        if (_isBooting)
        {
            return;
        }

        foreach (TerminalPane pane in _panes)
        {
            pane.Session.ShowNotice(text);
        }
    }

    // 계정이 바뀌면 모든 pane의 프롬프트에 보이는 이름을 바꾼다
    private void RefreshPrompts()
    {
        foreach (TerminalPane pane in _panes)
        {
            pane.RenderPrompt();
        }
    }

    // 활성 pane에 입력한 명령어를 실행한다
    private void Submit()
    {
        _focusedPane.Submit();

        // 암호를 맞혀 엔딩이 시작되면 엔딩만 화면 전체에 보임
        if (IsEndingPlaying())
        {
            CloseOtherPanes();
        }
    }

    // 활성 pane에서 엔딩이 나오는 중인지 확인한다(엔딩 중에는 pane이 하나뿐임)
    private bool IsEndingPlaying()
    {
        return _focusedPane != null && _focusedPane.Session.CurrentProgram is EndingProgram;
    }

    // 활성 pane만 남기고 모두 닫는다
    private void CloseOtherPanes()
    {
        // 닫을 때마다 _panes가 바뀌므로 복사해서 돎
        foreach (TerminalPane pane in _panes.ToArray())
        {
            if (pane != _focusedPane)
            {
                RemovePane(pane);
            }
        }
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

    // ↑, ↓를 누르고 있으면 활성 pane의 프로그램에서 고른 항목을 계속 옮긴다
    private void RepeatSelection(int direction)
    {
        _focusedPane.Session.RepeatSelection(direction);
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

    // 활성 pane의 실행 중인 프로그램에 키를 전달한다(글자를 입력하면 맨 아래로 돌아감)
    private void HandleKey(Key key)
    {
        if (!InputHandler.IsModifierKey(key))
        {
            _focusedPane.ReturnToBottom();
        }

        _focusedPane.Session.HandleKey(key);
    }

    // 활성 pane의 출력을 한 화면 위로 스크롤한다(PgUp)
    private void PageUp()
    {
        _focusedPane.ScrollPage(-1);
    }

    // 활성 pane의 출력을 한 화면 아래로 스크롤한다(PgDn)
    private void PageDown()
    {
        _focusedPane.ScrollPage(1);
    }

    // 활성 pane의 실행 중인 프로그램을 중단한다(Ctrl+X)
    private void Interrupt()
    {
        // 부팅 화면을 중단하면 진행을 불러오지 않고 셸로 나가게 되므로 막음
        if (!_isBooting)
        {
            _focusedPane.Session.InterruptProgram();
        }
    }

    // pane을 하나 더 띄울 수 있는지 확인한다(처음 1개, tmux와 QA로 최대 5개)
    private bool HasPaneRoom()
    {
        return _panes.Count < _state.PaneCapacity;
    }

    // 활성 pane을 반으로 나눠 새 pane을 추가하고 포커스를 옮긴다(더 나눌 수 없으면 경고만 띄움)
    private void AddPane()
    {
        // 엔딩은 화면 전체에서 보여 줌
        if (!HasPaneRoom() || IsEndingPlaying())
        {
            return;
        }

        // 첫 pane은 나눌 pane이 없음
        if (_focusedPane != null && !_layout.CanSplit(_focusedPane))
        {
            _focusedPane.Session.ShowNotice(MinimumPaneText);
            return;
        }

        // 활성 pane의 모양에 맞춰 방향을 정함
        bool isVerticalSplit = _focusedPane != null && _layout.ShouldSplitVertically(_focusedPane);
        Focus(OpenPane(_focusedPane, isVerticalSplit));
    }

    // target pane을 반으로 나눠 새 세션을 연결한 pane을 띄운다(target이 null이면 첫 pane)
    private TerminalPane OpenPane(TerminalPane target, bool isVerticalSplit)
    {
        // pane 생성 후 새 세션 연결
        TerminalPane pane = Instantiate(_panePrefab, _paneRoot);
        pane.Bind(new TerminalSession(_shell, _fileSystem));

        // 분할 트리에 넣고 배치
        _layout.Split(target, pane, isVerticalSplit);
        _layout.Apply();
        _layout.CollectPanes(_panes);
        UpdateBorders();
        return pane;
    }

    // 현재 포커싱 된 pane 제거
    private void ClosePane()
    {
        // pane의 수가 1개면 제거 x
        if (_panes.Count <= 1)
        {
            return;
        }

        // 자리를 채운 형제 pane으로 포커스 이동
        TerminalPane nextFocus = RemovePane(_focusedPane);
        _focusedPane = null;
        Focus(nextFocus);
    }

    // pane을 닫고 그 자리를 채운 pane을 돌려준다
    private TerminalPane RemovePane(TerminalPane pane)
    {
        // 실행 중인 프로그램은 Ctrl+X와 같이 중단
        pane.Session.InterruptProgram();

        // 트리에서 제거하고 형제가 자리를 채움
        TerminalPane sibling = _layout.Remove(pane);
        _layout.Apply();
        _layout.CollectPanes(_panes);
        Destroy(pane.gameObject);
        UpdateBorders();
        return sibling;
    }

    // 포커싱 pane을 화면 위치상 다음 pane으로 변경
    private void SwitchPane()
    {
        Focus(GetPaneAt(_panes.IndexOf(_focusedPane) + 1));
    }

    // 포커싱 pane을 화면 위치상 이전 pane으로 변경
    private void SwitchPanePrevious()
    {
        Focus(GetPaneAt(_panes.IndexOf(_focusedPane) - 1));
    }

    // 설정은 SoundManager가, 로그아웃과 종료는 SaveManager가 맡는 option을 만든다
    private static IProgram CreateOptionProgram()
    {
        return new OptionProgram(SoundManager.Instance.Settings, SaveManager.Instance);
    }

    // upgrade 마우스를 샀으면 클릭한 pane을 활성 pane으로 바꾼다
    private void FocusClickedPane(Vector2 screenPoint)
    {
        if (_isBooting || !_state.HasMouse)
        {
            return;
        }

        // 클릭한 위치의 pane을 찾아 포커스
        foreach (TerminalPane pane in _panes)
        {
            if (pane != _focusedPane && pane.Contains(screenPoint))
            {
                Focus(pane);
                return;
            }
        }
    }

    // upgrade 마우스를 샀으면 포인터 아래의 pane을 휠로 스크롤한다(포커스는 그대로)
    private void ScrollPointedPane(Vector2 screenPoint, float ticks)
    {
        if (_isBooting || !_state.HasMouse)
        {
            return;
        }

        foreach (TerminalPane pane in _panes)
        {
            if (pane.Contains(screenPoint))
            {
                // upgrade처럼 화면에 맞춰 잘라 그리는 프로그램은 스크롤할 내용이 없으므로 고른 항목을 옮김
                if (!pane.CanScroll() && pane.Session.CurrentProgram is ISelectionProgram)
                {
                    MoveSelectionByWheel(pane, ticks);
                    return;
                }

                // 휠을 위로 굴리면 위쪽 출력이 보임
                pane.ScrollLines(-ticks * LinesPerWheelTick);
                return;
            }
        }
    }

    // 휠 한 칸마다 프로그램에서 고른 항목을 하나씩 옮긴다(위로 굴리면 위로)
    private void MoveSelectionByWheel(TerminalPane pane, float ticks)
    {
        // 굴리는 방향이 바뀌면 모으던 양을 버림
        if (_selectionTicks * ticks < 0f)
        {
            _selectionTicks = 0f;
        }

        _selectionTicks += ticks;
        while (Mathf.Abs(_selectionTicks) >= 1f)
        {
            int direction = _selectionTicks > 0f ? -1 : 1;
            _selectionTicks += direction;
            pane.Session.RepeatSelection(direction);
        }
    }

    // 끝을 넘으면 반대쪽 끝으로 이어지는 index번째 pane을 돌려준다
    private TerminalPane GetPaneAt(int index)
    {
        int count = _panes.Count;
        return _panes[((index % count) + count) % count];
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
        UpdateBorders();
    }

    // pane이 2개 이상일 때만 활성 pane의 테두리를 강조한다(1개면 구분할 필요가 없음)
    private void UpdateBorders()
    {
        foreach (TerminalPane pane in _panes)
        {
            pane.SetBorderHighlighted(pane == _focusedPane && _panes.Count > 1);
        }
    }
}
