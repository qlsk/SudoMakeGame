using System;
using System.Collections.Generic;
using System.Globalization;

// 현재 게임 상태로 stats 화면의 줄을 만드는 클래스
public class StatsScreen
{
    // 테두리를 포함한 표의 폭(좌우로 나눈 pane에 들어가는 크기)
    private const int FrameColumns = 70;

    // 값과 오른쪽 정보가 시작하는 칸
    private const int ValueColumn = 15;
    private const int InfoColumn = 44;

    // 기록 상자에서 빌드와 배포 횟수가 시작하는 칸
    private const int BuildCountColumn = 28;
    private const int ReleaseCountColumn = 48;

    // 장비 상자에서 한 장비가 차지하는 칸
    private const int DeviceColumns = 34;

    // 표가 들어가지 않는 좁은 pane에서 값과 오른쪽 정보가 시작하는 칸
    private const int CompactValueColumn = 11;
    private const int CompactInfoColumn = 20;

    private const int BarLength = 16;
    private const string GoodColor = "#3FB950";

    // 맨 위에 그리는 stats 글자와 대표 색
    private const string TitleColor = "#39C5CF";
    private static readonly string[] Art =
    {
        "    _        _",
        " __| |_ __ _| |_ ___",
        "(_-<  _/ _` |  _(_-<",
        "/__/\\__\\__,_|\\__/__/",
    };

    private readonly ScreenFrame _frame = new(ProgramNames.Stats, Art, TitleColor, FrameColumns, FrameColumns);
    private readonly GameState _state;
    private readonly UnlockRules _rules;

    // 얻은 재화가 올라가며 보이게 하는 숫자
    private readonly Dictionary<ResourceType, RollingNumber> _amounts = new();

    public StatsScreen(GameState state)
    {
        _state = state;
        _rules = new UnlockRules(state);
        foreach (ResourceBalance resource in state.Balance.Resources)
        {
            _amounts[resource.Type] = new RollingNumber(state.GetAmount(resource.Type));
        }
    }

    // 재화의 숫자를 흐른 시간만큼 올리고, 올라가는 중이거나 방금 다 올라간 숫자가 있는지 돌려준다
    public bool TickAmounts(float deltaTime)
    {
        bool isRolling = false;
        foreach (KeyValuePair<ResourceType, RollingNumber> amount in _amounts)
        {
            amount.Value.SetTarget(_state.GetAmount(amount.Key));
            isRolling |= amount.Value.IsRolling;
            amount.Value.Tick(deltaTime);
        }

        return isRolling;
    }

    // 화면 폭에 맞는 줄을 만들어 목록에 담는다
    public void Build(int columns, int rows, List<string> lines)
    {
        _frame.Begin(lines, columns, rows);
        AddRecords();
        AddResources();
        AddTyping();
        AddEquipment();

        // 마지막 상자를 닫고 맨 위에 이름을 넣음
        _frame.AddBorder();
        _frame.InsertFittingHeader();
    }

    // 지금까지 친 키와 빌드, 배포 횟수를 넣는다(좁으면 항목마다 한 줄씩)
    private void AddRecords()
    {
        string keystrokes = $"총 타이핑 {TerminalFormat.Number(_state.TotalKeystrokes)}";
        string builds = $"빌드 {TerminalFormat.Number(_state.BuildCount)}회";
        string releases = $"배포 {TerminalFormat.Number(_state.ReleaseCount)}회";

        _frame.AddBorder("기록");
        if (_frame.IsCompact)
        {
            _frame.AddFramed(keystrokes);
            _frame.AddFramed($"{builds}{At(CompactInfoColumn)}{releases}");
            return;
        }

        _frame.AddFramed($"{keystrokes}{At(BuildCountColumn)}{builds}{At(ReleaseCountColumn)}{releases}");
    }

    // 해금된 재화의 양을 넣는다
    private void AddResources()
    {
        _frame.AddBorder("재화");
        foreach (ResourceBalance resource in _state.Balance.Resources)
        {
            if (_rules.IsResourceUnlocked(resource.Type))
            {
                AddValue(
                    resource.DisplayName,
                    TerminalFormat.Number(_amounts[resource.Type].Value),
                    GetResourceInfo(resource.Type));
            }
        }
    }

