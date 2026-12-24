using System;
using System.Collections.Generic;

// 스킬을 tree 명령어처럼 그린 트리와 고른 스킬의 상세 내용으로 upgrade 화면의 줄을 만드는 클래스
public class UpgradeScreen
{
    // 아직 열리지 않은 스킬의 이름
    private const string LockedName = "???";

    // 줄 앞의 선택 표시(폭을 맞춰야 하므로 고르지 않은 줄은 빈칸)
    private const string SelectedMark = "> ";
    private const string EmptyMark = "  ";

    // 상세 내용에서 값이 시작하는 칸
    private const int DetailColumn = 6;

    // 이보다 좁으면 트리의 가지를 두 칸으로 줄여 긴 이름도 한 줄에 넣음
    private const int WideBranchColumns = 50;

    private const string TitleColor = "#E3B341";
    private const string LockedColor = "#484F58";
    private const string ShortageColor = "#8B949E";
    private const string MaxColor = "#3FB950";
    private const string MaxText = "MAX";

    // 맨 위에 그리는 upgrade 글자
    private static readonly string[] Art =
    {
        "                            _",
        " _  _ _ __  __ _ _ _ __ _ __| |___",
        "| || | '_ \\/ _` | '_/ _` / _` / -_)",
        " \\_,_| .__/\\__, |_| \\__,_\\__,_\\___|",
        "     |_|   |___/",
    };

    private readonly ScreenFrame _frame = new(ProgramNames.Upgrade, Art, TitleColor);
    private readonly GameState _state;
    private readonly UnlockRules _rules;
    private readonly SkillShop _shop;
    private readonly SkillText _text;

    // 트리에 보이는 스킬(위에서부터)과 스킬마다 이름 앞에 그릴 가지
    private readonly List<SkillBalance> _items = new();
    private readonly List<string> _branches = new();

    // 고른 스킬의 상세 내용을 만들 때 재사용하는 목록
    private readonly List<string> _detail = new();

    // 트리에서 화면에 보이는 첫 줄
    private int _firstVisible;

    // 마지막으로 만든 트리에서 고를 수 있는 스킬(보이는 순서)
    public IReadOnlyList<SkillBalance> Items => _items;

    // 지금 고른 스킬(새 스킬이 열려 줄이 늘어도 유지)
    public SkillBalance Selected { get; private set; }

    public UpgradeScreen(GameState state)
    {
        _state = state;
        _rules = new UnlockRules(state);
        _shop = new SkillShop(state);
        _text = new SkillText(state);
    }

    // 화면 크기에 맞는 줄을 만들어 목록에 담는다(안내가 있으면 상세 내용 아래에 보임)
    public void Build(int columns, int rows, string message, List<string> lines)
    {
        CollectItems(columns >= WideBranchColumns);
        BuildDetail(columns);
        if (message.Length > 0)
        {
            _detail.Add(message);
        }

        // 이름을 넣고, 구분선 두 줄과 상세 내용을 뺀 나머지 높이에 트리를 넣음
        _frame.Begin(lines, columns, rows);
        _frame.AddPinnedHeader();
        _frame.AddRule();
        AddTree(lines, rows - lines.Count - 1 - _detail.Count);
        _frame.AddRule();
        lines.AddRange(_detail);
    }

    // 고른 스킬을 위(-1)나 아래(1)로 옮긴다(가지와 상관없이 보이는 순서대로, 처음과 끝에서 멈춤)
    public void MoveSelection(int direction)
    {
        int index = _items.IndexOf(Selected);
        Selected = _items[Math.Clamp(index + direction, 0, _items.Count - 1)];
    }

    // 여는 조건을 표시한다(예: 기초 프로그래밍 Lv.5에 열림)
    public string GetUnlockText(SkillBalance skill)
    {
        return $"{_state.GetSkill(skill.Prerequisite).DisplayName} Lv.{skill.RequiredLevel}에 열림";
    }

    // 보일 스킬을 트리 순서대로 모으고, 고른 것이 없으면 첫 번째를 고른다
    private void CollectItems(bool isWide)
    {
        _items.Clear();
        _branches.Clear();
        foreach (SkillBalance skill in _state.Balance.Skills)
        {
            if (!skill.HasPrerequisite)
            {
                AddItem(skill, string.Empty, string.Empty, isWide);
            }
        }

        Selected ??= _items[0];
    }

