using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

// 화면 분할 단축키와 안내 문구가 플랫폼마다 GDD 2장대로인지 확인하는 테스트
public class PaneShortcutsTests
{
    [TestCase(RuntimePlatform.WindowsPlayer)]
    [TestCase(RuntimePlatform.OSXPlayer)]
    [TestCase(RuntimePlatform.LinuxPlayer)]
    [TestCase(RuntimePlatform.WindowsEditor)]
    public void Desktop_UsesTabKeys(RuntimePlatform platform)
    {
        PaneShortcuts shortcuts = PaneShortcuts.Get(platform);
        AssertShortcut(shortcuts.Add, Key.T, false);
        AssertShortcut(shortcuts.Close, Key.W, false);
        AssertShortcut(shortcuts.Next, Key.Tab, false);
        AssertShortcut(shortcuts.Previous, Key.Tab, true);
        Assert.That(shortcuts.Summary, Is.EqualTo("Ctrl + T 추가, Ctrl + W 닫기, Ctrl + Tab 이동"));
        Assert.That(shortcuts.HelpLines, Is.EqualTo(new[]
        {
            "",
            "[화면 분할]",
            "Ctrl + T          화면 추가",
            "Ctrl + W          현재 화면 닫기",
            "Ctrl + Tab        다음 화면으로 이동",
            "Ctrl + Shift + Tab  이전 화면으로 이동",
        }));
    }

    [Test]
    public void Web_AvoidsBrowserKeys()
    {
        PaneShortcuts shortcuts = PaneShortcuts.Get(RuntimePlatform.WebGLPlayer);
        AssertShortcut(shortcuts.Add, Key.Q, false);
        AssertShortcut(shortcuts.Close, Key.D, false);
        AssertShortcut(shortcuts.Next, Key.RightArrow, false);
        AssertShortcut(shortcuts.Previous, Key.LeftArrow, false);
        Assert.That(shortcuts.Summary, Is.EqualTo("Ctrl + Q 추가, Ctrl + D 닫기, Ctrl + ← → 이동"));
        Assert.That(shortcuts.HelpLines, Is.EqualTo(new[]
        {
            "",
            "[화면 분할]",
            "Ctrl + Q          화면 추가",
            "Ctrl + D          현재 화면 닫기",
            "Ctrl + →          다음 화면으로 이동",
            "Ctrl + ←          이전 화면으로 이동",
        }));
    }

    private static void AssertShortcut(PaneShortcut shortcut, Key key, bool needsShift)
    {
        Assert.That(shortcut.Key, Is.EqualTo(key));
        Assert.That(shortcut.NeedsShift, Is.EqualTo(needsShift));
    }
}