    // 키당 코드와 타이핑을 돕는 스킬의 수치를 넣는다
    private void AddTyping()
    {
        // 버그는 QA를 배운 뒤에만 보임
        string bugs = _state.HasSkill(SkillType.QualityAssurance) ? $"버그 {_state.Bugs.Items.Count}개" : string.Empty;
        _frame.AddBorder("타이핑");
        AddValue("키당 코드", TerminalFormat.Compact(_state.CodePerKey), bugs);
        if (_state.HasSkill(SkillType.Intuition))
        {
            AddValue(
                "크리티컬",
                Format("{0:0.#}%", _state.CodeCriticalChance * 100d),
                Format("데미지 ×{0:0.00}", _state.CodeCriticalDamage));
        }

        if (_state.HasSkill(SkillType.ArtificialIntelligence))
        {
            AddValue("자동 타수", Format("{0:0.0}타/초", _state.AutoKeysPerSecond), string.Empty);
        }

        if (_state.HasSkill(SkillType.AutoDebugging))
        {
            AddValue("자동 수정", Format("{0:0.0}타/초", _state.AutoFixKeysPerSecond), string.Empty);
        }

        AddFlow();
    }

    // 몰입을 막대와 배율로 넣는다(좁으면 막대는 생략)
    private void AddFlow()
    {
        string multiplier = Format("코드 ×{0:0.00}", _state.FlowMultiplier);
        string flow = TerminalFormat.Number(_state.Flow);
        if (_frame.IsCompact)
        {
            AddValue("몰입", flow, multiplier);
            return;
        }

        string bar = _frame.BuildBar(_state.Flow / _state.Balance.MaxFlow, BarLength);
        AddValue("몰입", $"{bar} {flow} / {TerminalFormat.Number(_state.Balance.MaxFlow)}", multiplier);
    }

    // 산 장비를 상자 하나에 모아 넣는다(없으면 상자도 넣지 않음)
    private void AddEquipment()
    {
        List<string> devices = new();
        if (_state.HasSkill(SkillType.Cpu))
        {
            string reduction = Format("빌드 시간 -{0:0}%", (1d - _state.BuildTimeMultiplier) * 100d);
            devices.Add(FormatDevice("CPU", SkillType.Cpu, reduction));
        }

        if (_state.HasSkill(SkillType.Tmux))
        {
            devices.Add(FormatDevice("tmux", SkillType.Tmux, $"pane {_state.PaneCapacity}개"));
        }

        if (devices.Count == 0)
        {
            return;
        }

        // 좁으면 장비마다 한 줄씩, 넓으면 나란히 놓음
        _frame.AddBorder("장비");
        if (_frame.IsCompact)
        {
            devices.ForEach(_frame.AddFramed);
            return;
        }

        string row = string.Empty;
        for (int i = 0; i < devices.Count; i++)
        {
            row += i == 0 ? devices[i] : $"{At(i * DeviceColumns + 2)}{devices[i]}";
        }

        _frame.AddFramed(row);
    }

    // 재화 옆에 보일 정보를 만든다(코드는 자동으로 얻는 초당 코드, 팬은 판매액 배율)
    private string GetResourceInfo(ResourceType type)
    {
        return type switch
        {
            ResourceType.Code when _state.CodePerSecond > 0d =>
                ScreenFrame.Colorize($"{TerminalFormat.Compact(_state.CodePerSecond, "+0.##")}/초", GoodColor),
            ResourceType.Fans => $"판매액 ×{FormatMultiplier(_state.FanRevenueMultiplier)}",
            _ => string.Empty,
        };
    }

    // 이름, 값, 오른쪽 정보가 있는 줄을 넣는다
    private void AddValue(string label, string value, string info)
    {
        int valueColumn = _frame.IsCompact ? CompactValueColumn : ValueColumn;
        int infoColumn = _frame.IsCompact ? CompactInfoColumn : InfoColumn;
        _frame.AddFramed($"{label}{At(valueColumn)}{value}{At(infoColumn)}{info}");
    }

    // 장비의 이름, 레벨, 효과를 이어 붙인다
    private string FormatDevice(string name, SkillType type, string effect)
    {
        return $"{name} Lv.{_state.GetSkillLevel(type)}  {effect}";
    }

    // 배율을 소수 둘째 자리까지 버려서 표시한다
    private static string FormatMultiplier(double multiplier)
    {
        return TerminalFormat.Number(multiplier, 2);
    }

    private static string Format(string format, double value)
    {
        return string.Format(CultureInfo.InvariantCulture, format, value);
    }

    private static string At(int column)
    {
        return TerminalColumns.At(column);
    }
}
