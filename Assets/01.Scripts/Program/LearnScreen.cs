using System;
using System.Collections.Generic;

// 지식 목록과 고른 지식의 상세 내용으로 learn 화면의 줄을 만드는 클래스
public class LearnScreen
{
    // 구분선의 최대 폭
    private const int MaxRuleColumns = 110;

    // 상세 내용에서 값이 시작하는 칸
    private const int DetailColumn = 6;

    // 낮은 pane에서도 목록에 보일 최소 줄 수
    private const int MinListRows = 3;

    private const string TitleColor = "#79C0FF";

    // 재화가 모자란 항목, 배울 수 있는 항목, 한계치가 모자란 항목, 배운 항목의 색
    private const string ShortColor = CostText.DimColor;
    private const string AvailableColor = "#FFFFFF";
    private const string OverLimitColor = CostText.ShortageColor;
    private const string LearnedColor = "#3FB950";

    // 맨 위에 그리는 learn 글자
    private static readonly string[] Art =
    {
        " _",
        "| |___ __ _ _ _ _ _",
        "| / -_) _` | '_| ' \\",
        "|_\\___\\__,_|_| |_||_|",
    };

    private readonly ScreenFrame _frame = new("learn", Art, TitleColor, MaxRuleColumns);
    private readonly GameState _state;
    private readonly UnlockRules _rules;
    private readonly CostText _costText;

    // 화면에 보이는 지식(배울 수 있는 지식 다음에 배운 지식)
    private readonly List<KnowledgeBalance> _items = new();

    // 상세 내용을 만들 때 재사용하는 목록
    private readonly List<string> _detail = new();

    // 목록에서 보이는 첫 항목의 위치
    private int _firstVisible;

    // 지금 고른 지식(다른 pane에서 배워 목록이 바뀌어도 유지)
    public KnowledgeBalance Selected { get; private set; }

    // 배운 지식 수
    public int LearnedCount
    {
        get
        {
            int count = 0;
            foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
            {
                count += _state.HasKnowledge(knowledge.Type) ? 1 : 0;
            }

            return count;
        }
    }

    public LearnScreen(GameState state)
    {
        _state = state;
        _rules = new UnlockRules(state);
        _costText = new CostText(state);
    }

    // 화면의 줄을 만들어 목록에 담는다(고른 지식의 상세 내용과 안내가 맨 아래에 보임)
    public void Build(int columns, int rows, string message, List<string> lines)
    {
        _frame.Begin(lines, columns, rows);
        _frame.AddPinnedHeader();
        _frame.AddRule();
        CollectItems();
        int selected = GetSelectedIndex();

        // 고른 지식이 바뀌어도 목록이 흔들리지 않게 가장 긴 상세 내용의 자리를 남김
        int detailRows = 0;
        foreach (KnowledgeBalance knowledge in _items)
        {
            FillDetail(knowledge, columns);
            detailRows = Math.Max(detailRows, _detail.Count);
        }

        // 목록이 다 들어가지 않으면 고른 지식이 보이는 부분만 넣음(구분선과 안내의 두 줄도 뺌)
        int visible = Math.Min(_items.Count, Math.Max(MinListRows, rows - lines.Count - 2 - detailRows));
        _firstVisible = Math.Clamp(_firstVisible, selected - visible + 1, selected);
        _firstVisible = Math.Clamp(_firstVisible, 0, _items.Count - visible);
        for (int i = _firstVisible; i < _firstVisible + visible; i++)
        {
            lines.Add($"{(i == selected ? _frame.Accent(">") : " ")} {BuildItem(_items[i])}");
        }

        _frame.AddRule();
        FillDetail(Selected, columns);
        lines.AddRange(_detail);
        if (message.Length > 0)
        {
            lines.Add(message);
        }
    }

    // 고른 지식을 위(-1)나 아래(1)로 옮긴다(처음과 끝에서 멈춤)
    public void MoveSelection(int direction)
    {
        Selected = _items[Math.Clamp(GetSelectedIndex() + direction, 0, _items.Count - 1)];
    }

