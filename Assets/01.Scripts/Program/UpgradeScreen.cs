using System;
using System.Collections.Generic;

// 해금된 업그레이드를 종류별 상자로 나눈 상점 표로 upgrade 화면의 줄을 만드는 클래스
public class UpgradeScreen
{
    // 이득, 패널티, 비용을 한 줄에 놓는 표의 폭(테두리 포함)
    private const int FrameColumns = 140;

    // 표에서 번호, 이름, 레벨, 이득, 패널티, 비용이 시작하는 칸
    private const int NumberColumn = 2;
    private const int NameColumn = 7;
    private const int LevelColumn = 27;
    private const int GainColumn = 35;
    private const int PenaltyColumn = 73;
    private const int CostColumn = 97;

    // 표가 들어가지 않는 pane에서 레벨, 비용이 시작하는 칸과 이득이 시작하는 칸
    private const int CompactLevelColumn = 23;
    private const int CompactCostColumn = 32;
    private const int CompactDetailColumn = 5;

    // 아스키 아트를 넣을 수 있는 최소 폭과 그 옆 보유량이 시작하는 줄과 칸
    private const int ArtColumns = 64;
    private const int AmountRow = 2;
    private const int AmountColumn = 39;

    private const string TitleColor = "#E3B341";
    private const string GainColor = "#3FB950";
    private const string PenaltyColor = "#F85149";
    private const string DimColor = CostText.DimColor;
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

    // 상자의 제목과 그 안에 놓을 업그레이드(표시 순서)
    private static readonly Section[] Sections =
    {
        new(
            "능력치",
            UpgradeType.Planning,
            UpgradeType.Marketing,
            UpgradeType.CodingPractice,
            UpgradeType.StudyGroup,
            UpgradeType.PrivateStudio),
        new(
            "생산",
            UpgradeType.Outsourcing,
            UpgradeType.OpenSource,
            UpgradeType.Modularization,
            UpgradeType.LogCollection,
            UpgradeType.TestAutomation),
        new(
            "판매",
            UpgradeType.AbTest,
            UpgradeType.CommunityManager,
            UpgradeType.MerchandiseStore,
            UpgradeType.TrailerProduction,
            UpgradeType.SaleEvent),
        new(
            "연구",
            UpgradeType.ResearchLab,
            UpgradeType.Patent,
            UpgradeType.CompilerOptimization,
            UpgradeType.EngineDevelopment,
            UpgradeType.EngineLicense),
        new(
            "개발 방식",
            UpgradeType.QualityAssurance,
            UpgradeType.CodeReview,
            UpgradeType.CrunchMode,
            UpgradeType.BuildCache,
            UpgradeType.ReleaseNotes,
            UpgradeType.BugTriage),
        new(
            "장비",
            UpgradeType.Cpu,
            UpgradeType.Ram,
            UpgradeType.Gpu,
            UpgradeType.ErgonomicChair,
            UpgradeType.EspressoMachine,
            UpgradeType.NoiseCancelingHeadphones,
            UpgradeType.ModelOptimization),
        new(
            "한계치",
            UpgradeType.Hdd,
            UpgradeType.Whiteboard,
            UpgradeType.Nas,
            UpgradeType.CloudStorage,
            UpgradeType.MechanicalKeyboard,
            UpgradeType.MeetingRoom,
            UpgradeType.AdChannel,
            UpgradeType.PackageRegistry,
            UpgradeType.FanForum,
            UpgradeType.PreorderPage,
            UpgradeType.TestServer,
            UpgradeType.DataWarehouse,
            UpgradeType.ResearchWing,
            UpgradeType.EngineRepository),
    };

    private readonly GameState _state;
    private readonly UnlockRules _rules;
    private readonly UpgradeShop _shop;
    private readonly UpgradeText _text;
    private readonly CostText _costText;

