using System.Collections.Generic;
using UnityEngine;

// 게임 전체의 밸런스 수치(에셋은 하나만 두며 수치 기준은 GDD 8장)
[CreateAssetMenu(fileName = "Balance", menuName = "SudoMakeGame/Balance Data")]
public class BalanceData : ScriptableObject
{
    [Header("재화와 성장")]
    // 재화와 능력치
    [SerializeField] private ResourceBalance[] _resources;

    // 업그레이드의 초당 생산과 패널티
    [SerializeField] private ProductionBalance[] _productions;

    // learn 지식
    [SerializeField] private KnowledgeBalance[] _knowledge;

    // upgrade 항목
    [SerializeField] private UpgradeBalance[] _upgrades;

    // 기획력 1당 초당 아이디어
    [SerializeField] private double _ideaPerPlanningPower;

    // 홍보 배율이 1 늘어나는 데 필요한 홍보력
    [SerializeField] private double _marketingPowerPerBonus;

    [Header("해금")]
    // build가 열리는 누적 코드
    [SerializeField] private double _buildUnlockTotalCode;

    [Header("카페인")]
    // 키당 카페인 소모
    [SerializeField] private double _caffeinePerKey;

    // 카페인이 남아 있는 동안 키당 코드에 곱하는 버프 배율
    [SerializeField] private double _caffeineMultiplier;

    [Header("몰입")]
    // 최대 몰입
    [SerializeField] private double _maxFlow;

    // 키당 차는 몰입
    [SerializeField] private double _flowPerKey;

    // 타이핑을 쉬고 몰입이 줄기 시작하는 시간(초)
    [SerializeField] private double _flowIdleSeconds;

    // 쉬는 동안 초당 줄어드는 몰입
    [SerializeField] private double _flowDecayPerSecond;

    // 몰입이 최대일 때 키당 코드 증가 비율(1인 작업실 레벨만큼 더 늘어남)
    [SerializeField] private double _maxFlowBonus;

    [Header("기술 부채")]
    // 코드 한계치만큼 얻을 때마다 쌓이는 기술 부채
    [SerializeField] private double _debtPerCodeLimit;

    // AI 코딩으로 얻은 코드의 기술 부채 배율
    [SerializeField] private double _agentDebtMultiplier;

    // 기술 부채 1당 빌드 필요 코드 증가 비율
    [SerializeField] private double _codeIncreasePerDebt;

    [Header("화면 분할")]
    // 처음 pane 수
    [SerializeField][Min(1)] private int _basePanes;

    // 최대 pane 수
    [SerializeField][Min(1)] private int _maxPanes;

    [Header("빌드")]
    // 게임 규모
    [SerializeField] private GameScaleBalance[] _scales;

    // 빌드당 넣을 수 있는 아이디어
    [SerializeField][Min(0)] private int _maxIdeasPerBuild;

    // 아이디어 개당 품질
    [SerializeField] private double _qualityPerIdea;

    // 빌드당 넣을 수 있는 에셋
    [SerializeField][Min(0)] private int _maxAssetsPerBuild;

    // 에셋 개당 품질
    [SerializeField] private double _qualityPerAsset;

    // 에셋 개당 필요 코드 감소 비율
    [SerializeField] private double _codeReductionPerAsset;

    // 빌드당 넣을 수 있는 모듈
    [SerializeField][Min(0)] private int _maxModulesPerBuild;

    // 모듈 개당 빌드 시간 감소 비율
    [SerializeField] private double _timeReductionPerModule;

    // 모듈 개당 빌드가 끝나면 줄어드는 기술 부채
    [SerializeField] private double _debtReductionPerModule;

    // 보유한 엔진 1개당 생산 개수 증가 비율
    [SerializeField] private double _packageBonusPerEngine;

    // 품질 최소값
    [SerializeField] private double _minQuality;

    [Header("배포")]
    // 패키지 개당 돈
    [SerializeField] private double _moneyPerPackage;

    // 패키지 개당 팬
    [SerializeField] private double _fansPerPackage;

    // 판매액의 팬 배율 1 + √팬 / 이 값
    [SerializeField] private double _fanRevenueDivisor;

    // 팬 획득 배율이 1 늘어나는 데 필요한 평판
    [SerializeField] private double _reputationPerBonus;

    [Header("버그")]
    // 심각도
    [SerializeField] private BugSeverityBalance[] _bugSeverities;

    // 키당 버그 발생 확률(0~1)
    [SerializeField] private double _bugChancePerKey;

    // 최대 버그 수
    [SerializeField][Min(0)] private int _maxBugs;

    // 버그 위치가 sudomakegame.c로 나올 확률(0~1)
    [SerializeField] private double _hiddenBugFileChance;

    // wontfix로 받는 아이디어
    [SerializeField] private double _wontfixIdeaReward;

    // 빌드에 들어갈 버그 1개를 막는 데 쓰는 테스트 케이스
    [SerializeField] private double _testCasesPerBug;

    // 할루시네이션 1회를 막는 데 쓰는 테스트 케이스
    [SerializeField] private double _testCasesPerHallucination;

    [Header("포맷")]
    // 포맷 업그레이드
    [SerializeField] private FormatUpgradeBalance[] _formatUpgrades;

    // 포맷에 필요한 누적 팬(첫 번째부터 순서대로, 마지막 다음부터는 마지막 값)
    [SerializeField] private double[] _formatRequiredFans;

    // 조건만 채웠을 때 받는 권한 조각
    [SerializeField][Min(0)] private int _baseFragments;

