using System.Collections.Generic;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.UI;

// 터미널 세션 하나를 화면에 그리는 pane
public class TerminalPane : MonoBehaviour
{
    private const string PromptUserColor = "#3FB950";
    private const string PromptPathColor = "#58A6FF";
    private const string PromptHost = "@sudo:";

    // 프롬프트 뒤에 입력할 자리로 남기는 칸 수(긴 아이디는 이만큼 남도록 줄여서 표시)
    private const int MinInputColumns = 14;
    private const string CandidateSeparator = "  ";

    // 숨겨야 하는 글자 대신 그리는 폭이 없는 글자(별표와 달리 글자 수도 드러나지 않음)
    private const char HiddenCharacter = '\u200B';

    [SerializeField] private TMP_Text _outputText;
    [SerializeField] private TMP_Text _promptText;
    [SerializeField] private ScrollRect _outputScroll;
    [SerializeField] private TMP_InputField _input;

    // 프롬프트와 입력창을 묶은 줄(프로그램 실행 중에는 입력줄을 켰을 때만 보임)
    [SerializeField] private GameObject _inputLine;

    // 프로그램 실행 중에만 맨 아래에 보이는 상태 줄과 왼쪽 정보 텍스트
    [SerializeField] private RectTransform _statusLine;
    [SerializeField] private TMP_Text _statusText;

    // 상태 줄 오른쪽의 종료 안내(부팅 화면에는 숨김)
    [SerializeField] private GameObject _exitHint;

    // 프로그램 실행 중 상태 줄 아랫줄에 잠시 보이는 공지
    [SerializeField] private RectTransform _noticeLine;
    [SerializeField] private TMP_Text _noticeText;

    // 활성 상태를 색으로 표시할 테두리 선(위, 아래, 왼쪽, 오른쪽)
    [SerializeField] private Graphic[] _borderLines;
    [SerializeField] private Color _focusedBorderColor = new(0.247f, 0.725f, 0.314f, 1f);
    [SerializeField] private Color _unfocusedBorderColor = new(0.188f, 0.212f, 0.239f, 1f);

    // 몰입 단계(1~4)마다 바뀌는 테두리 색과, 마지막 단계의 글자 색
    [SerializeField]
    private Color[] _flowBorderColors =
    {
        new(0.337f, 0.827f, 0.392f, 1f),
        new(0.494f, 0.906f, 0.529f, 1f),
        new(0.686f, 0.961f, 0.706f, 1f),
        new(0.89f, 0.702f, 0.255f, 1f),
    };
    [SerializeField] private Color _flowTextColor = Color.white;

    // 몰입 단계가 바뀔 때 색이 옮겨 가는 시간(초)
    private const float FlowColorSeconds = 0.3f;

    // code의 몰입 단계만큼 가장자리를 뿌옇게 덮는 안개와 마지막 단계의 진하기, 짙어지고 걷히는 시간(초)
    [SerializeField] private Graphic _haze;
    [SerializeField] private float _maxHazeAlpha = 0.28f;
    private const float HazeSeconds = 0.8f;
    private int _hazeStage;

    // 흔들 때 1초에 방향을 바꾸는 횟수, 지금 흔들려 벗어난 거리와 트윈
    private const int ShakeVibrato = 40;
    private Vector2 _shakeOffset;
    private Tween _shake;

    // 평소 글자 색, 지금 몰입 단계, 활성 색으로 강조할지 여부
    private Color _textColor;
    private int _flowStage;
    private bool _isBorderHighlighted;

    // 커서 자리에서 얻은 양을 띄우는 글자(오래된 것부터 돌려 씀)
    [SerializeField] private GainPopup[] _popups;
    private int _nextPopup;

    // 출력 문자열을 조립할 때 재사용하는 버퍼
    private readonly StringBuilder _outputBuilder = new();

    // 자동 완성 후보를 받을 때 재사용하는 목록
    private readonly List<string> _candidates = new();

    // 후보가 여러 개였던 직전 Tab의 입력 내용과 캐럿 위치(그대로 Tab을 다시 누르면 후보 출력)
    private string _pendingText;
    private int _pendingCaret;

    // 마지막으로 맨 아래로 내렸을 때의 스크롤 위치(이보다 위면 사용자가 위로 올린 것)
    private float _bottomScrollY = float.MinValue;