    // 종류로 밸런스 수치를 찾는 표
    private readonly Dictionary<UpgradeType, UpgradeBalance> _upgrades = new();

    // 화면에 붙인 번호 순서대로 담은 살 수 있는 업그레이드
    private readonly List<UpgradeBalance> _choices = new();

    // 지금 만들고 있는 화면과 폭
    private List<string> _lines;
    private int _columns;

    // 마지막으로 만든 화면에서 고를 수 있는 업그레이드(번호 순서)
    public IReadOnlyList<UpgradeBalance> Choices => _choices;

    private bool IsWide => _columns >= FrameColumns;

    public UpgradeScreen(GameState state)
    {
        _state = state;
        _rules = new UnlockRules(state);
        _shop = new UpgradeShop(state);
        _text = new UpgradeText(state);
        _costText = new CostText(state);

        // 밸런스 데이터를 종류로 찾을 수 있게 정리
        foreach (UpgradeBalance upgrade in state.Balance.Upgrades)
        {
            _upgrades.Add(upgrade.Type, upgrade);
        }
    }

    // 화면 폭에 맞는 줄을 만들어 목록에 담는다(안내가 있으면 맨 아래에 보임)
    public void Build(int columns, string message, List<string> lines)
    {
        _lines = lines;
        _columns = columns;
        _lines.Clear();
        _choices.Clear();

        AddHeader();
        foreach (Section section in Sections)
        {
            AddSection(section);
        }

        // 마지막 상자를 닫고 안내를 넣음
        AddBorder(string.Empty);
        if (message.Length > 0)
        {
            _lines.Add(message);
        }
    }

    // 이름과 비용으로 쓰는 재화의 현재 값을 넣는다
    private void AddHeader()
    {
        List<ColoredText> amounts = _costText.CreateAmounts(CollectCostTypes());

        // 좁으면 이름만 한 줄로 표시
        if (_columns < ArtColumns)
        {
            _lines.Add(Colorize("upgrade", TitleColor));
            _lines.AddRange(TerminalLayout.Wrap(amounts, _columns, AmountSeparator));
            return;
        }

        // 아스키 아트 옆에 보유량을 놓고, 아트보다 길면 아래로 이어 감
        List<string> rows = TerminalLayout.Wrap(amounts, _columns - AmountColumn, AmountSeparator);
        for (int i = 0; i < Math.Max(Art.Length, AmountRow + rows.Count); i++)
        {
            string art = i < Art.Length ? Colorize(Art[i], TitleColor) : string.Empty;
            int row = i - AmountRow;
            string amount = row >= 0 && row < rows.Count
                ? $"{TerminalColumns.At(AmountColumn)}{rows[row]}"
                : string.Empty;
            _lines.Add($"{art}{amount}");
        }
    }

    // 목록에 보이는 업그레이드의 비용에 쓰는 재화를 모은다
    private SortedSet<ResourceType> CollectCostTypes()
    {
        SortedSet<ResourceType> types = new();
        foreach (UpgradeBalance upgrade in _state.Balance.Upgrades)
        {
            if (!_rules.IsUpgradeUnlocked(upgrade) || _shop.IsMaxLevel(upgrade))
            {
                continue;
            }

            foreach (ResourceAmount cost in upgrade.Costs)
            {
                types.Add(cost.Type);
            }
        }

        return types;
    }

    // 해금된 업그레이드만 상자 하나에 모아 넣는다(보일 것이 없으면 상자도 넣지 않음)
    private void AddSection(Section section)
    {
        bool hasTitle = false;
        foreach (UpgradeType type in section.Types)
        {
            UpgradeBalance upgrade = _upgrades[type];
            if (!_rules.IsUpgradeUnlocked(upgrade))
            {
                continue;
            }

            // 첫 항목 앞에만 제목을 넣음(위 상자의 아래 테두리를 겸함)
            if (!hasTitle)
            {
                AddBorder(section.Title);
                hasTitle = true;
            }

            AddUpgrade(upgrade);
        }
    }