    // 권한 조각이 1개 늘어나는 팬 배수
    [SerializeField] private double _fragmentFanGrowth;

    [Header("관리자 암호")]
    // 세이브마다 만드는 관리자 암호의 최소, 최대 자릿수(세 조각으로 나누므로 3 이상)
    [SerializeField][Min(3)] private int _passwordMinLength = 8;
    [SerializeField][Min(3)] private int _passwordMaxLength = 12;

    [Header("AI")]
    // 첫 Agent 가격
    [SerializeField] private ResourceAmount[] _agentCosts;

    // Agent를 살 때마다 가격에 곱하는 값
    [SerializeField] private double _agentCostGrowth;

    // 배치된 Agent의 초당 유지비(돈)
    [SerializeField] private double _agentUpkeep;

    // 기본 연산력
    [SerializeField] private double _baseComputePower;

    // Agent 1명이 제 속도를 내는 연산력
    [SerializeField] private double _computePowerPerAgent;

    // 연산력에 따른 최대 속도 배율
    [SerializeField] private double _maxAgentSpeed;

    // 코딩 업무의 초당 코드
    [SerializeField] private double _agentCodePerSecond;

    // 배포 업무의 배포 간격(초)
    [SerializeField] private double _agentReleaseSeconds;

    // 디버깅 업무의 초당 수정 진행량
    [SerializeField] private double _agentFixPerSecond;

    // 할루시네이션 확률(0~1)
    [SerializeField] private double _hallucinationChance;

    // 할루시네이션이 나면 품질에 곱하는 값(0~1)
    [SerializeField] private double _hallucinationQualityMultiplier;

    public IReadOnlyList<ResourceBalance> Resources => _resources;
    public IReadOnlyList<ProductionBalance> Productions => _productions;
    public IReadOnlyList<KnowledgeBalance> Knowledge => _knowledge;
    public IReadOnlyList<UpgradeBalance> Upgrades => _upgrades;
    public double IdeaPerPlanningPower => _ideaPerPlanningPower;
    public double MarketingPowerPerBonus => _marketingPowerPerBonus;
    public double BuildUnlockTotalCode => _buildUnlockTotalCode;
    public double CaffeinePerKey => _caffeinePerKey;
    public double CaffeineMultiplier => _caffeineMultiplier;
    public double MaxFlow => _maxFlow;
    public double FlowPerKey => _flowPerKey;
    public double FlowIdleSeconds => _flowIdleSeconds;
    public double FlowDecayPerSecond => _flowDecayPerSecond;
    public double MaxFlowBonus => _maxFlowBonus;
    public double DebtPerCodeLimit => _debtPerCodeLimit;
    public double AgentDebtMultiplier => _agentDebtMultiplier;
    public double CodeIncreasePerDebt => _codeIncreasePerDebt;
    public int BasePanes => _basePanes;
    public int MaxPanes => _maxPanes;
    public IReadOnlyList<GameScaleBalance> Scales => _scales;
    public int MaxIdeasPerBuild => _maxIdeasPerBuild;
    public double QualityPerIdea => _qualityPerIdea;
    public int MaxAssetsPerBuild => _maxAssetsPerBuild;
    public double QualityPerAsset => _qualityPerAsset;
    public double CodeReductionPerAsset => _codeReductionPerAsset;
    public int MaxModulesPerBuild => _maxModulesPerBuild;
    public double TimeReductionPerModule => _timeReductionPerModule;
    public double DebtReductionPerModule => _debtReductionPerModule;
    public double PackageBonusPerEngine => _packageBonusPerEngine;
    public double MinQuality => _minQuality;
    public double MoneyPerPackage => _moneyPerPackage;
    public double FansPerPackage => _fansPerPackage;
    public double FanRevenueDivisor => _fanRevenueDivisor;
    public double ReputationPerBonus => _reputationPerBonus;
    public IReadOnlyList<BugSeverityBalance> BugSeverities => _bugSeverities;
    public double BugChancePerKey => _bugChancePerKey;
    public int MaxBugs => _maxBugs;
    public double HiddenBugFileChance => _hiddenBugFileChance;
    public double WontfixIdeaReward => _wontfixIdeaReward;
    public double TestCasesPerBug => _testCasesPerBug;
    public double TestCasesPerHallucination => _testCasesPerHallucination;
    public IReadOnlyList<FormatUpgradeBalance> FormatUpgrades => _formatUpgrades;
    public IReadOnlyList<double> FormatRequiredFans => _formatRequiredFans;
    public int BaseFragments => _baseFragments;
    public double FragmentFanGrowth => _fragmentFanGrowth;
    public int PasswordMinLength => _passwordMinLength;
    public int PasswordMaxLength => _passwordMaxLength;
    public IReadOnlyList<ResourceAmount> AgentCosts => _agentCosts;
    public double AgentCostGrowth => _agentCostGrowth;
    public double AgentUpkeep => _agentUpkeep;
    public double BaseComputePower => _baseComputePower;
    public double ComputePowerPerAgent => _computePowerPerAgent;
    public double MaxAgentSpeed => _maxAgentSpeed;
    public double AgentCodePerSecond => _agentCodePerSecond;
    public double AgentReleaseSeconds => _agentReleaseSeconds;
    public double AgentFixPerSecond => _agentFixPerSecond;
    public double HallucinationChance => _hallucinationChance;
    public double HallucinationQualityMultiplier => _hallucinationQualityMultiplier;
}