    // 고른 지식을 배우기 직전에 옆의 배울 수 있는 지식을 고른다(아래, 위 순서로 찾고 없으면 다음에 그릴 때 첫 항목)
    public void SelectNeighbor()
    {
        int index = GetSelectedIndex();
        if (index + 1 < _items.Count && !_state.HasKnowledge(_items[index + 1].Type))
        {
            Selected = _items[index + 1];
        }
        else
        {
            Selected = index > 0 ? _items[index - 1] : null;
        }
    }

    // 배울 수 있는 지식을 먼저, 배운 지식을 맨 아래에 모은다
    private void CollectItems()
    {
        _items.Clear();
        foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
        {
            if (!_state.HasKnowledge(knowledge.Type) && _rules.IsKnowledgeUnlocked(knowledge))
            {
                _items.Add(knowledge);
            }
        }

        foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
        {
            if (_state.HasKnowledge(knowledge.Type))
            {
                _items.Add(knowledge);
            }
        }
    }

    // 고른 지식의 목록 위치를 돌려준다(아직 고르지 않았으면 첫 번째를 고름)
    private int GetSelectedIndex()
    {
        int index = Math.Max(0, _items.IndexOf(Selected));
        Selected = _items[index];
        return index;
    }

    // 상태에 맞는 색으로 표시와 이름을 만든다(배운 지식은 v)
    private string BuildItem(KnowledgeBalance knowledge)
    {
        string mark = _state.HasKnowledge(knowledge.Type) ? "v" : " ";
        return ScreenFrame.Colorize($"[{mark}] {knowledge.DisplayName}", GetColor(knowledge));
    }

    private string GetColor(KnowledgeBalance knowledge)
    {
        if (_state.HasKnowledge(knowledge.Type))
        {
            return LearnedColor;
        }

        if (_state.ExceedsLimit(knowledge.Costs))
        {
            return OverLimitColor;
        }

        return _state.CanAfford(knowledge.Costs) ? AvailableColor : ShortColor;
    }

    // 지식의 이름, 상태, 비용, 효과를 상세 내용 목록에 담는다
    private void FillDetail(KnowledgeBalance knowledge, int columns)
    {
        _detail.Clear();
        _detail.Add(_frame.Accent(knowledge.DisplayName));
        AddDetail("상태", TerminalLayout.SplitWords(GetStatus(knowledge), GetColor(knowledge)), " ", columns);
        AddDetail("비용", CreateCosts(knowledge), CostText.Separator, columns);
        AddDetail(
            "효과",
            TerminalLayout.SplitWords(KnowledgeText.GetEffect(knowledge, _state.Balance), string.Empty),
            " ",
            columns);
    }

    // 상태를 글로 만든다(모자라면 어떤 재화인지 함께 보임)
    private string GetStatus(KnowledgeBalance knowledge)
    {
        if (_state.HasKnowledge(knowledge.Type))
        {
            return "해금 완료";
        }

        if (_state.ExceedsLimit(knowledge.Costs))
        {
            return $"용량 부족: {_costText.GetOverLimit(knowledge.Costs)}";
        }

        return _state.CanAfford(knowledge.Costs)
            ? "해금 가능"
            : $"재화 부족: {_costText.GetShortage(knowledge.Costs)}";
    }

    // 비용을 조각으로 만든다(배운 지식은 이미 냈으므로 부족한 재화를 표시하지 않음)
    private List<ColoredText> CreateCosts(KnowledgeBalance knowledge)
    {
        if (!_state.HasKnowledge(knowledge.Type))
        {
            return _costText.CreateCosts(knowledge.Costs);
        }

        List<ColoredText> costs = new();
        foreach (ResourceAmount cost in knowledge.Costs)
        {
            costs.Add(new ColoredText(ResourceText.FormatCost(_state.GetResource(cost.Type), cost.Amount)));
        }

        return costs;
    }

    // 이름표 옆에 값을 놓고, 폭을 넘으면 다음 줄의 같은 칸에서 이어 간다
    private void AddDetail(string label, List<ColoredText> parts, string separator, int columns)
    {
        string head = ScreenFrame.Colorize(label, CostText.DimColor);
        foreach (string row in TerminalLayout.Wrap(parts, columns - DetailColumn, separator))
        {
            _detail.Add($"{head}{TerminalColumns.At(DetailColumn)}{row}");
            head = string.Empty;
        }
    }
}