    // 상태 줄이 없을 때 출력 영역의 아래 여백과, 공지가 없을 때 상태 줄의 높이
    private float _viewportBottom;
    private float _statusLineY;

    // 이 pane이 그리는 세션
    public TerminalSession Session { get; private set; }

    // 분할 배치에 쓰는 pane 영역
    public RectTransform RectTransform => (RectTransform)transform;

    // 키 입력을 받는 활성 pane인지 여부
    public bool IsFocused { get; private set; }

    private void Awake()
    {
        // 상태 줄만큼 줄였다가 되돌릴 원래 여백을 기억
        _viewportBottom = _outputScroll.viewport.offsetMin.y;
        _statusLineY = _statusLine.anchoredPosition.y;
        _input.asteriskChar = HiddenCharacter;
        _textColor = _outputText.color;

        // 휠 스크롤은 마우스를 산 뒤에만 되도록 TerminalManager가 맡으므로 기본 동작을 끔
        _outputScroll.scrollSensitivity = 0f;
        _input.onValueChanged.AddListener(OnInputChanged);
    }

    private void OnRectTransformDimensionsChange()
    {
        // 화면 분할이나 창 크기 변경으로 달라진 크기를 세션에 알림
        UpdateSize();
    }

    private void LateUpdate()
    {
        // 마우스 클릭 등으로 입력창 포커스를 잃으면 다시 잡는다(입력줄이 보일 때만)
        if (IsFocused && _inputLine.activeSelf && !_input.isFocused)
        {
            ActivateInput();
        }
    }

    private void OnDestroy()
    {
        // 이벤트 구독 해제
        _input.onValueChanged.RemoveListener(OnInputChanged);
        Unbind();
    }

    // 그릴 세션을 연결하고 화면을 갱신한다
    public void Bind(TerminalSession session)
    {
        // 이전 세션 연결 해제
        Unbind();

        // 새 세션 연결
        Session = session;
        Session.OutputChanged += RenderOutput;
        Session.DirectoryChanged += RenderPrompt;
        Session.ProgramChanged += OnProgramChanged;
        Session.StatusChanged += RenderStatus;
        Session.NoticeChanged += LayoutBottomLines;
        Session.PopupRequested += ShowPopup;
        Session.ShakeRequested += Shake;

        // 현재 상태로 화면을 갱신하고 크기를 알림
        OnProgramChanged();
    }

    // 상태 줄 오른쪽의 종료 안내를 보이거나 숨긴다(중단할 수 없는 화면에서는 숨김)
    public void SetExitHintVisible(bool isVisible)
    {
        _exitHint.SetActive(isVisible);
    }

    // 화면 좌표가 이 pane 안에 있는지 확인한다
    public bool Contains(Vector2 screenPoint)
    {
        // 오버레이 캔버스는 카메라 없이 화면 좌표를 그대로 씀
        Canvas canvas = GetComponentInParent<Canvas>().rootCanvas;
        Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        return RectTransformUtility.RectangleContainsScreenPoint(RectTransform, screenPoint, eventCamera);
    }

    // 활성 pane 여부를 바꾸고 테두리와 입력창에 반영한다
    public void SetFocused(bool isFocused)
    {
        IsFocused = isFocused;

        // 비활성 pane은 클릭으로도 선택되지 않게 막음
        _input.interactable = isFocused;

        // 활성 pane만 입력창을 켜서 캐럿을 보임(입력줄이 보일 때만)
        if (isFocused && _inputLine.activeSelf)
        {
            ActivateInput();
        }
        else
        {
            _input.DeactivateInputField();
        }
    }

    // 입력창의 내용을 세션에 넘기고 입력창을 비운다
    public void Submit()
    {
        // 입력줄이 숨겨져 있으면(프로그램이 키를 받는 중) 처리하지 않음
        if (!_inputLine.activeSelf)
        {
            return;
        }

        // 입력 내용을 꺼내고 입력창 비움
        string commandLine = _input.text;
        _input.text = string.Empty;
        _pendingText = null;

        // 셸이면 프롬프트와 입력한 줄을 출력에 남김(입력 속 태그는 그대로 보이게 함)
        if (!Session.IsProgramRunning)
        {
            Session.AppendOutput($"{BuildPrompt()} <noparse>{commandLine}</noparse>");
        }

        // 세션에서 실행
        Session.Submit(commandLine);

        // Enter로 꺼진 입력창을 바로 다시 켬(실행한 프로그램이 입력줄을 숨겼으면 켜지 않음)
        if (_inputLine.activeSelf)
        {
            ActivateInput();
        }
    }

