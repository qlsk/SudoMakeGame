using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// 키보드 입력을 감지해 키에 맞는 터미널 이벤트를 실행하는 클래스
// 입력창이 글자를 먼저 받은 뒤 처리하도록 EventSystem보다 늦게 실행한다
[DefaultExecutionOrder(100)]
public class InputHandler : MonoBehaviour
{
    public event Action<Key> KeyPressed; // 아무 키 입력 (실행 중인 프로그램이 받음)
    public event Action SubmitRequested; // Enter - 명령어 실행
    public event Action AutoCompleteRequested; // Tab - 자동 완성
    public event Action HistoryPreviousRequested; // ↑ - 이전 명령어
    public event Action HistoryNextRequested; // ↓ - 다음 명령어
    public event Action<int> SelectionRepeated; // ↑, ↓를 누르고 있는 동안 반복 - 위 -1, 아래 1
    public event Action HistoryKeyHeld; // ↑, ↓를 누르는 동안과 뗀 다음 프레임까지 매 프레임
    public event Action ClearLineRequested; // Ctrl + U - 입력 중인 줄 지우기
    public event Action ClearScreenRequested; // Ctrl + L - 화면 지우기
    public event Action InterruptRequested; // Ctrl + X - 실행 중인 프로그램 중단
    public event Action CopyRequested; // Ctrl + C - 선택한 출력 복사
    public event Action AddPaneRequested; // Ctrl + T - 화면 추가
    public event Action ClosePaneRequested; // Ctrl + W - 화면 제거
    public event Action SwitchPaneRequested; // Ctrl + Tab - 다음 화면으로 포커스 전환
    public event Action SwitchPanePreviousRequested; // Ctrl + Shift + Tab - 이전 화면으로 포커스 전환
    public event Action PageUpRequested; // PgUp - 출력을 한 화면 위로 스크롤
    public event Action PageDownRequested; // PgDn - 출력을 한 화면 아래로 스크롤
    public event Action<Vector2> PointerPressed; // 마우스 왼쪽 클릭 - 클릭한 화면 위치
    public event Action<Vector2, float> PointerScrolled; // 마우스 휠 - 포인터의 화면 위치와 굴린 칸 수(위로 굴리면 +)

    // ↑, ↓를 누르고 있을 때 반복할 때를 정함
    private readonly KeyRepeater _selectionRepeater = new();

    // ↑, ↓가 마지막으로 눌려 있던 프레임
    private int _lastHistoryKeyFrame = -2;

    // Shift, Ctrl처럼 혼자서는 글자를 입력하지 않는 키인지 확인한다
    public static bool IsModifierKey(Key key)
    {
        return key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl
            or Key.LeftAlt or Key.RightAlt or Key.LeftMeta or Key.RightMeta;
    }

    private void Update()
    {
        HandlePointer();

        // 키보드가 연결되지 않았으면 처리하지 않는다
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        // Ctrl 조합은 단축키로만 처리하고 일반 키 입력으로 넘기지 않는다
        if (keyboard.ctrlKey.isPressed)
        {
            _selectionRepeater.Tick(0, 0f);
            HandleCtrlShortcuts(keyboard);
            return;
        }

        // 프로그램을 실행한 Enter가 그 프로그램의 키 입력으로 세지 않도록 먼저 처리한다
        HandleAnyKeys(keyboard);
        HandleTerminalKeys(keyboard);
        HandleSelectionRepeat(keyboard);
    }

    // ↑, ↓를 누르고 있으면 일정한 간격으로 알린다(둘 다 누르면 움직이지 않음)
    private void HandleSelectionRepeat(Keyboard keyboard)
    {
        int direction = (keyboard.downArrowKey.isPressed ? 1 : 0) - (keyboard.upArrowKey.isPressed ? 1 : 0);
        if (_selectionRepeater.Tick(direction, Time.unscaledDeltaTime))
        {
            SelectionRepeated?.Invoke(direction);
        }
    }

    private void HandlePointer()
    {
        // 마우스가 연결되지 않았으면 처리하지 않는다
        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            return;
        }

