using System;
using System.Collections.Generic;

// 배운 지식과 배울 수 있는 지식을 선으로 이은 트리로 learn 화면의 줄을 만드는 클래스
public class LearnScreen
{
    // 구분선의 최대 폭과, 비용을 이름 옆에 놓을 수 있는 최소 폭, 아스키 아트를 넣을 수 있는 최소 폭
    private const int MaxRuleColumns = 110;
    private const int SideCostColumns = 110;
    private const int ArtColumns = 64;

    // 아스키 아트 옆 정보와 이름 옆 비용이 시작하는 칸
    private const int HeaderInfoColumn = 26;
    private const int CostColumn = 34;

    // 선행 지식이 없는 항목의 앞 공백과, 그 아래 가지가 시작하는 앞 공백
    private const string RootIndent = "  ";
    private const string RootBranchIndent = "   ";

    private const string TitleColor = "#79C0FF";
    private const string EffectColor = "#3FB950";
    private const string ShortageColor = "#F85149";
    private const string DimColor = "#6E7681";
    private const string CostSeparator = " + ";

    // 맨 위에 그리는 learn 글자
    private static readonly string[] Art =
    {
        " _",
        "| |___ __ _ _ _ _ _",
        "| / -_) _` | '_| ' \\",
        "|_\\___\\__,_|_| |_||_|",
    };

    private readonly GameState _state;
    private readonly UnlockRules _rules;

    // 화면에 붙인 번호 순서대로 담은 배울 수 있는 지식
    private readonly List<KnowledgeBalance> _choices = new();

    // 지금 만들고 있는 화면과 폭
    private List<string> _lines;
    private int _columns;