    // 캐럿 앞의 단어를 자동 완성하고, 후보가 여러 개면 한 번 더 눌렀을 때 후보를 출력한다
    public void AutoComplete()
    {
        // 프로그램 실행 중에는 셸 자동 완성을 하지 않음
        if (Session.IsProgramRunning)
        {
            return;
        }

        // 캐럿 앞의 글자로 채울 글자와 후보를 구함
        string text = _input.text;
        int caret = _input.stringPosition;
        string completion = Session.Complete(text.Substring(0, caret), _candidates);

        // 채울 글자가 있으면 캐럿 자리에 넣고 캐럿을 그 뒤로 옮김
        if (completion.Length > 0)
        {
            text = text.Insert(caret, completion);
            caret += completion.Length;
            _input.text = text;
            _input.stringPosition = caret;
        }
        else if (_candidates.Count > 1 && _pendingText == text && _pendingCaret == caret)
        {
            // 같은 상태에서 Tab을 다시 눌렀으면 입력 중인 줄과 후보를 출력
            Session.AppendOutputLines(new[]
            {
                $"{BuildPrompt()} <noparse>{text}</noparse>",
                $"<noparse>{string.Join(CandidateSeparator, _candidates)}</noparse>",
            });
        }

        // 후보가 여러 개면 다음 Tab에서 비교할 상태를 기억
        _pendingText = _candidates.Count > 1 ? text : null;
        _pendingCaret = caret;
    }

    // 이전 명령어를 입력창에 불러온다
    public void ShowPreviousCommand()
    {
        // 프로그램 실행 중에는 셸 기록을 쓰지 않음
        if (!Session.IsProgramRunning)
        {
            SetInputLine(Session.GetPreviousCommand(_input.text));
        }
    }

    // 다음 명령어를 입력창에 불러온다
    public void ShowNextCommand()
    {
        // 프로그램 실행 중에는 셸 기록을 쓰지 않음
        if (!Session.IsProgramRunning)
        {
            SetInputLine(Session.GetNextCommand(_input.text));
        }
    }

    // 테두리를 활성 색으로 강조하거나 평소 색으로 되돌린다
    public void SetBorderHighlighted(bool isHighlighted)
    {
        _isBorderHighlighted = isHighlighted;
        foreach (Graphic line in _borderLines)
        {
            line.DOKill();
            line.color = GetBorderColor();
        }
    }

    // 몰입 단계만큼 테두리와 글자를 밝힌다(단계가 오를 때는 테두리가 하얗게 번쩍임)
    public void SetFlowStage(int stage)
    {
        if (stage == _flowStage)
        {
            return;
        }

        bool isRaised = stage > _flowStage;
        _flowStage = stage;
        foreach (Graphic line in _borderLines)
        {
            line.DOKill();
            if (isRaised)
            {
                line.color = Color.white;
            }

            line.DOColor(GetBorderColor(), FlowColorSeconds).SetLink(gameObject);
        }

        Color textColor = Color.Lerp(_textColor, _flowTextColor, (float)stage / _flowBorderColors.Length);
        _outputText.DOKill();
        _outputText.DOColor(textColor, FlowColorSeconds).SetLink(gameObject);
    }

    // 몰입 단계만큼 가장자리의 안개를 짙게 한다(0이면 걷힘)
    public void SetHazeStage(int stage)
    {
        if (stage == _hazeStage)
        {
            return;
        }

        _hazeStage = stage;
        _haze.DOKill();

        // 걷힐 때는 지금 색 그대로 옅어지고, 다 걷히면 그리지 않음
        if (stage == 0)
        {
            _haze.DOFade(0f, HazeSeconds).SetLink(gameObject).OnComplete(() => _haze.enabled = false);
            return;
        }

        // 테두리와 같은 색을 띤 하얀 안개
        Color color = Color.Lerp(_flowBorderColors[stage - 1], Color.white, 0.5f);
        color.a = _maxHazeAlpha * stage / _flowBorderColors.Length;
        _haze.enabled = true;
        _haze.DOColor(color, HazeSeconds).SetLink(gameObject);
    }

