using System;
using System.Collections.Generic;

// 개발자 패널에서 게임 상태를 원하는 상황으로 바꾸는 클래스(게임이 쓰는 공개 메서드만 사용)
public class DevActions
{
    // 시간을 건너뛸 때 게임 상태와 빌드를 한 번에 진행하는 시간(초)
    private const double StateStepSeconds = 1d;

    // 원하는 심각도가 나올 때까지 버그를 만들어 보는 최대 횟수
    private const int MaxBugAttempts = 10000;

    private readonly GameState _state;
    private readonly UnlockRules _rules;
    private readonly FormatRules _formatRules;

    public DevActions(GameState state)
    {
        _state = state;
        _rules = new UnlockRules(state);
        _formatRules = new FormatRules(state);
    }

    // 재화를 target으로 맞춘다(최소값과 한계치 사이로 제한, 코드를 늘리면 누적 코드도 늘어남)
    public void SetAmount(ResourceBalance resource, double target)
    {
        double limited = Math.Max(resource.MinimumAfterSpending, Math.Min(target, _state.GetLimit(resource.Type)));
        double change = limited - _state.GetAmount(resource.Type);
        if (change >= 0d)
        {
            _state.Add(resource.Type, change);
        }
        else
        {
            _state.TrySpend(new[] { new ResourceAmount(resource.Type, -change) });
        }
    }

    // 가진 코드는 그대로 두고 누적 코드를 target까지 올린다
    public void RaiseTotalCode(double target)
    {
        if (_state.TotalCode >= target)
        {
            return;
        }

        // 한계치를 넘는 코드는 누적되지 않으므로 비우고 채우기를 반복
        double owned = _state.GetAmount(ResourceType.Code);
        while (_state.TotalCode < target)
        {
            SpendAllCode();
            _state.Add(ResourceType.Code, target - _state.TotalCode);
        }

        // 원래 가진 양으로 되돌림(Refund는 누적 코드를 늘리지 않음)
        SpendAllCode();
        _state.Refund(new[] { new ResourceAmount(ResourceType.Code, owned) });
    }

