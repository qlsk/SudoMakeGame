using System;
using System.Collections.Generic;
using System.Globalization;

// 현재 게임 상태로 stats 화면의 줄을 만드는 클래스
public class StatsScreen
{
    // 테두리를 포함한 표의 폭(좌우로 나눈 pane에 들어가는 크기)
    private const int FrameColumns = 70;

    // 표에서 이름, 막대, 값, 오른쪽 정보가 시작하는 칸
    private const int NameColumn = 2;
    private const int BarColumn = 13;
    private const int ValueColumn = 33;
    private const int InfoColumn = 55;

    // 맨 위 줄에서 누적 팬이 시작하는 칸
    private const int TotalFansColumn = 42;

    // 표가 들어가지 않는 좁은 pane에서 값과 오른쪽 정보가 시작하는 칸
    private const int CompactValueColumn = 11;
    private const int CompactInfoColumn = 22;

    private const int BarLength = 16;

    // 초당 이 값보다 적게 바뀌면 시간당으로 표시
    private const double MinRatePerSecond = 0.1;
    private const double SecondsPerHour = 3600d;

    // 시간당 이 값보다 적게 바뀌면 변화가 없는 것으로 보고 비움(0.0으로 보이는 크기)
    private const double MinRatePerHour = 0.05;

    // 소수 오차로 0.3이 0.2로 내려가 보이지 않게 하는 허용치
    private const double DisplayTolerance = 1e-6;

    private const string GoodColor = "#3FB950";
    private const string BadColor = "#F85149";
    private const string LimitText = "MAX";

    // 재화 상자에 보일 항목(표시 순서)
    private static readonly Row[] ResourceRows =
    {
        new(ResourceType.Code, "코드", 0),
        new(ResourceType.Package, "패키지", 0),
        new(ResourceType.Idea, "아이디어", 1),
        new(ResourceType.Asset, "에셋", 1),
        new(ResourceType.Module, "모듈", 1),
        new(ResourceType.PlayData, "데이터", 1),
        new(ResourceType.Reputation, "평판", 1),
        new(ResourceType.KnowHow, "노하우", 1),
        new(ResourceType.Wishlist, "위시리스트", 0),
        new(ResourceType.TestCase, "테스트", 0),
        new(ResourceType.Research, "연구", 1),
        new(ResourceType.Engine, "엔진", 1),
        new(ResourceType.Money, "돈", 0),
        new(ResourceType.Fans, "팬", 0),
        new(ResourceType.TechnicalDebt, "기술 부채", 1),
        new(ResourceType.PermissionFragment, "권한 조각", 0),
    };

    // 능력치 상자에 보일 항목
    private static readonly Row[] AbilityRows =
    {
        new(ResourceType.CodingPower, "코딩력", 2),
        new(ResourceType.PlanningPower, "기획력", 1),
        new(ResourceType.MarketingPower, "홍보력", 1),
    };

    private readonly GameState _state;
    private readonly UnlockRules _rules;

    // 지금 만들고 있는 화면과 좁은 화면인지 여부
    private List<string> _lines;
    private bool _isCompact;

    public StatsScreen(GameState state)
    {
        _state = state;
        _rules = new UnlockRules(state);
    }

    // 화면 폭에 맞는 줄을 만들어 목록에 담는다
    public void Build(int columns, List<string> lines)
    {
        _lines = lines;
        _isCompact = columns < FrameColumns;
        _lines.Clear();

        AddSummary();
        AddRows("재화", ResourceRows);
        AddRows("능력치", AbilityRows);
        AddEquipment();
    }

    // 부팅 횟수와 누적 값을 넣는다
    private void AddSummary()
    {
        string boot = $"부팅 #{_state.RebootCount + 1}";
        string code = $"누적 코드 {FormatNumber(_state.TotalCode, 0)}";
        string fans = _rules.IsResourceUnlocked(ResourceType.Fans)
            ? $"누적 팬 {FormatNumber(_state.GetAmount(ResourceType.Fans), 0)}"
            : string.Empty;

        // 좁으면 항목마다 한 줄씩, 넓으면 한 줄에 모두 표시
        if (_isCompact)
        {
            _lines.Add(boot);
            _lines.Add(code);
            if (fans.Length > 0)
            {
                _lines.Add(fans);
            }

            return;
        }

        AddBorder("stats");
        AddFramed($"{boot}{TerminalColumns.At(BarColumn)}{code}{TerminalColumns.At(TotalFansColumn)}{fans}");
        AddBorder(string.Empty);
    }