        // 이번 프레임에 왼쪽 버튼을 눌렀을 때만 위치를 알린다
        if (mouse.leftButton.wasPressedThisFrame)
        {
            PointerPressed?.Invoke(mouse.position.ReadValue());
        }

        // 휠을 굴린 프레임에만 알린다
        float scroll = mouse.scroll.ReadValue().y;
        if (scroll != 0f)
        {
            PointerScrolled?.Invoke(mouse.position.ReadValue(), scroll);
        }
    }

    private void HandleCtrlShortcuts(Keyboard keyboard)
    {
        // Ctrl과 함께 이번 프레임에 눌린 키의 이벤트를 실행한다
        if (keyboard.uKey.wasPressedThisFrame)
        {
            ClearLineRequested?.Invoke();
        }

        if (keyboard.lKey.wasPressedThisFrame)
        {
            ClearScreenRequested?.Invoke();
        }

        if (keyboard.xKey.wasPressedThisFrame)
        {
            InterruptRequested?.Invoke();
        }

        if (keyboard.cKey.wasPressedThisFrame)
        {
            CopyRequested?.Invoke();
        }

        if (keyboard.tKey.wasPressedThisFrame)
        {
            AddPaneRequested?.Invoke();
        }

        if (keyboard.wKey.wasPressedThisFrame)
        {
            ClosePaneRequested?.Invoke();
        }

        // Shift를 함께 누르면 반대 방향
        if (keyboard.tabKey.wasPressedThisFrame)
        {
            if (keyboard.shiftKey.isPressed)
            {
                SwitchPanePreviousRequested?.Invoke();
            }
            else
            {
                SwitchPaneRequested?.Invoke();
            }
        }
    }

    private void HandleTerminalKeys(Keyboard keyboard)
    {
        // 명령어 실행
        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
        {
            SubmitRequested?.Invoke();
        }

        // 자동 완성
        if (keyboard.tabKey.wasPressedThisFrame)
        {
            AutoCompleteRequested?.Invoke();
        }

        // 출력 스크롤
        if (keyboard.pageUpKey.wasPressedThisFrame)
        {
            PageUpRequested?.Invoke();
        }

        if (keyboard.pageDownKey.wasPressedThisFrame)
        {
            PageDownRequested?.Invoke();
        }

        // 이전 명령어
        if (keyboard.upArrowKey.wasPressedThisFrame)
        {
            HistoryPreviousRequested?.Invoke();
        }

        // 다음 명령어
        if (keyboard.downArrowKey.wasPressedThisFrame)
        {
            HistoryNextRequested?.Invoke();
        }

        // 입력창은 같은 키를 한 프레임 늦게 받으므로 다음 프레임까지 알린다
        if (IsHeld(keyboard.upArrowKey) || IsHeld(keyboard.downArrowKey))
        {
            _lastHistoryKeyFrame = Time.frameCount;
        }

        if (Time.frameCount - _lastHistoryKeyFrame <= 1)
        {
            HistoryKeyHeld?.Invoke();
        }
    }

    // 출력 스크롤에만 쓰고 프로그램에는 넘기지 않는 키인지 확인한다
    private static bool IsScrollKey(Key key)
    {
        return key == Key.PageUp || key == Key.PageDown;
    }

    // 누르고 있거나 이번 프레임에 눌렀다 뗀 키인지 확인한다
    private static bool IsHeld(KeyControl key)
    {
        return key.isPressed || key.wasPressedThisFrame;
    }

    private void HandleAnyKeys(Keyboard keyboard)
    {
        // anyKey는 다른 키를 누른 채 새로 누른 키를 놓치므로 키마다 확인한다
        foreach (KeyControl key in keyboard.allKeys)
        {
            // 실제 키가 아닌 IME 상태 값과 스크롤 키는 제외한다
            if (!key.synthetic && key.wasPressedThisFrame && !IsScrollKey(key.keyCode))
            {
                KeyPressed?.Invoke(key.keyCode);
            }
        }
    }
}
