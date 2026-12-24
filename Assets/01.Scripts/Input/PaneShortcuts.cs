using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 플랫폼마다 다른 화면 분할 단축키와 그 안내 문구를 함께 정하는 클래스
public class PaneShortcuts
{
    // PC에서 쓰는 단축키
    public static readonly PaneShortcuts Desktop = new(
        new PaneShortcut(Key.T, "Ctrl + T"),
        new PaneShortcut(Key.W, "Ctrl + W"),
        new PaneShortcut(Key.Tab, "Ctrl + Tab"),
        new PaneShortcut(Key.Tab, "Ctrl + Shift + Tab", true),
        "Ctrl + Tab");

    // 브라우저가 Ctrl + T, W, Tab을 먼저 가져가므로 웹에서만 쓰는 단축키
    public static readonly PaneShortcuts Web = new(
        new PaneShortcut(Key.Q, "Ctrl + Q"),
        new PaneShortcut(Key.D, "Ctrl + D"),
        new PaneShortcut(Key.RightArrow, "Ctrl + →"),
        new PaneShortcut(Key.LeftArrow, "Ctrl + ←"),
        "Ctrl + ← →");

    // 지금 실행 중인 플랫폼의 단축키(에디터에서는 빌드 대상과 상관없이 PC)
    public static PaneShortcuts Current => Get(Application.platform);

    public PaneShortcut Add { get; }
    public PaneShortcut Close { get; }
    public PaneShortcut Next { get; }
    public PaneShortcut Previous { get; }

    // upgrade의 조작 줄에 넣는 한 줄 안내
    public string Summary { get; }

    // help의 화면 분할 안내
    public IReadOnlyList<string> HelpLines { get; }

    private PaneShortcuts(
        PaneShortcut add, PaneShortcut close, PaneShortcut next, PaneShortcut previous, string moveText)
    {
        Add = add;
        Close = close;
        Next = next;
        Previous = previous;
        Summary = $"{add.Text} 추가, {close.Text} 닫기, {moveText} 이동";
        HelpLines = new[]
        {
            "",
            "[화면 분할]",
            FormatHelp(add, "화면 추가"),
            FormatHelp(close, "현재 화면 닫기"),
            FormatHelp(next, "다음 화면으로 이동"),
            FormatHelp(previous, "이전 화면으로 이동"),
        };
    }

    // 플랫폼에 맞는 단축키를 돌려준다
    public static PaneShortcuts Get(RuntimePlatform platform)
    {
        return platform == RuntimePlatform.WebGLPlayer ? Web : Desktop;
    }

    // help의 다른 단축키와 설명 위치를 맞춘다(긴 단축키도 두 칸은 띄움)
    private static string FormatHelp(PaneShortcut shortcut, string description)
    {
        return $"{shortcut.Text,-16}  {description}";
    }
}
