using System.Collections.Generic;
using UnityEngine;

// 게임 전체의 밸런스 수치(에셋은 하나만 두며 수치 기준은 GDD 8장)
[CreateAssetMenu(fileName = "Balance", menuName = "SudoMakeGame/Balance Data")]
public class BalanceData : ScriptableObject
{
    [Header("재화와 스킬")]
    // 재화
    [SerializeField] private ResourceBalance[] _resources;

    // 스킬(화면의 트리에서 위에 보이는 순서)
    [SerializeField] private SkillBalance[] _skills;

    [Header("타이핑")]
    // 스킬이 없을 때 키 1번에 얻는 코드
    [SerializeField] private double _baseCodePerKey;

    // 크리티컬 데미지 스킬이 없을 때의 배율(코드와 빌드가 함께 씀)
    [SerializeField] private double _baseCriticalDamage;

    // 자동 완성이 되는 타수
    [SerializeField][Min(1)] private int _autoCompletionKeys = 1;

    // 몰입이 가득한 채로 치면 몰입 폭발이 되는 타수
    [SerializeField][Min(1)] private int _flowBurstKeys = 1;

    // 버그를 고친 뒤 리팩터링 배율이 붙는 시간(초)
    [SerializeField] private double _refactoringSeconds;

    [Header("몰입")]
    // 최대 몰입
    [SerializeField] private double _maxFlow;

    // 키당 차는 몰입
    [SerializeField] private double _flowPerKey;

    // 타이핑을 쉬고 몰입이 줄기 시작하는 시간(초)
    [SerializeField] private double _flowIdleSeconds;

    // 쉬는 동안 초당 줄어드는 몰입
    [SerializeField] private double _flowDecayPerSecond;

    // 몰입이 최대일 때 키당 코드 증가 비율(딥 워크 레벨만큼 더 늘어남)
    [SerializeField] private double _maxFlowBonus;

    [Header("화면 분할")]
    // 처음 pane 수
    [SerializeField][Min(1)] private int _basePanes;

    // 최대 pane 수
    [SerializeField][Min(1)] private int _maxPanes;

    // QA를 배우면 늘어나는 pane 수
    [SerializeField][Min(0)] private int _qualityAssurancePanes;

    [Header("빌드")]
    // 게임 규모
    [SerializeField] private GameScaleBalance[] _scales;

    // 빌드 화면에서 키 1번에 줄어드는 시간(초)
    [SerializeField] private double _buildSecondsPerKey;

    // 빌드가 끝난 직후 키를 받지 않는 시간(초)
    [SerializeField] private double _buildInputDelay;

    [Header("배포")]
    // 패키지 개당 돈
    [SerializeField] private double _moneyPerPackage;

    // 패키지 개당 팬
    [SerializeField] private double _fansPerPackage;

    // 판매액의 팬 배율 1 + √팬 / 이 값
    [SerializeField] private double _fanRevenueDivisor;

    // 배포한 뒤 라이브 방송이 이어지는 시간(초)
    [SerializeField] private double _liveStreamSeconds;

    [Header("버그")]
    // 심각도
    [SerializeField] private BugSeverityBalance[] _bugSeverities;

    // 키당 버그 발생 확률(0~1)
    [SerializeField] private double _bugChancePerKey;

    // 최대 버그 수
    [SerializeField][Min(0)] private int _maxBugs;

    // 버그 위치가 sudomakegame.c로 나올 확률(0~1)
    [SerializeField] private double _hiddenBugFileChance;

    [Header("관리자 암호")]
    // 세이브마다 만드는 관리자 암호의 최소, 최대 자릿수(세 조각으로 나누므로 3 이상)
    [SerializeField][Min(3)] private int _passwordMinLength = 8;
    [SerializeField][Min(3)] private int _passwordMaxLength = 12;

    public IReadOnlyList<ResourceBalance> Resources => _resources;
    public IReadOnlyList<SkillBalance> Skills => _skills;
    public double BaseCodePerKey => _baseCodePerKey;
    public double BaseCriticalDamage => _baseCriticalDamage;
    public int AutoCompletionKeys => _autoCompletionKeys;
    public int FlowBurstKeys => _flowBurstKeys;
    public double RefactoringSeconds => _refactoringSeconds;
    public double MaxFlow => _maxFlow;
    public double FlowPerKey => _flowPerKey;
    public double FlowIdleSeconds => _flowIdleSeconds;
    public double FlowDecayPerSecond => _flowDecayPerSecond;
    public double MaxFlowBonus => _maxFlowBonus;
    public int BasePanes => _basePanes;
    public int MaxPanes => _maxPanes;
    public int QualityAssurancePanes => _qualityAssurancePanes;
    public IReadOnlyList<GameScaleBalance> Scales => _scales;
    public double BuildSecondsPerKey => _buildSecondsPerKey;
    public double BuildInputDelay => _buildInputDelay;
    public double MoneyPerPackage => _moneyPerPackage;
    public double FansPerPackage => _fansPerPackage;
    public double FanRevenueDivisor => _fanRevenueDivisor;
    public double LiveStreamSeconds => _liveStreamSeconds;
    public IReadOnlyList<BugSeverityBalance> BugSeverities => _bugSeverities;
    public double BugChancePerKey => _bugChancePerKey;
    public int MaxBugs => _maxBugs;
    public double HiddenBugFileChance => _hiddenBugFileChance;
    public int PasswordMinLength => _passwordMinLength;
    public int PasswordMaxLength => _passwordMaxLength;
}