    // 해금된 재화만 상자 하나에 모아 넣는다(보일 것이 없으면 상자도 넣지 않음)
    private void AddRows(string title, Row[] rows)
    {
        bool hasTitle = false;
        foreach (Row row in rows)
        {
            if (!_rules.IsResourceUnlocked(row.Type))
            {
                continue;
            }

            // 첫 항목 앞에만 제목을 넣음
            if (!hasTitle)
            {
                AddTitle(title);
                hasTitle = true;
            }

            double limit = _state.GetLimit(row.Type);
            AddValue(row.Label, _state.GetAmount(row.Type), limit, row.Decimals, BuildInfo(row.Type));
        }

        if (hasTitle)
        {
            AddEnd();
        }
    }

    // 장비와 버프를 상자 하나에 모아 넣는다
    private void AddEquipment()
    {
        bool hasCpu = _state.HasKnowledge(KnowledgeType.ComputerArchitecture);
        bool hasRam = _state.HasKnowledge(KnowledgeType.Terminal);
        bool hasGpu = _state.HasKnowledge(KnowledgeType.OperatingSystem);
        bool hasAi = _state.HasKnowledge(KnowledgeType.ArtificialIntelligence);
        bool hasCaffeine = _rules.IsResourceUnlocked(ResourceType.Caffeine);
        bool hasFlow = _state.HasKnowledge(KnowledgeType.DeepWork);
        if (!hasCpu && !hasRam && !hasGpu && !hasAi && !hasCaffeine && !hasFlow)
        {
            return;
        }

        AddTitle("장비");
        if (hasCpu)
        {
            double reduction = Math.Round((1d - _state.CpuBuildTimeMultiplier) * 100d);
            AddDevice("CPU", FormatLevel(UpgradeType.Cpu), $"빌드 시간 -{reduction}%");
        }

        if (hasRam)
        {
            AddDevice("RAM", FormatLevel(UpgradeType.Ram), $"pane {_state.PaneCapacity}개");
        }

        if (hasGpu)
        {
            AddDevice("GPU", FormatLevel(UpgradeType.Gpu), $"연산력 {FormatNumber(_state.ComputePower, 0)}");
        }

        if (hasAi)
        {
            AddDevice("AI", string.Empty, $"Agent {_state.AgentCount}개");
        }

        if (hasCaffeine)
        {
            double caffeine = _state.GetAmount(ResourceType.Caffeine);
            double limit = _state.GetLimit(ResourceType.Caffeine);
            AddValue("카페인", caffeine, limit, 0, FormatBuff(_state.CaffeineMultiplier));
        }

        if (hasFlow)
        {
            AddValue("몰입", _state.Flow, _state.Balance.MaxFlow, 0, FormatBuff(_state.FlowMultiplier));
        }

        AddEnd();
    }

    // 이름, 막대, 값, 오른쪽 정보가 있는 줄을 넣는다(한계치가 없으면 막대도 없음)
    private void AddValue(string label, double amount, double limit, int decimals, string info)
    {
        string value = FormatNumber(amount, decimals);
        if (_isCompact)
        {
            AddCompact(label, value, info);
            return;
        }

        string bar = string.Empty;
        if (!double.IsPositiveInfinity(limit))
        {
            bar = BuildBar(amount / limit);
            value = $"{value} / {FormatNumber(limit, decimals > 1 ? decimals : 0)}";
        }

        AddFramed(
            $"{label}{TerminalColumns.At(BarColumn)}{bar}"
            + $"{TerminalColumns.At(ValueColumn)}{value}{TerminalColumns.At(InfoColumn)}{info}");
    }

    // 이름, 레벨, 효과가 있는 줄을 넣는다(좁으면 레벨은 생략)
    private void AddDevice(string label, string level, string effect)
    {
        if (_isCompact)
        {
            _lines.Add($"{label}{TerminalColumns.At(CompactValueColumn)}{effect}");
            return;
        }

        AddFramed($"{label}{TerminalColumns.At(BarColumn)}{level}{TerminalColumns.At(ValueColumn)}{effect}");
    }

    // 좁은 화면의 한 줄을 넣는다
    private void AddCompact(string label, string value, string info)
    {
        _lines.Add(
            $"{label}{TerminalColumns.At(CompactValueColumn)}{value}{TerminalColumns.At(CompactInfoColumn)}{info}");
    }