    // 몰입 단계가 있으면 그 색, 없으면 활성 여부에 맞는 테두리 색을 고른다
    private Color GetBorderColor()
    {
        if (_flowStage > 0)
        {
            return _flowBorderColors[_flowStage - 1];
        }

        return _isBorderHighlighted ? _focusedBorderColor : _unfocusedBorderColor;
    }

    // 출력을 한 화면씩 위(-1)나 아래(1)로 스크롤한다
    public void ScrollPage(int direction)
    {
        ScrollBy(direction * _outputScroll.viewport.rect.height);
    }

    // 출력을 줄 수만큼 위(-)나 아래(+)로 스크롤한다
    public void ScrollLines(float lines)
    {
        ScrollBy(lines * MeasureLineHeight());
    }

    // 출력을 거리만큼 스크롤한다(처음과 끝을 넘지 않음)
    private void ScrollBy(float distance)
    {
        float scrollY = _outputScroll.content.anchoredPosition.y + distance;
        float maxScrollY = GetMaxScrollY();
        SetScrollY(Mathf.Clamp(scrollY, 0f, maxScrollY));

        // 맨 아래까지 내려왔으면 다시 새 출력을 따라감
        if (scrollY >= maxScrollY)
        {
            _bottomScrollY = maxScrollY;
        }
    }

    // 줄 처음부터 캐럿 앞까지 지운다(캐럿 뒤의 글자는 남김)
    public void ClearLine()
    {
        // 입력줄이 숨겨져 있으면(프로그램이 키를 받는 중) 처리하지 않음
        if (!_inputLine.activeSelf)
        {
            return;
        }

        // 캐럿 뒤의 글자만 남기고 캐럿을 맨 앞에 둠
        _input.text = _input.text.Substring(_input.stringPosition);
        _input.stringPosition = 0;
    }

    // 셸 출력을 모두 지운다(입력 중인 줄은 남김)
    public void ClearScreen()
    {
        // 프로그램 실행 중에는 가려진 셸 출력을 지우지 않음
        if (!Session.IsProgramRunning)
        {
            Session.ClearOutput();
        }
    }

    // 캐럿을 줄 끝에 둔다(입력창이 ↑를 받아 캐럿을 맨 앞으로 옮긴 것을 되돌릴 때도 씀)
    public void MoveCaretToEnd()
    {
        _input.stringPosition = _input.text.Length;
    }

    // 입력창 내용을 바꾸고 캐럿을 맨 끝에 둔다
    private void SetInputLine(string line)
    {
        _input.text = line;
        MoveCaretToEnd();
    }

    // 입력창을 선택하고 입력을 받기 시작한다
    private void ActivateInput()
    {
        // EventSystem에 선택돼야 키 입력이 들어옴
        _input.Select();
        _input.ActivateInputField();
    }

    // 출력 영역 한 줄에 들어가는 영문 글자 수와 한 화면에 들어가는 줄 수를 세션에 전달한다
    private void UpdateSize()
    {
        if (Session == null)
        {
            return;
        }

        int oldColumns = Session.Columns;
        float characterWidth = _outputText.fontSize * TerminalColumns.CharacterWidth;
        Rect viewport = _outputScroll.viewport.rect;
        Session.Columns = Mathf.FloorToInt(viewport.width / characterWidth);

        // 공지가 떴다 사라져도 화면 구성이 바뀌지 않게 공지 줄의 자리는 항상 빼고 셈
        float noticeHeight = _noticeLine.gameObject.activeSelf ? 0f : _noticeLine.rect.height;
        Session.Rows = Mathf.FloorToInt((viewport.height - noticeHeight) / MeasureLineHeight());

        // 너비에 맞게 줄인 아이디를 다시 맞춤
        if (Session.Columns != oldColumns)
        {
            RenderPrompt();
        }
    }

    // 글꼴 정보로 한 줄의 높이를 구한다(한글 대체 폰트가 더 낮아서 한글이 섞여도 같음)
    // GetPreferredValues는 견본 글자가 텍스트에 남아 화면에 그려지므로 쓰지 않음
    private float MeasureLineHeight()
    {
        FaceInfo face = _outputText.font.faceInfo;
        return face.lineHeight * face.scale * _outputText.fontSize / face.pointSize;
    }

