using System;
using System.Collections.Generic;

// AI Agent의 구매, 업무 배치, 작업 속도, 유지비를 계산하는 클래스(규칙은 GDD 3.8, 8.8)
public class AgentTeam
{
    // 비용을 남기는 소수 자릿수
    private const int CostDecimals = 2;

    private static readonly int TaskCount = Enum.GetValues(typeof(AgentTask)).Length;

    // 업무에 배치한 Agent 수가 바뀌었을 때 알림(업무 pane을 열고 닫음)
    public event Action<AgentTask> AssignmentChanged;

    private readonly GameState _state;

    // 업무별로 배치한 Agent 수(AgentTask 순서)
    private readonly int[] _assigned = new int[TaskCount];

    // 보유한 Agent 수와 RAM이 정하는 최대 수
    public int Count { get; private set; }
    public int MaxCount => _state.PaneCapacity;

    // 업무에 배치한 Agent 수의 합과 쉬는 Agent 수
    public int AssignedCount { get; private set; }
    public int IdleCount => Count - AssignedCount;

    // 배치된 Agent들이 연산력을 나눠 쓰는 속도 배율
    public double SpeedMultiplier
    {
        get
        {
            double required = Math.Max(1, AssignedCount) * _state.Balance.ComputePowerPerAgent;
            return Math.Min(_state.Balance.MaxAgentSpeed, _state.ComputePower / required);
        }
    }

    // 배치된 Agent가 1초에 쓰는 유지비(돈)
    public double UpkeepPerSecond =>
        AssignedCount * _state.Balance.AgentUpkeep * _state.GetReductionMultiplier(UpgradeType.ModelOptimization);

    // 가진 돈으로 유지비를 1초도 내지 못하는지 여부
    public bool IsShortOfUpkeep => _state.GetAmount(ResourceType.Money) < UpkeepPerSecond;

    public AgentTeam(GameState state)
    {
        _state = state;
    }

    // 다음 Agent의 가격을 구한다(살 때마다 오름)
    public List<ResourceAmount> GetCosts()
    {
        double growth = Math.Pow(_state.Balance.AgentCostGrowth, Count);
        List<ResourceAmount> costs = new();
        foreach (ResourceAmount cost in _state.Balance.AgentCosts)
        {
            double amount = Math.Round(cost.Amount * growth, CostDecimals, MidpointRounding.AwayFromZero);
            costs.Add(new ResourceAmount(cost.Type, amount));
        }

        return costs;
    }

    // 비용을 내고 Agent를 1명 늘린다(최대 수이거나 모자라면 아무것도 내지 않고 false)
    public bool TryBuy()
    {
        if (Count >= MaxCount || !_state.TrySpend(GetCosts()))
        {
            return false;
        }

        Count++;
        _state.MarkCheckpoint();
        return true;
    }

    public int GetAssigned(AgentTask task)
    {
        return _assigned[(int)task];
    }

    // 업무에 배치한 Agent를 count명으로 바꾼다(쉬는 Agent가 모자라면 바꾸지 않고 false)
    public bool TryAssign(AgentTask task, int count)
    {
        int change = count - GetAssigned(task);
        if (count < 0 || change > IdleCount)
        {
            return false;
        }

        if (change != 0)
        {
            _assigned[(int)task] = count;
            AssignedCount += change;
            AssignmentChanged?.Invoke(task);
        }

        return true;
    }

    // Agent를 모두 없앤다(하던 업무는 배치를 뺐을 때처럼 정리됨)
    public void Reset()
    {
        for (int i = 0; i < TaskCount; i++)
        {
            TryAssign((AgentTask)i, 0);
        }

        Count = 0;
    }

    // 저장할 Agent 수와 업무 배치를 담아 돌려준다
    public AgentSaveData Capture()
    {
        AgentSaveData data = new() { Count = Count };
        for (int i = 0; i < TaskCount; i++)
        {
            data.Assigned[(AgentTask)i] = _assigned[i];
        }

        return data;
    }

    // 저장한 Agent 수와 업무 배치로 바꾼다(업무 pane은 게임을 시작하는 쪽에서 엶)
    public void Restore(AgentSaveData data)
    {
        Count = data.Count;
        AssignedCount = 0;
        for (int i = 0; i < TaskCount; i++)
        {
            _assigned[i] = data.Assigned.TryGetValue((AgentTask)i, out int count) ? count : 0;
            AssignedCount += _assigned[i];
        }
    }

    // 업무 속도(그 업무의 Agent 수 × 속도 배율)를 구한다
    public double GetSpeed(AgentTask task)
    {
        return GetAssigned(task) * SpeedMultiplier;
    }

    // 흐른 시간 중 가진 돈으로 유지비를 내고 일할 수 있는 시간을 구한다
    public double GetPaidSeconds(double deltaTime)
    {
        double upkeep = UpkeepPerSecond;
        return upkeep > 0d ? Math.Min(deltaTime, _state.GetAmount(ResourceType.Money) / upkeep) : 0d;
    }
}
