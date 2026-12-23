using System;
using System.Collections.Generic;

// 규모와 재료를 정했을 때의 비용, 시간, 결과를 현재 게임 상태로 계산하는 클래스(공식은 GDD 8.2)
// TODO: 버그를 만들면 품질, 빌드 시간, 생산 개수에 반영하고 테스트 케이스로 막기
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

    // 생산 개수에 곱하는 재부팅 배율(생산량 배율의 제곱근)과 엔진 배율
    public double ProductionFactor { get; }
    public double EngineFactor { get; }

    // 끝나면 얻는 패키지, 노하우, 출시 대기 평판
    public int Packages { get; }
    public double KnowHow { get; }
    public double Reputation { get; }

    // 끝나면 모듈로 갚는 기술 부채와 빌드 캐시로 늘어나는 기술 부채
    public double DebtReduction { get; }
    public double DebtIncrease { get; }

    // 시작할 때 내는 코드와 재료
    public IReadOnlyList<ResourceAmount> Costs { get; }

    public BuildPlan(GameState state, GameScaleBalance scale, BuildMaterials materials)
    {
        Scale = scale;
        Materials = materials;
        BalanceData balance = state.Balance;

        // 필요한 코드: 에셋, 자료구조, 컴파일러 최적화로 줄고 기술 부채로 늘어남
        double code = scale.RequiredCode
            * (1d - materials.Assets * balance.CodeReductionPerAsset)
            * state.GetKnowledgeMultiplier(KnowledgeType.DataStructure)
            * (1d + state.GetAmount(ResourceType.TechnicalDebt) * balance.CodeIncreasePerDebt)
            * state.GetReductionMultiplier(UpgradeType.CompilerOptimization);
        RequiredCode = Math.Ceiling(code - RoundingTolerance);

        // 빌드 시간: CPU, 빌드 캐시, 모듈로 줄고 컴파일러 최적화, QA, 사내 스터디로 늘어남
        Seconds = scale.BuildSeconds
            * state.CpuBuildTimeMultiplier
            * state.GetReductionMultiplier(UpgradeType.BuildCache)
            * (1d - materials.Modules * balance.TimeReductionPerModule)
            * (1d + state.GetLevelPenalty(UpgradeType.CompilerOptimization))
            * (1d + state.GetLevelPenalty(UpgradeType.QualityAssurance)
                + state.GetLevelPenalty(UpgradeType.StudyGroup));

        // 품질: 디자인패턴은 아이디어, 그래픽스는 에셋의 효과를 키움
        double quality = 1d
            + materials.Ideas * balance.QualityPerIdea * state.GetKnowledgeMultiplier(KnowledgeType.DesignPattern)
            + materials.Assets * balance.QualityPerAsset * state.GetKnowledgeMultiplier(KnowledgeType.Graphics);
        Quality = Math.Max(balance.MinQuality, quality);

        // 생산 개수: 0.5는 올리고 최소 1개
        ProductionFactor = Math.Sqrt(state.ProductionMultiplier);
        EngineFactor = 1d + state.GetAmount(ResourceType.Engine) * balance.PackageBonusPerEngine;
        double packages = scale.BasePackages * Quality * ProductionFactor * EngineFactor;
        Packages = Math.Max(1, (int)Math.Floor(packages + 0.5d + RoundingTolerance));

        // 노하우는 품질과 상관없고, 커뮤니티 매니저는 오르는 평판만 늘림
        KnowHow = scale.KnowHow * (1d + state.GetLevelEffect(UpgradeType.StudyGroup));
        Reputation = scale.ReputationPerQuality * (Quality - 1d);
        if (Reputation > 0d)
        {
            Reputation *= 1d + state.GetLevelEffect(UpgradeType.CommunityManager);
        }

        DebtReduction = materials.Modules * balance.DebtReductionPerModule;
        DebtIncrease = state.GetLevelPenalty(UpgradeType.BuildCache);
        Costs = BuildCosts();
    }

    // 코드와 실제로 넣은 재료만 비용으로 묶는다
    private List<ResourceAmount> BuildCosts()
    {
        List<ResourceAmount> costs = new() { new ResourceAmount(ResourceType.Code, RequiredCode) };
        AddCost(costs, ResourceType.Idea, Materials.Ideas);
        AddCost(costs, ResourceType.Asset, Materials.Assets);
        AddCost(costs, ResourceType.Module, Materials.Modules);
        return costs;
    }

    private static void AddCost(List<ResourceAmount> costs, ResourceType type, int amount)
    {
        if (amount > 0)
        {
            costs.Add(new ResourceAmount(type, amount));
        }
    }
}