    // 연결된 세션의 이벤트 구독을 해제한다
    private void Unbind()
    {
        if (Session == null)
        {
            return;
        }

        Session.OutputChanged -= RenderOutput;
        Session.DirectoryChanged -= RenderPrompt;
        Session.ProgramChanged -= OnProgramChanged;
        Session.StatusChanged -= RenderStatus;
        Session.NoticeChanged -= LayoutBottomLines;
        Session.PopupRequested -= ShowPopup;
        Session.ShakeRequested -= Shake;
        Session = null;
    }

    // 셸과 프로그램 화면이 바뀔 때 입력줄, 상태 줄, 출력, 프롬프트를 다시 맞춘다
    private void OnProgramChanged()
    {
        // 셸이거나 프로그램이 입력줄을 켰을 때만 입력줄을 보임
        bool showInputLine = !Session.IsProgramRunning || Session.IsLineInputEnabled;
        _input.text = string.Empty;
        _input.inputType = Session.IsLineInputSecret
            ? TMP_InputField.InputType.Password
            : TMP_InputField.InputType.Standard;
        _pendingText = null;
        _inputLine.SetActive(showInputLine);

        // 이전 화면에서 떠오르던 글자를 없앰
        foreach (GainPopup popup in _popups)
        {
            popup.Hide();
        }

        // 프로그램 실행 중에만 상태 줄을 보임
        _statusLine.gameObject.SetActive(Session.IsProgramRunning);
        LayoutBottomLines();
        RenderStatus();

        // 보여 줄 화면과 프롬프트 갱신(화면이 바뀌었으므로 스크롤은 맨 아래부터)
        _bottomScrollY = float.MinValue;
        RenderOutput();
        RenderPrompt();

        // 입력줄과 상태 줄을 뺀 크기를 알림(출력을 그리면서 레이아웃이 갱신된 뒤)
        UpdateSize();

        // 활성 pane이면 입력창 포커스를 다시 잡음
        if (IsFocused && showInputLine)
        {
            ActivateInput();
        }
    }

    // 셸 출력 또는 프로그램 화면을 Output 텍스트에 그린다
    private void RenderOutput()
    {
        // 새 출력이 나오거나 프로그램이 화면을 다시 그려도 위로 올려 읽던 위치를 지킴
        bool keepsScroll = IsScrolledUp();
        float scrollY = _outputScroll.content.anchoredPosition.y;

        // 프로그램 실행 중이면 프로그램 화면, 아니면 셸 출력
        IEnumerable<string> lines = Session.IsProgramRunning ? Session.ScreenLines : Session.OutputLines;

        // 줄을 하나의 문자열로 합침
        _outputBuilder.Clear();
        foreach (string line in lines)
        {
            _outputBuilder.Append(line).Append('\n');
        }

        // 텍스트 반영
        _outputText.SetText(_outputBuilder);

        // 읽던 위치 또는 맨 아래로 스크롤
        if (keepsScroll)
        {
            Canvas.ForceUpdateCanvases();
            SetScrollY(Mathf.Min(scrollY, GetMaxScrollY()));
        }
        else
        {
            ScrollToBottom();
        }
    }

    // 마지막으로 그린 글자(커서)의 자리에서 얻은 양을 띄운다
    private void ShowPopup(string text, bool isCritical, float strength)
    {
        // 화면에 보이는 마지막 글자를 찾음
        TMP_TextInfo info = _outputText.textInfo;
        int index = info.characterCount - 1;
        while (index >= 0 && !info.characterInfo[index].isVisible)
        {
            index--;
        }

        if (index < 0)
        {
            return;
        }

        // 커서의 왼쪽 끝, 줄의 가운데 높이를 팝업 부모의 좌표로 바꿈
        TMP_CharacterInfo cursor = info.characterInfo[index];
        Vector3 local = new(cursor.origin, (cursor.ascender + cursor.descender) * 0.5f);
        GainPopup popup = _popups[_nextPopup];
        _nextPopup = (_nextPopup + 1) % _popups.Length;
        Vector3 position = popup.transform.parent.InverseTransformPoint(_outputText.transform.TransformPoint(local));
        popup.Show(position, text, isCritical, strength);
    }

