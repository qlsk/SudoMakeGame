using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 터미널들을 관리하는 클래스
public class TerminalManager : MonoBehaviour
{
    // 마우스 휠 한 칸에 스크롤하는 줄 수
    private const float LinesPerWheelTick = 3f;

    [SerializeField] private InputHandler _inputHandler;

    // pane 프리팹과 pane을 띄울 영역(TerminalCanvas의 Body)
    [SerializeField] private TerminalPane _panePrefab;
    [SerializeField] private RectTransform _paneRoot;

    // 현재 포커싱 되어있는 pane
    private TerminalPane _focusedPane;

    // 현재 생성되어 있는 pane 리스트(화면 위치 순서, 포커스 전환 순서)
    private readonly List<TerminalPane> _panes = new();

    // AI 업무마다 하나씩 띄운 관찰 전용 pane(포커스를 받지 않음)
    private readonly Dictionary<AgentTask, TerminalPane> _agentPanes = new();

    // 화면 분할 트리
    private readonly PaneLayout _layout = new();

    // pane 수 한도를 정하는 게임 상태
    private GameState _state;

    // 모든 세션이 함께 쓰는 명령어 셸
    private CommandShell _shell;

    // 모든 세션이 함께 쓰는 가상 파일 시스템
    private VirtualFileSystem _fileSystem;

    // 해금된 프로그램을 bin/에 넣는 설치 담당
    private ProgramInstaller _programInstaller;

    // 부팅 화면이 떠 있는지 여부
    private bool _isBooting = true;

    private void Awake()
    {
        // GameManager가 먼저 만든 게임 상태를 명령어, 프로그램, 해금이 함께 씀
        _state = GameManager.Instance.State;
        _fileSystem = GameManager.Instance.FileSystem;
        _shell = new CommandShell(_state, HasPaneRoom, CreateOptionProgram, () => SaveManager.Instance.LoginId);
        _programInstaller = new ProgramInstaller(_state, _fileSystem);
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
        _state.Agents.AssignmentChanged += UpdateAgentPane;
        _state.Formatted += CloseOtherPanes;
        _state.LimitReached += NotifyLimitReached;
        _programInstaller.ProgramInstalled += NotifyProgramInstalled;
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
        _state.Agents.AssignmentChanged -= UpdateAgentPane;
        _state.Formatted -= CloseOtherPanes;
        _state.LimitReached -= NotifyLimitReached;
        _programInstaller.ProgramInstalled -= NotifyProgramInstalled;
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
        }

        if (_isBooting && GameManager.Instance.HasStarted)
        {
            FinishBoot();
        }

