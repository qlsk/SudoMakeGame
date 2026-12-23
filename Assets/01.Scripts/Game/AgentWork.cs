using System;
using System.Collections.Generic;

// 배치된 AI Agent의 빌드, 배포, 디버깅 업무를 진행하는 클래스(코딩은 GameState가 다른 생산과 함께 계산)
public class AgentWork
{
    // 소수 오차로 다 고친 버그가 남지 않게 하는 허용치
    private const double FixTolerance = 1e-9;

    // 빌드를 시작했거나 끝냈거나 중단했을 때 알림
    public event Action<BuildJob> BuildStarted;
    public event Action<BuildJob> BuildCompleted;
    public event Action<BuildJob> BuildCanceled;

    // 배포했을 때 알림(배포할 때가 되어도 패키지가 없었으면 알리지 않음)
    public event Action<ReleaseResult> Released;

    // 버그를 고쳤을 때 알림(테스트 케이스로 할루시네이션을 막았으면 true)
    public event Action<Bug, bool> BugFixed;

    // 할루시네이션으로 고치지 못하고 새 버그를 만들었을 때 알림(버그가 최대 개수면 새 버그는 null)
    public event Action<Bug, Bug> BugHallucinated;

    private readonly GameState _state;
    private readonly UnlockRules _rules;
    private readonly BugFixer _fixer;
    private readonly Random _random;

    // 고친 버그의 보상을 받을 때 재사용하는 목록
    private readonly List<ResourceAmount> _rewards = new();

    // 마지막으로 배포한 뒤 일한 시간(업무 속도를 곱한 값)
    private double _releaseProgress;

    // 빌드할 수 있는 규모가 없던 때의 코드(바뀌기 전에는 다시 계산하지 않음)
    private double _shortCode = -1d;

    // 저장할 배포 진행량
    public double ReleaseProgress => _releaseProgress;

    // 진행 중인 AI 빌드(없으면 null)
    public BuildJob CurrentBuild { get; private set; }

    // 고치는 중인 버그(가장 오래된 버그, 없으면 null)
    public Bug CurrentBug => _state.Bugs.Items.Count > 0 ? _state.Bugs.Items[0] : null;

    // 지금 속도로 다음 배포까지 남은 시간(초)
    public double SecondsToRelease =>
        (_state.Balance.AgentReleaseSeconds - _releaseProgress) / _state.Agents.GetSpeed(AgentTask.Release);

    // 지금 속도로 빌드가 끝날 때까지 남은 시간(초)
    public double SecondsToBuild => CurrentBuild.RemainingSeconds / _state.Agents.GetSpeed(AgentTask.Build);

    public AgentWork(GameState state, Random random)
    {
        _state = state;
        _rules = new UnlockRules(state);
        _fixer = new BugFixer(state);
        _random = random;
        _state.Agents.AssignmentChanged += OnAssignmentChanged;
    }

    // 유지비를 낸 시간만큼 업무를 진행한다(빌드 시간은 GameState가 다른 빌드와 함께 흐르게 함)
    public void Tick(double workSeconds)
    {
        FinishBuild();
        if (workSeconds <= 0d)
        {
            return;
        }

        StartBuild();
        TickRelease(workSeconds * _state.Agents.GetSpeed(AgentTask.Release));
        TickDebugging(workSeconds * _state.Agents.GetSpeed(AgentTask.Debugging) * _state.Balance.AgentFixPerSecond);
    }

    // 저장한 배포 진행량과 진행 중이던 AI 빌드(없으면 null)를 이어받는다
    public void Restore(double releaseProgress, BuildJob currentBuild)
    {
        _releaseProgress = releaseProgress;
        _shortCode = -1d;
        CurrentBuild = currentBuild;
    }

