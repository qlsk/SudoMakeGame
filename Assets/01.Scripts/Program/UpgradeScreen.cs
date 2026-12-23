using System;
using System.Collections.Generic;

// 해금된 업그레이드를 종류별 상자로 나눈 상점 표로 upgrade 화면의 줄을 만드는 클래스
public class UpgradeScreen
{
    // 이득, 패널티, 비용을 한 줄에 놓는 표의 폭(테두리 포함)
    private const int FrameColumns = 140;

    // 표에서 이름, 레벨, 이득, 패널티, 비용이 시작하는 칸
    private const int NameColumn = 4;
    private const int LevelColumn = 27;
    private const int GainColumn = 35;
    private const int PenaltyColumn = 73;
    private const int CostColumn = 97;

    // 표가 들어가지 않는 pane에서 이름, 레벨, 비용이 시작하는 칸과 이득이 시작하는 칸
    private const int CompactNameColumn = 2;
    private const int CompactLevelColumn = 23;
    private const int CompactCostColumn = 32;
    private const int CompactDetailColumn = 4;

    // 표가 들어가지 않아도 비용을 이름 옆에 놓을 수 있는 최소 폭
    private const int SideCostColumns = 64;

    private const string TitleColor = "#E3B341";
    private const string GainColor = "#3FB950";
    private const string PenaltyColor = "#F85149";
    private const string DimColor = CostText.DimColor;
    private const string SelectedMark = ">";
    private const string MaxText = "MAX";
    private const string AmountSeparator = "   ";

    // 맨 위에 그리는 upgrade 글자
    private static readonly string[] Art =
    {
        "                            _",
        " _  _ _ __  __ _ _ _ __ _ __| |___",
        "| || | '_ \\/ _` | '_/ _` / _` / -_)",
        " \\_,_| .__/\\__, |_| \\__,_\\__,_\\___|",
        "     |_|   |___/",
    };

    // 상자의 제목(UpgradeSection 순서)
    private static readonly string[] SectionTitles = { "능력치", "생산", "판매", "연구", "개발 방식", "장비", "한계치" };

    private readonly ScreenFrame _frame = new("upgrade", Art, TitleColor, FrameColumns, FrameColumns);
    private readonly GameState _state;
    private readonly UnlockRules _rules;
    private readonly UpgradeShop _shop;
    private readonly UpgradeText _text;
    private readonly CostText _costText;

    // 화면에 보이는 순서대로 담은 해금된 업그레이드
    private readonly List<UpgradeBalance> _items = new();

    // 표의 줄을 만들 때 재사용하는 목록
    private readonly List<string> _table = new();

    // 표에서 항목마다 첫 줄의 위치(제목이 있으면 제목 줄)
    private readonly List<int> _itemStarts = new();

    // 표에서 고른 항목이 차지하는 첫 줄과 다음 항목의 첫 줄, 화면에 보이는 첫 줄
    private int _selectedStart;
    private int _selectedEnd;
    private int _firstVisible;

    // 지금 만들고 있는 화면과 폭
    private List<string> _lines;
    private int _columns;

    // 마지막으로 만든 표에서 고를 수 있는 업그레이드(보이는 순서)
    public IReadOnlyList<UpgradeBalance> Items => _items;

    // 지금 고른 업그레이드(새 항목이 열려 표가 바뀌어도 유지, 열린 항목이 없으면 null)
    public UpgradeBalance Selected { get; private set; }

    public UpgradeScreen(GameState state)
    {
        _state = state;
        _rules = new UnlockRules(state);
        _shop = new UpgradeShop(state);
        _text = new UpgradeText(state);
        _costText = new CostText(state);
    }

    // 화면 크기에 맞는 줄을 만들어 목록에 담는다(안내가 있으면 맨 아래에 보임)
    public void Build(int columns, int rows, string message, List<string> lines)
    {
        // 표를 먼저 따로 만들어 고른 항목의 위치를 구함
        _columns = columns;
        CollectItems();
        AddTable();

        // 재화 값은 stats에서 보므로 이름만 넣음
        _frame.Begin(lines, columns, rows);
        _frame.AddPinnedHeader();

        // 표가 다 들어가지 않으면 고른 항목이 보이는 부분만 넣음(안내 자리는 항상 비워 둠)
        int messageRows = Math.Max(1, (TerminalColumns.Measure(message) + columns - 1) / columns);
        int visible = Math.Clamp(rows - lines.Count - messageRows, 1, _table.Count);
        _firstVisible = Math.Max(_firstVisible, _selectedEnd - visible);
        _firstVisible = Math.Min(_firstVisible, _selectedStart);
        _firstVisible = Math.Clamp(_firstVisible, 0, _table.Count - visible);

        // 맨 위에서 항목의 중간이 잘리지 않게 다음 항목의 첫 줄부터 보임
        foreach (int start in _itemStarts)
        {
            if (start >= _firstVisible)
            {
                _firstVisible = start;
                break;
            }
        }

        lines.AddRange(_table.GetRange(_firstVisible, Math.Min(visible, _table.Count - _firstVisible)));
        if (message.Length > 0)
        {
            lines.Add(message);
        }
    }

    // 고른 업그레이드를 위(-1)나 아래(1)로 옮긴다(처음과 끝에서 멈춤)
    public void MoveSelection(int direction)
    {
        if (_items.Count == 0)
        {
            return;
        }

        int index = Math.Max(0, _items.IndexOf(Selected));
        Selected = _items[Math.Clamp(index + direction, 0, _items.Count - 1)];
    }

