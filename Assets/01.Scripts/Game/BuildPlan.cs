using System;
using System.Collections.Generic;
using System.Linq;

// 규모와 재료를 정했을 때의 비용, 시간, 결과를 현재 게임 상태로 계산하는 클래스(공식은 GDD 8.2)
public class BuildPlan
{
    // 소수 오차로 올림이나 반올림 결과가 1만큼 달라지지 않게 하는 허용치
    private const double RoundingTolerance = 1e-6;

    public GameScaleBalance Scale { get; }
    public BuildMaterials Materials { get; }

    // 필요한 코드(정수로 올림)
    public double RequiredCode { get; }

    // 빌드에 걸리는 시간(초)
    public double Seconds { get; }

    // 생산 개수와 평판을 정하는 품질
    public double Quality { get; }

    // 생산 개수에 곱하는 이정표 배율(생산량 배율의 제곱근), 엔진 배율, 치명 버그 배율
    public double ProductionFactor { get; }
    public double EngineFactor { get; }
    public double BugFactor { get; } = 1d;

    // 빌드에 들어갈 버그 전체, 테스트 케이스로 막는 개수, 막지 못해 결과에 영향을 주는 버그
    public IReadOnlyList<Bug> Bugs { get; }
    public int BlockedBugs { get; }
    public IReadOnlyList<Bug> RemainingBugs { get; }

    // AI가 하는 빌드인지, 할루시네이션이 났는지, 났다면 테스트 케이스로 막았는지 여부
    public bool IsByAgent { get; }
    public bool IsHallucinating { get; }
    public bool IsHallucinationBlocked { get; }

    // 끝나면 얻는 패키지, 노하우, 출시 대기 평판
    public int Packages { get; }
    public double KnowHow { get; }
    public double Reputation { get; }

    // 끝나면 모듈로 갚는 기술 부채와 빌드 캐시로 늘어나는 기술 부채
    public double DebtReduction { get; }
    public double DebtIncrease { get; }

    // 시작할 때 내는 코드와 재료
    public IReadOnlyList<ResourceAmount> Costs { get; }

    public BuildPlan(
        GameState state,
        GameScaleBalance scale,
        BuildMaterials materials,
        bool isByAgent = false,
        bool isHallucinating = false)
    {
        Scale = scale;
        Materials = materials;
        IsByAgent = isByAgent;
        IsHallucinating = isHallucinating;
        BalanceData balance = state.Balance;

        // 필요한 코드: 에셋, 자료구조, 컴파일러 최적화로 줄고 기술 부채로 늘어남
        double code = scale.RequiredCode
            * (1d - materials.Assets * balance.CodeReductionPerAsset)
            * state.GetKnowledgeMultiplier(KnowledgeType.DataStructure)
            * (1d + state.GetAmount(ResourceType.TechnicalDebt) * balance.CodeIncreasePerDebt)
            * state.GetReductionMultiplier(UpgradeType.CompilerOptimization);
        RequiredCode = Math.Ceiling(code - RoundingTolerance);

        // 피해가 큰 할루시네이션을 버그보다 먼저 테스트 케이스로 막음
        double testCases = state.GetAmount(ResourceType.TestCase);
        double hallucinationTestCases = 0d;
        if (isHallucinating && testCases >= balance.TestCasesPerHallucination)
        {
            IsHallucinationBlocked = true;
            hallucinationTestCases = balance.TestCasesPerHallucination;
            testCases -= hallucinationTestCases;
        }

        // 보유 코드 중 쓰는 비율만큼 오래된 버그부터 들어가고, 테스트 케이스가 심각한 것부터 막음
        Bugs = state.Bugs.Items.Take(GetBugCount(state)).ToList();
        double blockable = testCases / balance.TestCasesPerBug;
        BlockedBugs = Math.Min(Bugs.Count, (int)Math.Floor(blockable));
        RemainingBugs = GetRemainingBugs();

        // 남은 버그의 영향을 모음(치명 버그의 배율은 여러 개라도 한 번만 적용)
        double bugQuality = 0d;
        double bugTime = 0d;
        foreach (Bug bug in RemainingBugs)
        {
            bugQuality += bug.Balance.QualityPenalty;
            bugTime += bug.Balance.BuildTimePenalty;
            BugFactor = Math.Min(BugFactor, bug.Balance.PackageMultiplier);
        }

        // 빌드 시간: CPU, 빌드 캐시, 모듈로 줄고 컴파일러 최적화, QA, 사내 스터디, 버그로 늘어남
        Seconds = scale.BuildSeconds
            * state.CpuBuildTimeMultiplier
            * state.GetReductionMultiplier(UpgradeType.BuildCache)
            * (1d - materials.Modules * balance.TimeReductionPerModule)
            * (1d + state.GetLevelPenalty(UpgradeType.CompilerOptimization))
            * (1d + state.GetLevelPenalty(UpgradeType.QualityAssurance)
                + state.GetLevelPenalty(UpgradeType.StudyGroup)
                + bugTime);

        // 품질: 디자인패턴은 아이디어, 그래픽스는 에셋의 효과를 키우고 버그는 깎음
        double quality = 1d
            + materials.Ideas * balance.QualityPerIdea * state.GetKnowledgeMultiplier(KnowledgeType.DesignPattern)
            + materials.Assets * balance.QualityPerAsset * state.GetKnowledgeMultiplier(KnowledgeType.Graphics)
            - bugQuality;
        Quality = Math.Max(balance.MinQuality, quality);
        if (isHallucinating && !IsHallucinationBlocked)
        {
            Quality *= balance.HallucinationQualityMultiplier;
        }

        // 생산 개수: 0.5는 올리고 최소 1개
        ProductionFactor = Math.Sqrt(state.ProductionMultiplier);
        EngineFactor = 1d + state.GetAmount(ResourceType.Engine) * balance.PackageBonusPerEngine;
        double packages = scale.BasePackages * Quality * ProductionFactor * EngineFactor * BugFactor;
        Packages = Math.Max(1, (int)Math.Floor(packages + 0.5d + RoundingTolerance));

        // 노하우는 품질과 상관없고(AI 빌드는 없음), 커뮤니티 매니저는 오르는 평판만 늘림
        KnowHow = isByAgent ? 0d : scale.KnowHow * (1d + state.GetLevelEffect(UpgradeType.StudyGroup));
        Reputation = scale.ReputationPerQuality * (Quality - 1d);
        if (Reputation > 0d)
        {
            Reputation *= 1d + state.GetLevelEffect(UpgradeType.CommunityManager);
        }

        DebtReduction = materials.Modules * balance.DebtReductionPerModule;
        DebtIncrease = state.GetLevelPenalty(UpgradeType.BuildCache);
        Costs = BuildCosts(BlockedBugs * balance.TestCasesPerBug + hallucinationTestCases);
    }