    // 업무에서 Agent를 모두 빼면 하던 일을 정리한다
    private void OnAssignmentChanged(AgentTask task)
    {
        if (_state.Agents.GetAssigned(task) > 0)
        {
            return;
        }

        if (task == AgentTask.Release)
        {
            _releaseProgress = 0d;
        }
        else if (task == AgentTask.Build && CurrentBuild != null)
        {
            // 직접 빌드를 중단했을 때처럼 코드와 버그를 돌려받음
            BuildJob job = CurrentBuild;
            CurrentBuild = null;
            job.Cancel();
            BuildCanceled?.Invoke(job);
        }
    }

    private void FinishBuild()
    {
        if (CurrentBuild != null && CurrentBuild.IsCompleted)
        {
            BuildJob job = CurrentBuild;
            CurrentBuild = null;
            BuildCompleted?.Invoke(job);
        }
    }

    // 쉬고 있으면 지금 빌드할 수 있는 가장 큰 규모를 재료 없이 시작한다
    private void StartBuild()
    {
        double code = _state.GetAmount(ResourceType.Code);
        if (CurrentBuild != null || _state.Agents.GetAssigned(AgentTask.Build) == 0 || code == _shortCode)
        {
            return;
        }

        IReadOnlyList<GameScaleBalance> scales = _state.Balance.Scales;
        for (int i = scales.Count - 1; i >= 0; i--)
        {
            if (!_rules.IsScaleUnlocked(scales[i]))
            {
                continue;
            }

            BuildPlan plan = new(_state, scales[i], default, true);
            if (_state.CanAfford(plan.Costs))
            {
                StartBuild(scales[i], plan);
                return;
            }
        }

        _shortCode = code;
    }

    // 할루시네이션이 나는지 정하고 빌드를 시작한다
    private void StartBuild(GameScaleBalance scale, BuildPlan plan)
    {
        if (RollHallucination())
        {
            plan = new BuildPlan(_state, scale, default, true, true);
        }

        if (BuildJob.TryStart(_state, plan, out BuildJob job))
        {
            _shortCode = -1d;
            CurrentBuild = job;
            BuildStarted?.Invoke(job);
        }
    }

    // 배포 간격이 찰 때마다 가진 패키지를 모두 배포한다
    private void TickRelease(double amount)
    {
        _releaseProgress += amount;
        while (_releaseProgress >= _state.Balance.AgentReleaseSeconds)
        {
            _releaseProgress -= _state.Balance.AgentReleaseSeconds;
            if (ReleaseResult.TryRelease(_state, out ReleaseResult result))
            {
                Released?.Invoke(result);
            }
        }
    }

    // 오래된 버그부터 amount만큼 고친다
    private void TickDebugging(double amount)
    {
        while (amount > 0d && CurrentBug != null)
        {
            // 버그 하나를 고치고 남은 양은 다음 버그에 씀
            Bug bug = CurrentBug;
            double fixedAmount = Math.Min(amount, Math.Max(0d, bug.Balance.FixAmount - bug.FixProgress));
            bug.FixProgress += fixedAmount;
            amount -= fixedAmount;
            if (bug.FixProgress >= bug.Balance.FixAmount - FixTolerance)
            {
                FinishFix(bug);
            }
        }
    }

    // 다 고친 버그를 없애거나, 할루시네이션이 나면 처음부터 다시 고치게 하고 새 버그를 만든다
    private void FinishFix(Bug bug)
    {
        bool isHallucinated = RollHallucination();
        ResourceAmount[] blockCost =
        {
            new(ResourceType.TestCase, _state.Balance.TestCasesPerHallucination),
        };

        if (isHallucinated && !_state.TrySpend(blockCost))
        {
            bug.FixProgress = 0d;
            Bug created = _state.Bugs.Create(false);
            BugHallucinated?.Invoke(bug, created);
            return;
        }

        _fixer.Complete(bug, true, _rewards);
        BugFixed?.Invoke(bug, isHallucinated);
    }

    private bool RollHallucination()
    {
        return _random.NextDouble() < _state.HallucinationChance;
    }
}
