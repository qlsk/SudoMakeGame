using System.Collections.Generic;
using UnityEngine;

// pane 분할 트리를 관리하고 각 pane이 차지할 영역을 계산하는 클래스
public class PaneLayout
{
    // 분할 트리의 노드(pane이 있으면 잎, 없으면 둘로 나뉜 영역)
    private class Node
    {
        public TerminalPane Pane { get; set; }
        public bool IsVerticalSplit { get; set; }
        public Node First { get; set; }
        public Node Second { get; set; }
        public Node Parent { get; set; }
        public bool IsLeaf => Pane != null;
    }

    // 화면의 폭과 높이를 반으로 줄일 수 있는 횟수(가장 작은 pane은 화면의 1/8)
    private const int MaxWidthHalvings = 2;
    private const int MaxHeightHalvings = 1;

    private readonly Dictionary<TerminalPane, Node> _leaves = new();
    private Node _root;

    // focused를 나눌 수 있으면 그대로, 더 나눌 수 없으면 나눌 수 있는 pane 중 가장 큰 것을 돌려준다(없으면 null)
    public TerminalPane FindSplitTarget(TerminalPane focused)
    {
        if (CanSplit(focused))
        {
            return focused;
        }

        // 크기가 같으면 화면 위치가 앞선 pane을 고름
        List<TerminalPane> panes = new();
        CollectPanes(panes);
        TerminalPane largest = null;
        int fewestHalvings = int.MaxValue;
        foreach (TerminalPane pane in panes)
        {
            int halvings = CountHalvings(pane, false) + CountHalvings(pane, true);
            if (CanSplit(pane) && halvings < fewestHalvings)
            {
                largest = pane;
                fewestHalvings = halvings;
            }
        }

        return largest;
    }

    // pane을 위아래로 나눌지 정한다(긴 쪽을 나누고, 그쪽을 더 줄일 수 없으면 다른 쪽을 나눔)
    public bool ShouldSplitVertically(TerminalPane pane)
    {
        Rect rect = pane.RectTransform.rect;
        return rect.height > rect.width ? CanHalve(pane, true) : !CanHalve(pane, false);
    }

    // 폭이나 높이를 한 번 더 줄일 수 있는지 확인한다
    private bool CanSplit(TerminalPane pane)
    {
        return CanHalve(pane, false) || CanHalve(pane, true);
    }

    // 높이(isVertical)나 폭을 한 번 더 줄일 수 있는지 확인한다
    private bool CanHalve(TerminalPane pane, bool isVertical)
    {
        return CountHalvings(pane, isVertical) < (isVertical ? MaxHeightHalvings : MaxWidthHalvings);
    }

    // pane이 될 때까지 화면의 높이(isVertical)나 폭을 반으로 줄인 횟수를 센다
    private int CountHalvings(TerminalPane pane, bool isVertical)
    {
        int count = 0;
        for (Node node = _leaves[pane].Parent; node != null; node = node.Parent)
        {
            count += node.IsVerticalSplit == isVertical ? 1 : 0;
        }

        return count;
    }

    // target pane을 반으로 나눠 newPane을 뒤쪽(오른쪽 또는 아래)에 넣는다
    public void Split(TerminalPane target, TerminalPane newPane, bool isVerticalSplit)
    {
        // 첫 pane이면 루트가 됨
        if (_root == null)
        {
            _root = new Node { Pane = newPane };
            _leaves[newPane] = _root;
            return;
        }

        // 기존 잎을 분할 노드로 바꾸고 자식 두 개를 붙임
        Node node = _leaves[target];
        node.First = new Node { Pane = target, Parent = node };
        node.Second = new Node { Pane = newPane, Parent = node };
        node.Pane = null;
        node.IsVerticalSplit = isVerticalSplit;

        // 잎 목록 갱신
        _leaves[target] = node.First;
        _leaves[newPane] = node.Second;
    }

    // pane을 트리에서 빼고 형제가 그 자리를 채우게 한 뒤, 포커스를 받을 pane을 돌려준다
    public TerminalPane Remove(TerminalPane pane)
    {
        // 잎 찾기
        Node node = _leaves[pane];
        _leaves.Remove(pane);

        // 루트였으면 트리를 비움
        Node parent = node.Parent;
        if (parent == null)
        {
            _root = null;
            return null;
        }

        // 형제 안에서 닫힌 pane과 맞닿은 pane을 고름(형제가 뒤쪽이면 그 맨 앞, 앞쪽이면 그 맨 뒤)
        bool isClosingFirst = parent.First == node;
        Node sibling = isClosingFirst ? parent.Second : parent.First;
        TerminalPane nextFocus = FindEdgePane(sibling, isClosingFirst);
        parent.Pane = sibling.Pane;
        parent.IsVerticalSplit = sibling.IsVerticalSplit;
        parent.First = sibling.First;
        parent.Second = sibling.Second;

        // 올라간 자식과 잎 목록의 연결 갱신
        if (parent.IsLeaf)
        {
            _leaves[parent.Pane] = parent;
            return nextFocus;
        }

        parent.First.Parent = parent;
        parent.Second.Parent = parent;
        return nextFocus;
    }

    // 노드 아래에서 맨 앞(또는 맨 뒤) 잎의 pane을 찾는다
    private static TerminalPane FindEdgePane(Node node, bool isFront)
    {
        while (!node.IsLeaf)
        {
            node = isFront ? node.First : node.Second;
        }

        return node.Pane;
    }

    // 화면 위치 순서(왼쪽·위 → 오른쪽·아래)로 pane을 채운다
    public void CollectPanes(List<TerminalPane> result)
    {
        result.Clear();
        if (_root != null)
        {
            CollectPanes(_root, result);
        }
    }

    // 앞쪽 자식부터 잎을 차례로 모은다
    private static void CollectPanes(Node node, List<TerminalPane> result)
    {
        if (node.IsLeaf)
        {
            result.Add(node.Pane);
            return;
        }

        CollectPanes(node.First, result);
        CollectPanes(node.Second, result);
    }

    // 트리에 따라 모든 pane의 앵커를 배치한다
    public void Apply()
    {
        if (_root != null)
        {
            Apply(_root, new Rect(0f, 0f, 1f, 1f));
        }
    }

    // 노드 하나에 영역을 배정하고 자식에게 나눠 준다
    private static void Apply(Node node, Rect area)
    {
        // 잎이면 pane을 영역에 맞춤
        if (node.IsLeaf)
        {
            RectTransform rectTransform = node.Pane.RectTransform;
            rectTransform.anchorMin = area.min;
            rectTransform.anchorMax = area.max;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
            return;
        }

        // 위아래 분할은 위쪽이 First, 좌우 분할은 왼쪽이 First
        if (node.IsVerticalSplit)
        {
            float half = area.height * 0.5f;
            Apply(node.First, new Rect(area.x, area.y + half, area.width, half));
            Apply(node.Second, new Rect(area.x, area.y, area.width, half));
        }
        else
        {
            float half = area.width * 0.5f;
            Apply(node.First, new Rect(area.x, area.y, half, area.height));
            Apply(node.Second, new Rect(area.x + half, area.y, half, area.height));
        }
    }
}
