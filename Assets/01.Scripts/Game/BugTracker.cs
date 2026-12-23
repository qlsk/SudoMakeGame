using System;
using System.Collections.Generic;

// 남아 있는 버그 목록을 보관하고 버그를 만들고 없애는 클래스
public class BugTracker
{
    private readonly BalanceData _balance;
    private readonly Random _random;

    // 남아 있는 버그(ID 순서)
    private readonly List<Bug> _items = new();

    // 다음 배포의 팬을 줄일 wontfix 버그
    private readonly List<Bug> _wontfixes = new();

    // 다음에 생길 버그의 ID
    private int _nextId = 1;

    // 1이 될 때마다 버그가 하나 생기거나 고쳐지는 진행량
    private double _contributedProgress;
    private double _autoFixProgress;

    public IReadOnlyList<Bug> Items => _items;

    public BugTracker(BalanceData balance, Random random)
    {
        _balance = balance;
        _random = random;
    }

    // 키 1번을 쳤을 때 확률적으로 버그를 만든다
    public void RollTyping()
    {
        if (_random.NextDouble() < _balance.BugChancePerKey)
        {
            Create(false);
        }
    }

    // 버그를 하나 만든다(최대 개수면 만들지 않고 null)
    public Bug Create(bool isContributed)
    {
        if (_items.Count >= _balance.MaxBugs)
        {
            return null;
        }

        Bug bug = BugCatalog.Create(_nextId, PickSeverity(), isContributed, _balance.HiddenBugFileChance, _random);
        _nextId++;
        _items.Add(bug);
        return bug;
    }

    // 오픈 소스 기여자가 만드는 버그를 amount개만큼 진행한다
    public void AddContributed(double amount)
    {
        _contributedProgress += amount;
        while (_contributedProgress >= 1d)
        {
            _contributedProgress -= 1d;
            Create(true);
        }
    }

    // 경미 버그를 오래된 것부터 amount개만큼 고친다
    public void FixMinor(double amount)
    {
        _autoFixProgress += amount;
        Bug bug = FindOldest(BugSeverity.Minor);
        while (bug != null && _autoFixProgress >= 1d)
        {
            _autoFixProgress -= 1d;
            Remove(bug, BugState.Fixed);
            bug = FindOldest(BugSeverity.Minor);
        }

        // 고칠 버그가 없는 동안의 진행량은 모아 두지 않음
        if (bug == null)
        {
            _autoFixProgress = 0d;
        }
    }

    // 남아 있는 버그를 ID로 찾는다(없으면 null)
    public Bug Find(int id)
    {
        return _items.Find(bug => bug.Id == id);
    }

    // 버그를 목록에서 빼고 어떻게 되었는지 기록한다
    public void Remove(Bug bug, BugState state)
    {
        if (_items.Remove(bug))
        {
            bug.State = state;
            if (state == BugState.Wontfix)
            {
                _wontfixes.Add(bug);
            }
        }
    }

    // 쌓인 wontfix만큼 다음 배포의 팬에 곱할 배율을 구한다(penaltyMultiplier는 감소율을 완화하는 배율)
    public double GetWontfixFanMultiplier(double penaltyMultiplier)
    {
        double multiplier = 1d;
        foreach (Bug bug in _wontfixes)
        {
            multiplier *= 1d - bug.Balance.WontfixFanPenalty * penaltyMultiplier;
        }

        return multiplier;
    }

    // 배포에 반영한 wontfix를 지운다
    public void ClearWontfixes()
    {
        _wontfixes.Clear();
    }

    // 버그와 wontfix, 쌓이던 진행량을 모두 지운다
    public void Clear()
    {
        _items.Clear();
        _wontfixes.Clear();
        _contributedProgress = 0d;
        _autoFixProgress = 0d;
    }

    // 저장할 버그 목록과 진행량을 담아 돌려준다
    public BugListSaveData Capture()
    {
        return new BugListSaveData
        {
            Items = _items.ConvertAll(bug => bug.Capture()),
            Wontfixes = _wontfixes.ConvertAll(bug => bug.Capture()),
            NextId = _nextId,
            ContributedProgress = _contributedProgress,
            AutoFixProgress = _autoFixProgress,
        };
    }

    // 저장한 버그 목록과 진행량으로 바꾼다
    public void Restore(BugListSaveData data)
    {
        Clear();
        _items.AddRange(data.Items.ConvertAll(bug => Bug.Restore(_balance, bug, BugState.Open)));
        _wontfixes.AddRange(data.Wontfixes.ConvertAll(bug => Bug.Restore(_balance, bug, BugState.Wontfix)));
        _nextId = data.NextId;
        _contributedProgress = data.ContributedProgress;
        _autoFixProgress = data.AutoFixProgress;
    }

    // 빌드에 들어간 버그를 목록에서 뺀다
    public void Ship(IReadOnlyList<Bug> bugs)
    {
        foreach (Bug bug in bugs)
        {
            Remove(bug, BugState.Shipped);
        }
    }

    // 중단한 빌드에 들어갔던 버그를 목록으로 되돌린다(최대 개수를 넘어도 모두 돌아옴)
    public void Return(IReadOnlyList<Bug> bugs)
    {
        foreach (Bug bug in bugs)
        {
            bug.State = BugState.Open;
            _items.Add(bug);
        }

        // 빌드하는 동안 생긴 버그와 섞이므로 ID 순서로 정리
        _items.Sort((left, right) => left.Id.CompareTo(right.Id));
    }

    private Bug FindOldest(BugSeverity severity)
    {
        // 매 프레임 실행되므로 람다 대신 for로 찾음
        for (int i = 0; i < _items.Count; i++)
        {
            if (_items[i].Severity == severity)
            {
                return _items[i];
            }
        }

        return null;
    }

    // 밸런스의 비율대로 심각도를 고른다
    private BugSeverityBalance PickSeverity()
    {
        IReadOnlyList<BugSeverityBalance> severities = _balance.BugSeverities;
        double roll = _random.NextDouble();
        foreach (BugSeverityBalance severity in severities)
        {
            roll -= severity.Ratio;
            if (roll < 0d)
            {
                return severity;
            }
        }

        // 소수 오차로 비율의 합을 넘으면 첫 심각도
        return severities[0];
    }
}