    // 출력 영역을 잠깐 흔든다(option에서 껐으면 흔들지 않음)
    private void Shake(float distance, float seconds)
    {
        if (SoundManager.Instance != null && !SoundManager.Instance.Settings.IsScreenShakeOn)
        {
            return;
        }

        StopShake();
        _shake = DOTween
            .Shake(() => _shakeOffset, offset => SetShakeOffset(offset), seconds, distance, ShakeVibrato)
            .SetLink(gameObject)
            .OnComplete(StopShake);
    }

    // 흔들림을 멈추고 제자리로 돌린다
    private void StopShake()
    {
        _shake?.Kill();
        _shake = null;
        SetShakeOffset(Vector2.zero);
    }

    // 원래 자리에서 벗어난 거리만 바꾼다
    private void SetShakeOffset(Vector2 offset)
    {
        _outputScroll.viewport.anchoredPosition += offset - _shakeOffset;
        _shakeOffset = offset;
    }

    // 입력하면 입력줄이 보이도록 맨 아래로 내린다
    private void OnInputChanged(string text)
    {
        ReturnToBottom();
    }

    // 위로 올려 둔 상태면 맨 아래로 돌아간다
    public void ReturnToBottom()
    {
        if (IsScrolledUp())
        {
            ScrollToBottom();
        }
    }

    // 사용자가 스크롤을 위로 올려 둔 상태인지 확인한다(pane 크기만 바뀐 것은 제외)
    private bool IsScrolledUp()
    {
        float scrollY = _outputScroll.content.anchoredPosition.y;
        return scrollY < _bottomScrollY - 1f && scrollY < GetMaxScrollY() - 1f;
    }

    // 맨 아래까지 내렸을 때의 스크롤 위치를 구한다(내용이 화면보다 짧으면 0)
    private float GetMaxScrollY()
    {
        return Mathf.Max(0f, _outputScroll.content.rect.height - _outputScroll.viewport.rect.height);
    }

    private void SetScrollY(float scrollY)
    {
        RectTransform content = _outputScroll.content;
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, scrollY);
    }

    // 공지가 있으면 맨 아래에 공지 줄을 보이고 그 위로 상태 줄을 올린 뒤, 가려지지 않게 출력 영역을 줄인다
    private void LayoutBottomLines()
    {
        // 흔들려 벗어난 자리를 기준으로 여백을 정하지 않게 먼저 멈춤
        StopShake();
        bool hasNotice = Session.IsProgramRunning && Session.NoticeText.Length > 0;
        _noticeLine.gameObject.SetActive(hasNotice);
        _noticeText.SetText(Session.NoticeText);
        float noticeHeight = hasNotice ? _noticeLine.rect.height : 0f;
        _statusLine.anchoredPosition = new Vector2(_statusLine.anchoredPosition.x, _statusLineY + noticeHeight);

        float statusHeight = Session.IsProgramRunning ? _statusLine.rect.height : 0f;
        RectTransform viewport = _outputScroll.viewport;
        viewport.offsetMin = new Vector2(viewport.offsetMin.x, _viewportBottom + statusHeight + noticeHeight);
    }

    // 프로그램이 정한 정보를 상태 줄에 그린다
    private void RenderStatus()
    {
        _statusText.SetText(Session.StatusText);
    }

    // 셸이면 현재 경로, 프로그램 입력줄이면 프로그램이 정한 프롬프트를 그린다
    private void RenderPrompt()
    {
        if (Session.IsProgramRunning)
        {
            _promptText.SetText($"<noparse>{Session.LineInputPrompt}</noparse>");
            return;
        }

        _promptText.SetText(BuildPrompt());
    }

    // 이름과 현재 경로로 프롬프트 문자열을 만든다
    private string BuildPrompt()
    {
        string path = Session.CurrentPath;
        int otherLength = PromptHost.Length + path.Length + 1;
        string name = TerminalFormat.ShortenName(Session.UserName, Session.Columns - MinInputColumns - otherLength);
        return $"<color={PromptUserColor}>{name}@sudo</color>:<color={PromptPathColor}>{path}</color>$";
    }

    // 출력 스크롤을 맨 아래로 내린다
    private void ScrollToBottom()
    {
        // 레이아웃을 먼저 갱신해야 새 줄까지 내려감
        Canvas.ForceUpdateCanvases();
        _bottomScrollY = GetMaxScrollY();
        SetScrollY(_bottomScrollY);
    }
}