    // 저장한 계획을 되살린다(시작할 때 정해진 값이므로 다시 계산하지 않음)
    public BuildPlan(BalanceData balance, BuildSaveData data)
    {
        Scale = balance.Scales.First(scale => scale.Scale == data.Scale);
        Materials = new BuildMaterials(data.Ideas, data.Assets, data.Modules);
        RequiredCode = data.RequiredCode;
        Costs = data.Costs.Select(cost => new ResourceAmount(cost.Key, cost.Value)).ToList();
        Seconds = data.Seconds;

        Quality = data.Quality;
        ProductionFactor = data.ProductionFactor;
        EngineFactor = data.EngineFactor;
        BugFactor = data.BugFactor;

        Bugs = data.Bugs.ConvertAll(bug => Bug.Restore(balance, bug, BugState.Shipped));
        BlockedBugs = data.BlockedBugs;
        RemainingBugs = GetRemainingBugs();

        IsByAgent = data.IsByAgent;
        IsHallucinating = data.IsHallucinating;
        IsHallucinationBlocked = data.IsHallucinationBlocked;

        Packages = data.Packages;
        KnowHow = data.KnowHow;
        Reputation = data.Reputation;
        DebtReduction = data.DebtReduction;
        DebtIncrease = data.DebtIncrease;
    }

    // 저장할 계획을 담아 돌려준다
    public BuildSaveData Capture()
    {
        return new BuildSaveData
        {
            Scale = Scale.Scale,
            Ideas = Materials.Ideas,
            Assets = Materials.Assets,
            Modules = Materials.Modules,
            RequiredCode = RequiredCode,
            Costs = Costs.ToDictionary(cost => cost.Type, cost => cost.Amount),
            Seconds = Seconds,
            Quality = Quality,
            ProductionFactor = ProductionFactor,
            EngineFactor = EngineFactor,
            BugFactor = BugFactor,
            Bugs = Bugs.Select(bug => bug.Capture()).ToList(),
            BlockedBugs = BlockedBugs,
            IsByAgent = IsByAgent,
            IsHallucinating = IsHallucinating,
            IsHallucinationBlocked = IsHallucinationBlocked,
            Packages = Packages,
            KnowHow = KnowHow,
            Reputation = Reputation,
            DebtReduction = DebtReduction,
            DebtIncrease = DebtIncrease,
        };
    }

    // 테스트 케이스가 심각한 버그부터 막고 남은 버그를 구한다
    private List<Bug> GetRemainingBugs()
    {
        return Bugs.OrderByDescending(bug => bug.Severity).Skip(BlockedBugs).ToList();
    }

    // 보유 코드 중 이 빌드에 쓰는 비율만큼 들어갈 버그 수를 구한다(0.5는 올림)
    private int GetBugCount(GameState state)
    {
        // 코드가 모자란 규모는 모두 쓰는 것으로 계산
        double ownedCode = state.GetAmount(ResourceType.Code);
        double ratio = ownedCode > RequiredCode ? RequiredCode / ownedCode : 1d;
        return (int)Math.Floor(state.Bugs.Items.Count * ratio + 0.5d + RoundingTolerance);
    }

    // 코드, 실제로 넣은 재료, 버그와 할루시네이션을 막는 테스트 케이스만 비용으로 묶는다
    private List<ResourceAmount> BuildCosts(double testCases)
    {
        List<ResourceAmount> costs = new() { new ResourceAmount(ResourceType.Code, RequiredCode) };
        AddCost(costs, ResourceType.Idea, Materials.Ideas);
        AddCost(costs, ResourceType.Asset, Materials.Assets);
        AddCost(costs, ResourceType.Module, Materials.Modules);
        AddCost(costs, ResourceType.TestCase, testCases);
        return costs;
    }

    private static void AddCost(List<ResourceAmount> costs, ResourceType type, double amount)
    {
        if (amount > 0d)
        {
            costs.Add(new ResourceAmount(type, amount));
        }
    }
}