        // 조건을 채운 프로그램을 bin/에 추가
        _programInstaller.Update();
    }

    // 부팅 화면을 닫고 셸로 넘어가면서 저장할 때 하던 일을 다시 띄운다
    private void FinishBoot()
    {
        // 불러온 진행으로 이미 열려 있던 프로그램은 공지 없이 넣음
        _programInstaller.Update();
        _isBooting = false;
        _focusedPane.SetExitHintVisible(true);
        _focusedPane.Session.ExitProgram();
        if (SaveManager.Instance.StartNotice.Length > 0)
        {
            _focusedPane.Session.AppendOutput(SaveManager.Instance.StartNotice);
        }

        // 게임을 꺼 둔 동안의 진행 결과
        _focusedPane.Session.AppendOutputLines(
            OfflineReportText.GetLines(_state, GameManager.Instance.OfflineReport));

        // AI 업무를 보여 주는 pane
        foreach (AgentTask task in Enum.GetValues(typeof(AgentTask)))
        {
            UpdateAgentPane(task);
        }

        // 직접 하던 빌드(저장할 때도 pane마다 하나씩이었으므로 자리가 모자라지 않음)
        foreach (BuildJob job in _state.Builds)
        {
            if (job.Plan.IsByAgent)
            {
                continue;
            }

            if (_focusedPane.Session.IsProgramRunning)
            {
                AddPane();
            }

            _focusedPane.Session.StartProgram(new BuildProgram(_state, job));
        }
    }

    // 새 프로그램이 생겼다고 알린다
    private void NotifyProgramInstalled(string name)
    {
        BroadcastNotice($"{name} 프로그램이 생겼습니다.");
    }

    // 재화가 한계치에 처음 닿았다고 알린다
    private void NotifyLimitReached(ResourceType type)
    {
        BroadcastNotice($"No space left on device: {_state.GetResource(type).DisplayName}");
    }

    // 조작하는 모든 pane에 공지를 띄운다(부팅 중과 관찰 전용 AI pane은 제외)
    private void BroadcastNotice(string text)
    {
        if (_isBooting)
        {
            return;
        }

        foreach (TerminalPane pane in _panes)
        {
            if (!_agentPanes.ContainsValue(pane))
            {
                pane.Session.ShowNotice(text);
            }
        }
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
        if (!IsModifierKey(key))
        {
            _focusedPane.ReturnToBottom();
        }

        _focusedPane.Session.HandleKey(key);
    }

    // Shift, Ctrl처럼 혼자서는 글자를 입력하지 않는 키인지 확인한다
    private static bool IsModifierKey(Key key)
    {
        return key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl
            or Key.LeftAlt or Key.RightAlt or Key.LeftMeta or Key.RightMeta;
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

    // pane을 하나 더 띄울 수 있는지 확인한다(처음 1개, 터미널 지식과 RAM으로 최대 6개)
    private bool HasPaneRoom()
    {
        return _panes.Count < _state.PaneCapacity;
    }

    // 활성 pane을 반으로 나눠 새 pane을 추가하고 포커스를 옮긴다
    private void AddPane()
    {
        if (HasPaneRoom())
        {
            Focus(OpenPane(_focusedPane));
        }
    }

    // target pane을 반으로 나눠 새 세션을 연결한 pane을 띄운다(target이 null이면 첫 pane)
    private TerminalPane OpenPane(TerminalPane target)
    {
        // pane 생성 후 새 세션 연결
        TerminalPane pane = Instantiate(_panePrefab, _paneRoot);
        pane.Bind(new TerminalSession(_shell, _fileSystem));

        // 나눌 pane 모양에 따라 분할 방향 결정(가로가 길거나 같으면 좌우)
        bool isVerticalSplit = false;
        if (target != null)
        {
            Rect rect = target.RectTransform.rect;
            isVerticalSplit = rect.height > rect.width;
        }

        // 분할 트리에 넣고 배치
        _layout.Split(target, pane, isVerticalSplit);
        _layout.Apply();
        _layout.CollectPanes(_panes);
        UpdateBorders();
        return pane;
    }

    // 현재 포커싱 된 pane 제거(AI pane은 포커스를 받지 않으므로 단축키로 닫히지 않음)
    private void ClosePane()
    {
        // 조작할 수 있는 pane의 수가 1개면 제거 x
        if (_panes.Count - _agentPanes.Count <= 1)
        {
            return;
        }

        // 자리를 채운 형제 pane으로 포커스 이동(AI pane이면 그다음 pane)
        TerminalPane nextFocus = RemovePane(_focusedPane);
        _focusedPane = null;
        Focus(FindFocusablePane(_panes.IndexOf(nextFocus)));
    }

    // 포맷하면 활성 pane만 남기고 모두 닫는다(AI pane은 Agent가 초기화될 때 먼저 닫힘)
    private void CloseOtherPanes()
    {
        foreach (TerminalPane pane in _panes.ToArray())
        {
            if (pane != _focusedPane)
            {
                RemovePane(pane);
            }
        }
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

    // 업무에 Agent가 배치되면 관찰 전용 pane을 띄우고, 모두 빠지면 닫는다
    private void UpdateAgentPane(AgentTask task)
    {
        bool isAssigned = _state.Agents.GetAssigned(task) > 0;
        bool isOpen = _agentPanes.TryGetValue(task, out TerminalPane pane);
        if (isAssigned && !isOpen)
        {
            // 조작하는 pane이 계속 좁아지지 않도록 AI pane끼리 자리를 나눔
            pane = OpenPane(FindLargestAgentPane() ?? _focusedPane);
            pane.SetReadOnly();
            pane.Session.StartProgram(AgentProgram.Create(_state, task));
            _agentPanes.Add(task, pane);
        }
        else if (!isAssigned && isOpen)
        {
            _agentPanes.Remove(task);
            RemovePane(pane);
        }
    }

    // 가장 넓은 AI pane을 찾는다(없으면 null)
    private TerminalPane FindLargestAgentPane()
    {
        TerminalPane largest = null;
        float largestArea = 0f;
        foreach (TerminalPane pane in _agentPanes.Values)
        {
            Rect rect = pane.RectTransform.rect;
            if (rect.width * rect.height > largestArea)
            {
                largest = pane;
                largestArea = rect.width * rect.height;
            }
        }

        return largest;
    }

    // 포커싱 pane을 화면 위치상 다음 pane으로 변경
    private void SwitchPane()
    {
        Focus(FindFocusablePane(_panes.IndexOf(_focusedPane) + 1));
    }

    // 포커싱 pane을 화면 위치상 이전 pane으로 변경
    private void SwitchPanePrevious()
    {
        Focus(FindFocusablePane(_panes.IndexOf(_focusedPane) - 1, -1));
    }

    // 설정은 SoundManager가, 로그아웃과 종료는 SaveManager가 맡는 option을 만든다
    private static IProgram CreateOptionProgram()
    {
        return new OptionProgram(SoundManager.Instance.Settings, SaveManager.Instance);
    }

    // upgrade 마우스를 샀으면 클릭한 pane을 활성 pane으로 바꾼다(AI pane은 제외)
    private void FocusClickedPane(Vector2 screenPoint)
    {
        if (_isBooting || !_state.HasMouse)
        {
            return;
        }

        // 클릭한 위치의 pane을 찾아 조작할 수 있는 pane이면 포커스
        foreach (TerminalPane pane in _panes)
        {
            if (pane != _focusedPane && pane.Contains(screenPoint) && !_agentPanes.ContainsValue(pane))
            {
                Focus(pane);
                return;
            }
        }
    }

    // upgrade 마우스를 샀으면 포인터 아래의 pane을 휠로 스크롤한다(포커스는 그대로이고, 보기만 하므로 AI pane도 됨)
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
                // 휠을 위로 굴리면 위쪽 출력이 보임
                pane.ScrollLines(-ticks * LinesPerWheelTick);
                return;
            }
        }
    }

    // index번째부터 화면 순서로 step만큼 돌며 AI pane이 아닌 pane을 찾는다
    private TerminalPane FindFocusablePane(int index, int step = 1)
    {
        TerminalPane pane = GetPaneAt(index);
        while (_agentPanes.ContainsValue(pane))
        {
            index += step;
            pane = GetPaneAt(index);
        }

        return pane;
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