    // 마지막으로 만든 화면에서 배울 수 있는 지식(번호 순서)
    public IReadOnlyList<KnowledgeBalance> Choices => _choices;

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
    }

    // 화면 폭에 맞는 줄을 만들어 목록에 담는다(안내가 있으면 맨 아래에 보임)
    public void Build(int columns, string message, List<string> lines)
    {
        _lines = lines;
        _columns = columns;
        _lines.Clear();
        _choices.Clear();

        // 트리를 먼저 만들어야 배울 수 있는 지식을 알 수 있으므로 머리글은 나중에 앞에 끼움
        AddTree();

        List<string> tree = new(_lines);
        _lines.Clear();
        AddHeader();
        _lines.AddRange(tree);

        // 아래 구분선과 안내
        _lines.Add(string.Empty);
        AddRule();
        if (message.Length > 0)
        {
            _lines.Add(message);
        }
    }

    // 이름, 배운 지식 수, 비용으로 쓰는 재화의 현재 값을 넣는다
    private void AddHeader()
    {
        string count = $"배운 지식 {LearnedCount} / {_state.Balance.Knowledge.Count}";
        List<Part> amounts = CollectAmounts();

        // 좁으면 이름만 한 줄로 표시
        if (_columns < ArtColumns)
        {
            _lines.Add($"{Colorize("learn", TitleColor)}  {count}");
            AddWrapped(string.Empty, string.Empty, 0, amounts, "  ");
            AddRule();
            return;
        }

        string infoStart = TerminalColumns.At(HeaderInfoColumn);
        _lines.Add(Colorize(Art[0], TitleColor));
        _lines.Add(Colorize(Art[1], TitleColor));
        _lines.Add($"{Colorize(Art[2], TitleColor)}{infoStart}{count}");
        string lastArt = Colorize(Art[3], TitleColor);
        if (amounts.Count > 0)
        {
            AddWrapped(lastArt, string.Empty, HeaderInfoColumn, amounts, "   ");
        }
        else
        {
            _lines.Add(lastArt);
        }

        AddRule();
    }

    // 배울 수 있는 지식의 비용에 쓰는 재화만 현재 값으로 모은다
    private List<Part> CollectAmounts()
    {
        SortedSet<ResourceType> types = new();
        foreach (KnowledgeBalance knowledge in _choices)
        {
            foreach (ResourceAmount cost in knowledge.Costs)
            {
                types.Add(cost.Type);
            }
        }

        List<Part> parts = new();
        foreach (ResourceType type in types)
        {
            parts.Add(new Part(ResourceText.FormatAmount(type, _state.GetAmount(type)), string.Empty));
        }

        return parts;
    }

    // 선행 지식이 없는 지식부터 아래 가지까지 트리로 넣는다
    private void AddTree()
    {
        List<KnowledgeBalance> roots = FindChildren(null);
        _lines.Add(string.Empty);
        bool wasTall = false;
        for (int i = 0; i < roots.Count; i++)
        {
            int start = _lines.Count;
            AddKnowledge(roots[i], RootIndent, RootBranchIndent);

            // 여러 줄인 항목은 앞뒤를 한 줄씩 띄움
            bool isTall = _lines.Count - start > 1;
            if (i > 0 && (isTall || wasTall) && _columns >= ArtColumns)
            {
                _lines.Insert(start, string.Empty);
            }

            wasTall = isTall;
        }
    }

    // 지식 하나와 그 아래 가지를 넣는다(head는 항목 앞, branchIndent는 아래 줄 앞에 그리는 선)
    private void AddKnowledge(KnowledgeBalance knowledge, string head, string branchIndent)
    {
        if (!_state.HasKnowledge(knowledge.Type))
        {
            AddChoice(knowledge, head, branchIndent);
            return;
        }

        // 배운 항목은 한 줄로 표시하고 다음 지식을 가지로 이음
        _lines.Add($"{Colorize(head, DimColor)}{Colorize("[v]", TitleColor)} {KnowledgeText.GetName(knowledge.Type)}");
        List<KnowledgeBalance> children = FindChildren(knowledge);
        for (int i = 0; i < children.Count; i++)
        {
            // 뒤에 형제가 더 있으면 세로선을 이어 그림
            string trunk = i < children.Count - 1 ? "|" : " ";
            AddKnowledge(children[i], $"{branchIndent}+-", $"{branchIndent}{trunk}  ");
        }
    }

    // 배울 수 있는 지식의 번호, 이름, 비용, 효과를 넣는다
    private void AddChoice(KnowledgeBalance knowledge, string head, string branchIndent)
    {
        // 살 수 없으면 전체를 흐리게 하고 부족한 재화만 빨간색으로 표시
        _choices.Add(knowledge);
        bool canAfford = _state.CanAfford(knowledge.Costs);
        string number = Colorize($"[{_choices.Count}]", canAfford ? TitleColor : DimColor);
        string name = KnowledgeText.GetName(knowledge.Type);
        string title = $"{Colorize(head, DimColor)}{number} {(canAfford ? name : Colorize(name, DimColor))}";

        List<Part> costs = new();
        foreach (ResourceAmount cost in knowledge.Costs)
        {
            string color = canAfford ? string.Empty : _state.CanAfford(cost) ? DimColor : ShortageColor;
            costs.Add(new Part(ResourceText.FormatCost(cost), color));
        }

        // 넓으면 비용을 이름 옆에, 좁으면 다음 줄에 놓음
        string detailHead = Colorize(branchIndent, DimColor);
        int detailColumn = branchIndent.Length + 3;
        if (_columns >= SideCostColumns)
        {
            string shortage = canAfford
                ? string.Empty
                : $"     {Colorize($"{GetShortage(knowledge)} 부족", ShortageColor)}";
            _lines.Add($"{title}{TerminalColumns.At(CostColumn)}{Join(costs, CostSeparator)}{shortage}");
        }
        else
        {
            _lines.Add(title);
            AddWrapped(detailHead, detailHead, detailColumn, costs, CostSeparator);
        }

        // 효과는 띄어쓰기 단위로 줄을 바꿈
        List<Part> effects = new();
        foreach (string word in $"> {KnowledgeText.GetEffect(knowledge, _state.Balance)}".Split(' '))
        {
            effects.Add(new Part(word, canAfford ? EffectColor : DimColor));
        }

        AddWrapped(detailHead, detailHead, detailColumn, effects, " ");
    }

    // 모자란 재화의 이름을 쉼표로 이어 돌려준다
    public string GetShortage(KnowledgeBalance knowledge)
    {
        List<string> names = new();
        foreach (ResourceAmount cost in knowledge.Costs)
        {
            if (!_state.CanAfford(cost))
            {
                names.Add(ResourceText.GetName(cost.Type));
            }
        }

        return string.Join(", ", names);
    }

    // parent 바로 아래에 놓을 지식을 찾는다(parent가 null이면 맨 위에 놓을 지식)
    private List<KnowledgeBalance> FindChildren(KnowledgeBalance parent)
    {
        List<KnowledgeBalance> children = new();
        foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
        {
            // 배웠거나 배울 수 있는 지식만 보임
            if (IsChildOf(knowledge, parent)
                && (_state.HasKnowledge(knowledge.Type) || _rules.IsKnowledgeUnlocked(knowledge)))
            {
                children.Add(knowledge);
            }
        }

        return children;
    }

    // parent 아래에 이을 지식인지 확인한다(선행 지식이 여러 개면 첫 번째 아래에만 놓음)
    private static bool IsChildOf(KnowledgeBalance knowledge, KnowledgeBalance parent)
    {
        IReadOnlyList<KnowledgeType> prerequisites = knowledge.Prerequisites;
        return parent == null
            ? prerequisites.Count == 0
            : prerequisites.Count > 0 && prerequisites[0] == parent.Type;
    }

    // 조각들을 column번째 칸부터 놓고, 폭을 넘으면 다음 줄의 같은 칸에서 이어 간다
    private void AddWrapped(string firstHead, string nextHead, int column, List<Part> parts, string separator)
    {
        // 이어지는 줄은 구분 글자로 시작함(예: + 평판 15)
        string nextLead = separator.TrimStart();
        string head = firstHead;
        string lead = string.Empty;
        List<Part> row = new();
        string plain = string.Empty;
        foreach (Part part in parts)
        {
            // 이 조각까지 넣었을 때 폭을 넘으면 지금까지 모은 줄을 끝냄
            string next = row.Count == 0 ? part.Text : plain + separator + part.Text;
            if (row.Count > 0 && column + TerminalColumns.Measure(next) > _columns)
            {
                _lines.Add($"{head}{TerminalColumns.At(column)}{lead}{Join(row, separator)}");
                head = nextHead;
                lead = nextLead;
                row.Clear();
                next = lead + part.Text;
            }

            row.Add(part);
            plain = next;
        }

        if (row.Count > 0)
        {
            _lines.Add($"{head}{TerminalColumns.At(column)}{lead}{Join(row, separator)}");
        }
    }

    // 폭에 맞는 구분선을 넣는다
    private void AddRule()
    {
        _lines.Add(new string('=', Math.Max(1, Math.Min(_columns, MaxRuleColumns))));
    }

    private static string Join(List<Part> parts, string separator)
    {
        return string.Join(separator, parts);
    }

    private static string Colorize(string text, string color)
    {
        return $"<color={color}>{text}</color>";
    }

    // 줄을 바꿀 때 나누지 않는 글자 조각(색이 비어 있으면 기본 색)
    private readonly struct Part
    {
        public string Text { get; }
        public string Color { get; }

        public Part(string text, string color)
        {
            Text = text;
            Color = color;
        }

        public override string ToString()
        {
            return Color.Length > 0 ? Colorize(Text, Color) : Text;
        }
    }
}