    // 상자의 제목 줄을 넣는다
    private void AddTitle(string title)
    {
        if (_isCompact)
        {
            _lines.Add($"- {title} -");
            return;
        }

        AddBorder(title);
    }

    // 상자의 아래 테두리를 넣는다(좁은 화면에는 테두리가 없음)
    private void AddEnd()
    {
        if (!_isCompact)
        {
            AddBorder(string.Empty);
        }
    }

    // 가로 테두리를 넣는다(제목이 있으면 왼쪽에 끼워 넣음)
    private void AddBorder(string title)
    {
        // 제목이 있으면 한 칸 띄우고 다음 칸부터 선을 이어 그림
        int start = 1;
        string head = "+";
        if (title.Length > 0)
        {
            head = $"+- {title}";
            start = TerminalColumns.Measure(head) + 1;
            head += TerminalColumns.At(start);
        }

        _lines.Add($"{head}{new string('-', FrameColumns - 1 - start)}+");
    }

    // 좌우 테두리 사이에 내용을 넣는다
    private void AddFramed(string content)
    {
        _lines.Add($"|{TerminalColumns.At(NameColumn)}{content}{TerminalColumns.At(FrameColumns - 1)}|");
    }

    // 값의 오른쪽에 보일 정보를 만든다(보너스가 있는 재화는 보너스, 나머지는 증감량)
    private string BuildInfo(ResourceType type)
    {
        double amount = _state.GetAmount(type);
        switch (type)
        {
            case ResourceType.Reputation:
                return $"팬 획득 +{FormatNumber(amount / _state.Balance.ReputationPerBonus * 100d, 0)}%";
            case ResourceType.Engine:
                return $"생산 개수 +{FormatNumber(amount * _state.Balance.PackageBonusPerEngine * 100d, 0)}%";
        }

        // 기술 부채는 쌓일수록 나쁘므로 색을 반대로 씀
        bool isBad = type == ResourceType.TechnicalDebt;
        if (amount >= _state.GetLimit(type))
        {
            return Colorize(LimitText, !isBad);
        }

        double rate = _state.GetRate(type);
        bool isVisible = Math.Abs(rate) * SecondsPerHour >= MinRatePerHour;
        return isVisible ? Colorize(FormatRate(rate), rate > 0d != isBad) : string.Empty;
    }

    private string FormatLevel(UpgradeType type)
    {
        return $"Lv.{_state.GetUpgradeLevel(type)}";
    }

    // 버프 배율을 만든다(버프가 없으면 비움)
    private static string FormatBuff(double multiplier)
    {
        return multiplier > 1d
            ? string.Format(CultureInfo.InvariantCulture, "코딩 ×{0:0.##}", multiplier)
            : string.Empty;
    }

    // 증감량을 만든다(너무 작으면 시간당으로 바꿈)
    private static string FormatRate(double rate)
    {
        return Math.Abs(rate) >= MinRatePerSecond - DisplayTolerance
            ? string.Format(CultureInfo.InvariantCulture, "{0:+#,0.0;-#,0.0}/초", rate)
            : string.Format(CultureInfo.InvariantCulture, "{0:+#,0.0;-#,0.0}/시간", rate * SecondsPerHour);
    }

    // 가진 것보다 많아 보이지 않도록 소수점 아래를 버리고 천 단위로 끊어 표시한다
    private static string FormatNumber(double value, int decimals)
    {
        double scale = Math.Pow(10d, decimals);
        double floored = Math.Floor(value * scale + DisplayTolerance) / scale;
        return floored.ToString($"N{decimals}", CultureInfo.InvariantCulture);
    }

    // 찬 비율만큼 #으로 채운 막대를 만든다
    private static string BuildBar(double ratio)
    {
        int filled = (int)(Math.Min(1d, ratio) * BarLength + DisplayTolerance);
        return $"[{new string('#', filled)}{new string('-', BarLength - filled)}]";
    }

    private static string Colorize(string text, bool isGood)
    {
        return $"<color={(isGood ? GoodColor : BadColor)}>{text}</color>";
    }

    // 표에 보일 재화 하나의 이름과 소수 자릿수
    private readonly struct Row
    {
        public ResourceType Type { get; }
        public string Label { get; }
        public int Decimals { get; }

        public Row(ResourceType type, string label, int decimals)
        {
            Type = type;
            Label = label;
            Decimals = decimals;
        }
    }
}