    // 업그레이드 하나의 번호, 이름, 레벨, 이득, 패널티, 비용을 넣는다
    private void AddUpgrade(UpgradeBalance upgrade)
    {
        // 최대 레벨이면 번호를 붙이지 않고 비용 대신 MAX를 표시
        bool isMaxLevel = _shop.IsMaxLevel(upgrade);
        List<ResourceAmount> costs = _shop.GetCosts(upgrade);
        List<ColoredText> costParts = isMaxLevel
            ? new List<ColoredText> { new(MaxText, GainColor) }
            : _costText.CreateCosts(costs);
        string number = "-";
        if (!isMaxLevel)
        {
            _choices.Add(upgrade);
            number = _choices.Count.ToString();
        }

        // 살 수 없는 항목은 흐리게 표시
        bool isDim = !isMaxLevel && !_state.CanAfford(costs);
        number = Colorize(number, isDim ? DimColor : TitleColor);
        string name = Dim(UpgradeText.GetName(upgrade.Type), isDim);
        string level = Dim($"Lv.{_state.GetUpgradeLevel(upgrade.Type)}", isDim);
        ColoredText gain = new(_text.GetGain(upgrade), isDim ? DimColor : GainColor);
        ColoredText penalty = new(_text.GetPenalty(upgrade), isDim ? DimColor : PenaltyColor);
        if (IsWide)
        {
            AddWide($"{number}{At(NameColumn)}{name}{At(LevelColumn)}{level}", gain, penalty, costParts);
        }
        else
        {
            AddCompact($"{number}{At(CompactDetailColumn)}{name}{At(CompactLevelColumn)}{level}", gain, penalty, costParts);
        }
    }

    // 표의 한 줄로 넣는다(비용이 길면 다음 줄의 비용 칸에서 이어 감)
    private void AddWide(string title, ColoredText gain, ColoredText penalty, List<ColoredText> costs)
    {
        string head = $"{title}{At(GainColumn)}{gain}{At(PenaltyColumn)}{(penalty.Text.Length > 0 ? penalty : "-")}";
        int costColumns = FrameColumns - 1 - CostColumn;
        foreach (string row in TerminalLayout.Wrap(costs, costColumns, CostText.Separator))
        {
            AddFramed($"{head}{At(CostColumn)}{row}");
            head = string.Empty;
        }
    }

    // 좁은 화면에 이름과 비용, 이득과 패널티를 여러 줄로 넣는다
    private void AddCompact(string title, ColoredText gain, ColoredText penalty, List<ColoredText> costs)
    {
        // 폭이 되면 비용을 이름 옆에, 안 되면 다음 줄에 놓음
        int costColumn = CompactDetailColumn;
        string head = title;
        if (_columns >= ArtColumns)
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

    // 가로 테두리를 넣는다(제목이 있으면 왼쪽에 끼워 넣음)
    private void AddBorder(string title)
    {
        // 제목이 있으면 한 칸 띄우고 다음 칸부터 선을 이어 그림
        int columns = Math.Min(_columns, FrameColumns);
        int start = 1;
        string head = "+";
        if (title.Length > 0)
        {
            start = TerminalColumns.Measure($"+- {title}") + 1;
            head = $"+- {Colorize(title, TitleColor)}{At(start)}";
        }

        _lines.Add($"{head}{new string('-', Math.Max(0, columns - 1 - start))}+");
    }

    // 좌우 테두리 사이에 내용을 넣는다
    private void AddFramed(string content)
    {
        _lines.Add($"|{At(NumberColumn)}{content}{At(FrameColumns - 1)}|");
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

    // 상점 표의 상자 하나
    private readonly struct Section
    {
        public string Title { get; }
        public UpgradeType[] Types { get; }

        public Section(string title, params UpgradeType[] types)
        {
            Title = title;
            Types = types;
        }
    }
}