    // 해금된 업그레이드를 상자 순서대로 모으고, 고른 것이 없으면 첫 번째를 고른다(열린 항목이 없으면 null)
    private void CollectItems()
    {
        _items.Clear();
        for (int i = 0; i < SectionTitles.Length; i++)
        {
            foreach (UpgradeBalance upgrade in _state.Balance.Upgrades)
            {
                if (upgrade.Section == (UpgradeSection)i && _rules.IsUpgradeUnlocked(upgrade))
                {
                    _items.Add(upgrade);
                }
            }
        }

        if (!_items.Contains(Selected))
        {
            Selected = _items.Count > 0 ? _items[0] : null;
        }
    }

    // 업그레이드를 종류별 상자로 나눈 표를 만든다
    private void AddTable()
    {
        _lines = _table;
        _frame.Begin(_table, _columns, 0);
        _itemStarts.Clear();
        _selectedStart = 0;
        _selectedEnd = 0;
        for (int i = 0; i < _items.Count; i++)
        {
            // 종류가 바뀌면 제목을 넣음(위 상자의 아래 테두리를 겸함)
            int start = _table.Count;
            _itemStarts.Add(start);
            if (i == 0 || _items[i].Section != _items[i - 1].Section)
            {
                _frame.AddBorder(SectionTitles[(int)_items[i].Section]);
            }

            AddUpgrade(_items[i]);
            if (_items[i] == Selected)
            {
                _selectedStart = start;
                _selectedEnd = _table.Count;
            }
        }

        // 마지막 상자를 닫고, 마지막 항목을 골랐으면 닫는 테두리까지 보이게 함
        _frame.AddBorder();
        if (_items.Count > 0 && _items[^1] == Selected)
        {
            _selectedEnd = _table.Count;
        }
    }

    // 업그레이드 하나의 선택 표시, 이름, 레벨, 이득, 패널티, 비용을 넣는다
    private void AddUpgrade(UpgradeBalance upgrade)
    {
        // 최대 레벨이면 비용 대신 MAX를 표시
        bool isMaxLevel = _shop.IsMaxLevel(upgrade);
        List<ResourceAmount> costs = _shop.GetCosts(upgrade);
        List<ColoredText> costParts = isMaxLevel
            ? new List<ColoredText> { new(MaxText, GainColor) }
            : _costText.CreateCosts(costs);

        // 살 수 없는 항목은 흐리게 표시
        bool isDim = !isMaxLevel && !_state.CanAfford(costs);
        string mark = upgrade == Selected ? _frame.Accent(SelectedMark) : string.Empty;
        string name = Dim(upgrade.DisplayName, isDim);
        string level = Dim($"Lv.{_state.GetUpgradeLevel(upgrade.Type)}", isDim);
        ColoredText gain = new(_text.GetGain(upgrade), isDim ? DimColor : GainColor);
        ColoredText penalty = new(_text.GetPenalty(upgrade), isDim ? DimColor : PenaltyColor);
        if (_frame.IsCompact)
        {
            AddCompact($"{mark}{At(CompactNameColumn)}{name}{At(CompactLevelColumn)}{level}", gain, penalty, costParts);
        }
        else
        {
            AddWide($"{mark}{At(NameColumn)}{name}{At(LevelColumn)}{level}", gain, penalty, costParts);
        }
    }

    // 표의 한 줄로 넣는다(비용이 길면 다음 줄의 비용 칸에서 이어 감)
    private void AddWide(string title, ColoredText gain, ColoredText penalty, List<ColoredText> costs)
    {
        string head = $"{title}{At(GainColumn)}{gain}{At(PenaltyColumn)}{(penalty.Text.Length > 0 ? penalty : "-")}";
        int costColumns = FrameColumns - 1 - CostColumn;
        foreach (string row in TerminalLayout.Wrap(costs, costColumns, CostText.Separator))
        {
            _frame.AddFramed($"{head}{At(CostColumn)}{row}");
            head = string.Empty;
        }
    }

    // 좁은 화면에 이름과 비용, 이득과 패널티를 여러 줄로 넣는다
    private void AddCompact(string title, ColoredText gain, ColoredText penalty, List<ColoredText> costs)
    {
        // 폭이 되면 비용을 이름 옆에, 안 되면 다음 줄에 놓음
        int costColumn = CompactDetailColumn;
        string head = title;
        if (_columns >= SideCostColumns)
        {
            costColumn = CompactCostColumn;
        }
        else
        {
            _lines.Add(title);
            head = string.Empty;
        }

        foreach (string row in TerminalLayout.Wrap(costs, _columns - costColumn, CostText.Separator))
        {
            _lines.Add($"{head}{At(costColumn)}{row}");
            head = string.Empty;
        }

        // 이득과 패널티를 이어서 놓음
        List<ColoredText> effects = new() { gain };
        if (penalty.Text.Length > 0)
        {
            effects.Add(penalty);
        }

        foreach (string row in TerminalLayout.Wrap(effects, _columns - CompactDetailColumn, AmountSeparator))
        {
            _lines.Add($"{At(CompactDetailColumn)}{row}");
        }
    }

    private static string At(int column)
    {
        return TerminalColumns.At(column);
    }

    private static string Dim(string text, bool isDim)
    {
        return isDim ? Colorize(text, DimColor) : text;
    }

    private static string Colorize(string text, string color)
    {
        return new ColoredText(text, color).ToString();
    }
}