    // 프로그램의 해금 조건을 채운다(실행 파일은 다음 프레임에 ProgramInstaller가 만듦)
    public void UnlockProgram(string name)
    {
        if (_rules.IsProgramUnlocked(name))
        {
            return;
        }

        switch (name)
        {
            case ProgramNames.Code:
                _state.MarkReadmeRead();
                break;
            case ProgramNames.Stats:
                RaiseTotalCode(1d);
                break;
            case ProgramNames.Build:
                RaiseTotalCode(_state.Balance.BuildUnlockTotalCode);
                break;
            case ProgramNames.Release:
                _state.RecordBuild();
                break;
            case ProgramNames.Learn:
            case ProgramNames.Upgrade:
                _state.RecordRelease();
                break;
            case ProgramNames.Debug:
                Learn(KnowledgeType.QualityAssurance);
                break;
            case ProgramNames.Ai:
                Learn(KnowledgeType.ArtificialIntelligence);
                break;
            case ProgramNames.Format:
                FillFormatFans();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(name), name, "해금 방법이 없는 프로그램입니다.");
        }
    }

    // 선행 지식까지 비용 없이 함께 배운다
    public void Learn(KnowledgeType type)
    {
        if (_state.HasKnowledge(type))
        {
            return;
        }

        foreach (KnowledgeBalance knowledge in _state.Balance.Knowledge)
        {
            if (knowledge.Type != type)
            {
                continue;
            }

            foreach (KnowledgeType prerequisite in knowledge.Prerequisites)
            {
                Learn(prerequisite);
            }
        }

        _state.AddKnowledge(type);
    }

    // 업그레이드 레벨을 비용 없이 올린다(최대 레벨까지)
    public void AddLevels(UpgradeBalance upgrade, int count)
    {
        UpgradeShop shop = new(_state);
        for (int i = 0; i < count && !shop.IsMaxLevel(upgrade); i++)
        {
            _state.AddUpgradeLevel(upgrade.Type);
        }
    }

    // 터미널 지식을 배우고 RAM을 최대로 올려 pane과 Agent의 한도를 늘린다
    public void RaisePaneCapacity()
    {
        Learn(KnowledgeType.Terminal);
        foreach (UpgradeBalance upgrade in _state.Balance.Upgrades)
        {
            if (upgrade.Type == UpgradeType.Ram)
            {
                AddLevels(upgrade, upgrade.MaxLevel);
            }
        }
    }

    // 가진 재화를 쓰지 않고 Agent를 1명 늘린다(최대 수면 false)
    public bool AddAgent()
    {
        if (_state.Agents.Count >= _state.Agents.MaxCount)
        {
            return false;
        }

        // 모자란 비용만 잠시 채우고, 산 뒤에는 원래 가진 몫을 돌려줌
        List<ResourceAmount> refunds = new();
        foreach (ResourceAmount cost in _state.Agents.GetCosts())
        {
            double owned = _state.GetAmount(cost.Type);
            _state.Add(cost.Type, Math.Max(0d, cost.Amount - owned));
            refunds.Add(new ResourceAmount(cost.Type, Math.Min(owned, cost.Amount)));
        }

        bool isBought = _state.Agents.TryBuy();
        if (isBought)
        {
            _state.Refund(refunds);
        }

        return isBought;
    }

    // 다음 포맷에 필요한 만큼 누적 팬을 채운다
    public void FillFormatFans()
    {
        _state.Add(ResourceType.Fans, _formatRules.MissingFans);
    }

    // 실행 중인 프로그램을 정리하고 포맷한다(조건을 채우지 못했으면 아무것도 하지 않고 false)
    public bool TryFormat(IReadOnlyList<TerminalSession> sessions)
    {
        if (!_formatRules.CanFormat)
        {
            return false;
        }

        // format 프로그램 밖에서 포맷하므로 사라질 빌드를 기다리는 화면이 남지 않게 중단(AI pane은 포맷할 때 닫힘)
        foreach (TerminalSession session in sessions)
        {
            if (session.CurrentProgram is not AgentProgram)
            {
                session.InterruptProgram();
                session.ClearOutput();
            }
        }

        return _formatRules.TryFormat(out _);
    }

    // 원하는 심각도의 버그를 하나 만든다(최대 개수면 null)
    public Bug CreateBug(BugSeverity severity)
    {
        for (int i = 0; i < MaxBugAttempts; i++)
        {
            Bug bug = _state.Bugs.Create(false);
            if (bug == null || bug.Severity == severity)
            {
                return bug;
            }

            // 심각도는 무작위로 정해지므로 다른 심각도가 나오면 지우고 다시 만듦
            _state.Bugs.Remove(bug, BugState.Fixed);
        }

        return null;
    }

    // 남아 있는 버그를 모두 고친 것으로 처리한다(보상 없음)
    public void ClearBugs()
    {
        while (_state.Bugs.Items.Count > 0)
        {
            _state.Bugs.Remove(_state.Bugs.Items[0], BugState.Fixed);
        }
    }

    // 게임 상태와 실행 중인 프로그램의 시간을 seconds만큼 한꺼번에 흐르게 한다
    public void SkipTime(double seconds, IReadOnlyList<TerminalSession> sessions)
    {
        // 진행 중인 빌드도 게임 상태와 함께 진행됨
        TickState(seconds);

        // 프로그램은 시간이 흐를 때마다 화면을 다시 그려 에디터가 멈추므로 끝난 뒤 한 번만 진행
        foreach (TerminalSession session in sessions)
        {
            session.Tick((float)seconds);
        }
    }

    // 한계치와 재료 부족이 실제 플레이와 비슷하게 계산되도록 게임 상태를 1초씩 진행한다
    private void TickState(double seconds)
    {
        for (double remaining = seconds; remaining > 0d; remaining -= StateStepSeconds)
        {
            _state.Tick(Math.Min(StateStepSeconds, remaining));
        }
    }

    private void SpendAllCode()
    {
        _state.TrySpend(new[] { new ResourceAmount(ResourceType.Code, _state.GetAmount(ResourceType.Code)) });
    }
}
