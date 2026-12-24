using UnityEngine.InputSystem;

// Ctrl과 함께 누르는 화면 분할 단축키 하나(누르는 키와 안내할 때 쓰는 이름)
public readonly struct PaneShortcut
{
    public Key Key { get; }
    public bool NeedsShift { get; }
    public string Text { get; }

    public PaneShortcut(Key key, string text, bool needsShift = false)
    {
        Key = key;
        Text = text;
        NeedsShift = needsShift;
    }

    // Ctrl을 누른 상태에서 이번 프레임에 눌렀는지 확인한다(Shift까지 맞아야 함)
    public bool WasPressed(Keyboard keyboard)
    {
        return keyboard[Key].wasPressedThisFrame && keyboard.shiftKey.isPressed == NeedsShift;
    }
}
