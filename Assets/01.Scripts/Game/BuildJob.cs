using System;

// 시작한 빌드 하나의 진행 시간을 재고, 끝나면 보상을 주고 중단하면 재료를 돌려주는 클래스
public class BuildJob
{
    private readonly GameState _state;

    // 시작할 때 정해진 비용, 시간, 결과(빌드 중에 상태가 바뀌어도 그대로)
    public BuildPlan Plan { get; }

    // 시작한 뒤 흐른 시간(초)
    public double ElapsedSeconds { get; private set; }

    // 보상까지 받았는지 여부
    public bool IsCompleted { get; private set; }

    // 보관 한계치 안에서 실제로 받은 패키지
    public double GainedPackages { get; private set; }

    // 진행률(0~1)
    public double Progress => Plan.Seconds > 0d ? Math.Min(1d, ElapsedSeconds / Plan.Seconds) : 1d;

    public double RemainingSeconds => Math.Max(0d, Plan.Seconds - ElapsedSeconds);

    private BuildJob(GameState state, BuildPlan plan)
    {
        _state = state;
        Plan = plan;
    }

    // 코드와 재료를 내고 진행 목록에 넣어 빌드를 시작한다(모자라면 아무것도 내지 않고 false)
    public static bool TryStart(GameState state, BuildPlan plan, out BuildJob job)
    {
        job = null;
        if (!state.TrySpend(plan.Costs))
        {
            return false;
        }

        // 지금 있는 버그는 이 빌드에 들어가 목록에서 사라짐
        state.Bugs.Ship(plan.Bugs);
        job = new BuildJob(state, plan);
        state.AddBuild(job);
        return true;
    }

    // 저장한 빌드를 되살린다(재료는 시작할 때 이미 냈음)
    public static BuildJob Restore(GameState state, BuildSaveData data)
    {
        return new BuildJob(state, new BuildPlan(state.Balance, data))
        {
            ElapsedSeconds = data.ElapsedSeconds,
        };
    }

    // 저장할 계획과 흐른 시간을 담아 돌려준다
    public BuildSaveData Capture()
    {
        BuildSaveData data = Plan.Capture();
        data.ElapsedSeconds = ElapsedSeconds;
        return data;
    }

    // 흐른 시간만큼 진행하고, 다 되면 보상을 준다(GameState.Tick에서 부름)
    public void Tick(double deltaTime)
    {
        if (IsCompleted)
        {
            return;
        }

        ElapsedSeconds += deltaTime;
        if (ElapsedSeconds >= Plan.Seconds)
        {
            Complete();
        }
    }

    // 빌드를 중단하고 낸 코드와 재료, 들어갔던 버그를 돌려준다(이미 끝났거나 중단했으면 아무것도 하지 않음)
    public void Cancel()
    {
        if (_state.RemoveBuild(this))
        {
            _state.Refund(Plan.Costs);
            _state.Bugs.Return(Plan.Bugs);
        }
    }

    // 패키지와 노하우를 주고, 평판은 다음 배포 때 받도록 쌓아 둔다
    private void Complete()
    {
        IsCompleted = true;
        GainedPackages = _state.Add(ResourceType.Package, Plan.Packages);
        _state.Add(ResourceType.KnowHow, Plan.KnowHow);
        _state.AddPendingReputation(Plan.Reputation);
        _state.RecordBuild();

        // 넣은 모듈로 기술 부채를 갚은 뒤 빌드 캐시의 부채를 더함
        _state.PayTechnicalDebt(Plan.DebtReduction);
        _state.Add(ResourceType.TechnicalDebt, Plan.DebtIncrease);
    }
}
