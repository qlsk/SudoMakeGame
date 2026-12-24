using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// 화면 분할이 최소 크기를 지키면서 pane을 5개까지 띄우는지 확인하는 테스트(GDD 2장 화면 분할)
public class PaneLayoutTests
{
    private GameObject _root;
    private PaneLayout _layout;
    private List<TerminalPane> _panes;

    [SetUp]
    public void SetUp()
    {
        // 기준 해상도 크기의 영역에 첫 pane을 띄움
        _root = new GameObject("TestRoot", typeof(RectTransform));
        ((RectTransform)_root.transform).sizeDelta = new Vector2(1920f, 1080f);
        _layout = new PaneLayout();
        _panes = new List<TerminalPane> { CreatePane() };
        _layout.Split(null, _panes[0], false);
        _layout.Apply();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_root);
    }

    [Test]
    public void SplittingNewPane_StopsAtMinimumAndUsesLargestPane()
    {
        // 새 pane을 이어서 나누면 1/2, 1/4, 1/8로 작아짐
        SplitFrom(_panes[0]);
        AssertSize(_panes[1], 960f, 1080f);
        SplitFrom(_panes[1]);
        AssertSize(_panes[2], 960f, 540f);
        SplitFrom(_panes[2]);
        AssertSize(_panes[3], 480f, 540f);

        // 다섯 번째는 더 나눌 수 없는 네 번째 대신 가장 큰 첫 pane을 나눔
        Assert.That(_layout.FindSplitTarget(_panes[3]), Is.EqualTo(_panes[0]));
        SplitFrom(_panes[3]);
        AssertSize(_panes[0], 960f, 540f);
        AssertSize(_panes[4], 960f, 540f);
        AssertSize(_panes[3], 480f, 540f);
    }

    [Test]
    public void EveryPane_StaysAtLeastMinimumSize()
    {
        // 폭 4칸 × 높이 2칸이 모두 차면 더 나눌 pane이 없음
        for (int i = 0; i < 7; i++)
        {
            SplitFrom(_panes[^1]);
        }

        foreach (TerminalPane pane in _panes)
        {
            AssertSize(pane, 480f, 540f);
            Assert.That(_layout.FindSplitTarget(pane), Is.Null);
        }
    }

    [Test]
    public void ClosingPane_AllowsSplittingAgain()
    {
        for (int i = 0; i < 3; i++)
        {
            SplitFrom(_panes[^1]);
        }

        // 네 번째를 닫으면 세 번째가 자리를 채워 다시 나눌 수 있음
        _layout.Remove(_panes[3]);
        _layout.Apply();
        AssertSize(_panes[2], 960f, 540f);
        Assert.That(_layout.FindSplitTarget(_panes[2]), Is.EqualTo(_panes[2]));
    }

    [Test]
    public void WideScreen_SplitsHeightWhenWidthIsUsedUp()
    {
        // 폭이 아주 넓으면 좌우로만 두 번 나뉜 뒤 위아래로 나뉨
        ((RectTransform)_root.transform).sizeDelta = new Vector2(8000f, 1000f);
        SplitFrom(_panes[0]);
        SplitFrom(_panes[1]);
        AssertSize(_panes[2], 2000f, 1000f);
        SplitFrom(_panes[2]);
        AssertSize(_panes[3], 2000f, 500f);
    }

    // focused에 포커스가 있을 때 화면 추가 단축키를 누른 것처럼 pane을 하나 더 띄운다
    private void SplitFrom(TerminalPane focused)
    {
        TerminalPane target = _layout.FindSplitTarget(focused);
        TerminalPane pane = CreatePane();
        _layout.Split(target, pane, _layout.ShouldSplitVertically(target));
        _layout.Apply();
        _panes.Add(pane);
    }

    private TerminalPane CreatePane()
    {
        GameObject pane = new("Pane", typeof(RectTransform));
        pane.transform.SetParent(_root.transform, false);
        return pane.AddComponent<TerminalPane>();
    }

    private static void AssertSize(TerminalPane pane, float width, float height)
    {
        Vector2 size = ((RectTransform)pane.transform).rect.size;
        Assert.That(size.x, Is.EqualTo(width).Within(0.1f));
        Assert.That(size.y, Is.EqualTo(height).Within(0.1f));
    }
}
