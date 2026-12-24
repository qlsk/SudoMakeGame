using System;
using System.Collections.Generic;

// 남아 있는 버그 목록을 보관하고 버그를 만들고 없애는 클래스
public class BugTracker
{
    private readonly BalanceData _balance;
    private readonly Random _random;

    // 남아 있는 버그(ID 순서)
    private readonly List<Bug> _items = new();

    // 다음에 생길 버그의 ID
    private int _nextId = 1;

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
            Create();
        }
    }

    // 버그를 하나 만든다(최대 개수면 만들지 않고 null)
    public Bug Create()
    {
        if (_items.Count >= _balance.MaxBugs)
        {
            return null;
        }

        Bug bug = BugCatalog.Create(_nextId, PickSeverity(), _balance.HiddenBugFileChance, _random);
        _nextId++;
        _items.Add(bug);
        return bug;
    }

    // 남아 있는 버그를 ID로 찾는다(없으면 null)
    public Bug Find(int id)
    {
        return _items.Find(bug => bug.Id == id);
    }

    // 고친 버그를 목록에서 뺀다
    public void Remove(Bug bug)
    {
        if (_items.Remove(bug))
        {
            bug.State = BugState.Fixed;
        }
    }

    // 저장할 버그 목록을 담아 돌려준다
    public BugListSaveData Capture()
    {
        return new BugListSaveData
        {
            Items = _items.ConvertAll(bug => bug.Capture()),
            NextId = _nextId,
        };
    }

    // 저장한 버그 목록으로 바꾼다
    public void Restore(BugListSaveData data)
    {
        _items.Clear();
        _items.AddRange(data.Items.ConvertAll(bug => Bug.Restore(_balance, bug)));
        _nextId = data.NextId;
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