    // 스킬 하나와 그 아래의 보이는 스킬을 모은다(indent는 아래 스킬들의 가지 앞에 붙음)
    private void AddItem(SkillBalance skill, string branch, string indent, bool isWide)
    {
        _items.Add(skill);
        _branches.Add(branch);

        List<SkillBalance> children = new();
        foreach (SkillBalance child in _state.Balance.Skills)
        {
            if (child.HasPrerequisite && child.Prerequisite == skill.Type && _rules.IsSkillVisible(child))
            {
                children.Add(child);
            }
        }

        // 마지막 가지는 아래로 이어지는 선을 그리지 않음
        for (int i = 0; i < children.Count; i++)
        {
            bool isLast = i == children.Count - 1;
            string childBranch = isWide ? (isLast ? "└── " : "├── ") : (isLast ? "└ " : "├ ");
            string childIndent = isWide ? (isLast ? "    " : "│   ") : (isLast ? "  " : "│ ");
            AddItem(children[i], indent + childBranch, indent + childIndent, isWide);
        }
    }

    // 트리에서 고른 스킬이 보이는 부분만 높이에 맞게 넣는다
    private void AddTree(List<string> lines, int room)
    {
        int visible = Math.Clamp(room, 1, _items.Count);
        int selected = _items.IndexOf(Selected);
        _firstVisible = Math.Clamp(_firstVisible, selected - visible + 1, selected);
        _firstVisible = Math.Clamp(_firstVisible, 0, _items.Count - visible);
        for (int i = _firstVisible; i < _firstVisible + visible; i++)
        {
            string mark = i == selected ? _frame.Accent(SelectedMark) : EmptyMark;
            lines.Add($"{mark}{ScreenFrame.Colorize(_branches[i], LockedColor)}{FormatName(_items[i])}");
        }
    }

    // 스킬의 이름과 레벨을 상태에 맞는 색으로 표시한다
    private string FormatName(SkillBalance skill)
    {
        if (!_rules.IsSkillUnlocked(skill))
        {
            return ScreenFrame.Colorize(LockedName, LockedColor);
        }

        string text = $"{skill.DisplayName} [{_state.GetSkillLevel(skill.Type)}/{skill.MaxLevel}]";
        if (_shop.IsMaxLevel(skill))
        {
            return ScreenFrame.Colorize(text, MaxColor);
        }

        return _shop.CanBuy(skill) ? text : ScreenFrame.Colorize(text, ShortageColor);
    }

    // 고른 스킬의 레벨, 효과, 비용을 만든다(잠긴 스킬은 여는 조건만)
    private void BuildDetail(int columns)
    {
        _detail.Clear();
        if (!_rules.IsSkillUnlocked(Selected))
        {
            _detail.Add(GetUnlockText(Selected));
            return;
        }

        _detail.Add($"{_frame.Accent(Selected.DisplayName)}"
            + $"  Lv.{_state.GetSkillLevel(Selected.Type)} / {Selected.MaxLevel}");
        AddDetail("효과", _text.GetEffect(Selected), string.Empty, columns);

        // 단축키로 쓰는 스킬은 조작법도 보임
        string controls = SkillText.GetControls(Selected);
        if (controls.Length > 0)
        {
            AddDetail("조작", controls, string.Empty, columns);
        }

        if (_shop.IsMaxLevel(Selected))
        {
            _detail.Add(ScreenFrame.Colorize(MaxText, MaxColor));
            return;
        }

        // 이정표 스킬은 쓰지 않고 넘기기만 하면 되는 누적 팬도 보임
        if (Selected.RequiredFans > 0d)
        {
            string fans = $"누적 팬 {TerminalFormat.Compact(Selected.RequiredFans, roundUp: true)}"
                + $" (보유 {TerminalFormat.Number(_state.GetAmount(ResourceType.Fans))})";
            string color = _shop.HasEnoughFans(Selected) ? string.Empty : CostText.ShortageColor;
            AddDetail("조건", fans, color, columns);
        }

        // 재화가 여러 개면 한 줄에 하나씩 보임
        string label = "비용";
        foreach (ResourceAmount cost in _shop.GetCosts(Selected))
        {
            _detail.Add($"{label}{TerminalColumns.At(DetailColumn)}{CostText.Format(_state, cost)}");
            label = string.Empty;
        }
    }

    // 항목 이름과 내용을 넣는다(폭을 넘으면 띄어쓰기에서 줄을 바꿔 내용 칸에 맞춤)
    private void AddDetail(string label, string text, string color, int columns)
    {
        List<ColoredText> words = TerminalLayout.SplitWords(text, color);
        foreach (string row in TerminalLayout.Wrap(words, columns - DetailColumn, " "))
        {
            _detail.Add($"{label}{TerminalColumns.At(DetailColumn)}{row}");
            label = string.Empty;
        }
    }
}
