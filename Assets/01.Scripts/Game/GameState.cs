using System;
using System.Collections.Generic;

// 재화, 능력치, 배운 지식, 업그레이드 레벨을 보관하고 밸런스 데이터로 현재 수치를 계산하는 클래스
public class GameState
{
    // 0.5 - 0.4처럼 소수 계산에서 생기는 오차로 구매가 막히지 않게 하는 허용치
    private const double CostTolerance = 1e-9;

    // 초당 증감량을 잴 때 쓰는 짧은 시간(초)
    private const double RateSampleSeconds = 1e-3;

    private static readonly int ResourceCount = Enum.GetValues(typeof(ResourceType)).Length;

    // 한계치에 처음 닿았을 때 알림(아래로 내려갔다가 다시 닿으면 또 알림)
    public event Action<ResourceType> LimitReached;

    // 포맷으로 상태를 초기화한 뒤 알림
    public event Action Formatted;

    // 구매, 배포, 포맷처럼 바로 저장해야 하는 일이 생겼을 때 알림
    public event Action CheckpointReached;

    // 재화의 양이나 한계치가 바뀌었을 때 알림(화면을 매 프레임 비교하지 않고 바뀔 때만 다시 그림)
    public event Action<ResourceType> ResourceChanged;

    // 종류로 밸런스 수치를 찾는 표
    private readonly BalanceData _balance;
    private readonly Dictionary<ResourceType, ResourceBalance> _resources = new();
    private readonly Dictionary<KnowledgeType, KnowledgeBalance> _knowledge = new();
    private readonly Dictionary<UpgradeType, UpgradeBalance> _upgrades = new();
    private readonly Dictionary<FormatUpgradeType, FormatUpgradeBalance> _formatUpgrades = new();

    // 진행 중인 빌드(시작한 순서)
    private readonly List<BuildJob> _builds = new();

    // 재화별 현재 양과 한계치에 닿은 상태(ResourceType 순서)
    private readonly double[] _amounts = new double[ResourceCount];
    private readonly bool[] _isAtLimit = new bool[ResourceCount];

    // 한 번의 Tick에서 재화별로 늘고 줄 양을 모으는 버퍼
    private readonly double[] _gains = new double[ResourceCount];
    private readonly double[] _drains = new double[ResourceCount];

    // 배운 지식, 업그레이드 레벨, 산 포맷 업그레이드
    private readonly HashSet<KnowledgeType> _learnedKnowledge = new();
    private readonly Dictionary<UpgradeType, int> _upgradeLevels = new();
    private readonly HashSet<FormatUpgradeType> _ownedFormatUpgrades = new();

    // 마지막 타이핑 뒤로 흐른 시간(초)
    private double _idleSeconds;

    // 계산에 쓰는 밸런스 수치
    public BalanceData Balance => _balance;

    // README.txt를 읽었는지 여부(code의 해금 조건)
    public bool HasReadReadme { get; private set; }

    // 마지막으로 포맷한 뒤 stats를 실행했는지 여부(build의 해금 조건)
    public bool HasRunStats { get; private set; }

    // 빌드로 쌓였지만 다음 배포 때 받을 평판(품질이 낮으면 음수)
    public double PendingReputation { get; private set; }

    // 마지막으로 포맷한 뒤 끝낸 빌드와 배포 횟수
    public int BuildCount { get; private set; }
    public int ReleaseCount { get; private set; }

    // 지금까지 포맷한 횟수
    public int FormatCount { get; private set; }

    // 엔딩 통계: 처음부터 직접 타이핑한 키 수와 배포 횟수(포맷해도 남음)
    public long TotalKeystrokes { get; private set; }
    public int TotalReleases { get; private set; }

    // 마지막으로 포맷한 뒤 얻은 코드(써도 줄지 않고, 한계치를 넘어 버려진 양은 세지 않음)
    public double TotalCode { get; private set; }

    // 직접 타이핑하는 동안 쌓이는 몰입(딥 워크를 배우기 전에는 0)
    public double Flow { get; private set; }

    // 아직 빌드에 들어가지 않은 버그 목록
    public BugTracker Bugs { get; }

    // 진행 중인 빌드 목록(끝나거나 중단하면 빠짐)
    public IReadOnlyList<BuildJob> Builds => _builds;

    // AI Agent의 수와 업무 배치
    public AgentTeam Agents { get; }

    // AI Agent가 하는 빌드, 배포, 디버깅
    public AgentWork AgentWork { get; }

    // 세이브마다 다른 관리자 암호와 단서(포맷해도 남음)
    public AdminSecret Secret { get; }

    // 코드에는 그대로, 패키지 생산 개수에는 제곱근으로 곱하는 배율(ls -a와 unzip을 서로 곱함)
    public double ProductionMultiplier =>
        GetFormatMultiplier(FormatUpgradeType.ListAll) * GetFormatMultiplier(FormatUpgradeType.Unzip);

    // 타이핑, 오픈 소스 기여자, AI 코딩에 함께 곱하는 learn 배율
    public double KnowledgeCodeMultiplier =>
        GetKnowledgeMultiplier(KnowledgeType.CodingSkill)
        * GetKnowledgeMultiplier(KnowledgeType.Algorithm)
        * GetKnowledgeMultiplier(KnowledgeType.Refactoring);

    // 카페인이 남아 있는 동안만 붙는 버프 배율(없어도 패널티는 없음)
    public double CaffeineMultiplier =>
        GetAmount(ResourceType.Caffeine) > 0d ? _balance.CaffeineMultiplier : 1d;

    // 몰입이 찬 만큼 붙는 버프 배율
    public double FlowMultiplier =>
        1d + Flow / _balance.MaxFlow * (_balance.MaxFlowBonus + GetLevelEffect(UpgradeType.PrivateStudio));

    // 키 1번에 얻는 코드(코딩력 × learn × 크런치 × 몰입 × 생산량 × 카페인 배율)
    public double CodePerKey =>
        GetAmount(ResourceType.CodingPower)
        * KnowledgeCodeMultiplier
        * (1d + GetLevelEffect(UpgradeType.CrunchMode))
        * FlowMultiplier
        * ProductionMultiplier
        * CaffeineMultiplier;

    // 코드가 한계치까지 차서 타이핑해도 더 쌓이지 않는지 여부
    public bool IsCodeFull => GetAmount(ResourceType.Code) >= GetLimit(ResourceType.Code);

    // upgrade 마우스를 사서 클릭으로 활성 pane을 바꾸고 휠로 스크롤할 수 있는지 여부
    public bool HasMouse => GetUpgradeLevel(UpgradeType.Mouse) > 0;

    // 키 1번에 줄어드는 카페인(의자는 레벨마다 곱하고 RAM은 레벨마다 더함)
    public double CaffeinePerKey =>
        _balance.CaffeinePerKey
        * GetReductionMultiplier(UpgradeType.ErgonomicChair)
        * (1d + GetLevelPenalty(UpgradeType.Ram));

    // 판매액과 팬 획득에 곱하는 홍보 배율
    public double MarketingMultiplier =>
        1d + GetAmount(ResourceType.MarketingPower) / _balance.MarketingPowerPerBonus;

    // wontfix로 넘긴 버그 때문에 다음 배포의 팬 획득에 곱하는 배율(릴리스 노트로 완화)
    public double WontfixFanMultiplier =>
        Bugs.GetWontfixFanMultiplier(GetReductionMultiplier(UpgradeType.ReleaseNotes));

    // CPU 레벨에 따라 빌드 시간에 곱하는 배율
    public double CpuBuildTimeMultiplier => GetReductionMultiplier(UpgradeType.Cpu);

    // 띄울 수 있는 pane 수이자 AI Agent 최대 수
    public int PaneCapacity
    {
        get
        {
            // 터미널 지식과 RAM 레벨만큼 늘어남
            double capacity = _balance.BasePanes + GetLevelEffect(UpgradeType.Ram);
            if (HasKnowledge(KnowledgeType.Terminal))
            {
                capacity += _knowledge[KnowledgeType.Terminal].Effect;
            }

            return Math.Min((int)capacity, _balance.MaxPanes);
        }
    }

    // 배치된 Agent들이 나눠 쓰는 총 연산력
    public double ComputePower => _balance.BaseComputePower + GetLevelEffect(UpgradeType.Gpu);

    // AI가 빌드하거나 디버깅할 때 할루시네이션이 날 확률(grep을 사면 줄고 모델 경량화로 늘어남)
    public double HallucinationChance =>
        (HasFormatUpgrade(FormatUpgradeType.Grep)
            ? _formatUpgrades[FormatUpgradeType.Grep].Effect
            : _balance.HallucinationChance)
        + GetLevelPenalty(UpgradeType.ModelOptimization);

    // AI 코딩으로 얻는 초당 코드(유지비를 낼 수 있을 때)
    public double AgentCodePerSecond =>
        _balance.AgentCodePerSecond
        * KnowledgeCodeMultiplier
        * ProductionMultiplier
        * Agents.GetSpeed(AgentTask.Coding);

    // random은 버그와 할루시네이션이 생기는 확률에 쓴다(테스트에서 결과를 고정할 때만 넣음)
    public GameState(BalanceData balance, Random random = null)
    {
        _balance = balance;
        random ??= new Random();
        Bugs = new BugTracker(balance, random);
        Agents = new AgentTeam(this);
        AgentWork = new AgentWork(this, random);

        // 암호는 따로 만들어 버그와 할루시네이션의 무작위 순서를 바꾸지 않음
        Secret = AdminSecret.Create(balance, new Random());

        // 밸런스 데이터를 종류로 찾을 수 있게 정리
        FillTable(_resources, balance.Resources, item => item.Type);
        FillTable(_knowledge, balance.Knowledge, item => item.Type);
        FillTable(_upgrades, balance.Upgrades, item => item.Type);
        FillTable(_formatUpgrades, balance.FormatUpgrades, item => item.Type);

        ResetAmounts();
    }

    // 재화의 현재 양을 돌려준다
    public double GetAmount(ResourceType type)
    {
        return _amounts[(int)type];
    }

    // 재화의 이름과 표시 방법, 한계치가 담긴 밸런스 데이터를 돌려준다
    public ResourceBalance GetResource(ResourceType type)
    {
        return _resources[type];
    }

    // 재화의 현재 한계치를 돌려준다(한계치가 없으면 무한대)
    public double GetLimit(ResourceType type)
    {
        return GetLimitAtLevel(type, GetUpgradeLevel(_resources[type].LimitUpgrade));
    }

    // 한계치 업그레이드가 level일 때의 한계치를 돌려준다(한계치가 없으면 무한대)
    public double GetLimitAtLevel(ResourceType type, int level)
    {
        ResourceBalance resource = _resources[type];
        if (!resource.HasLimit)
        {
            return double.PositiveInfinity;
        }

        // 한계치 업그레이드 레벨만큼 곱하고 더함
        return resource.BaseLimit * Math.Pow(resource.LimitMultiplierPerLevel, level)
            + resource.LimitBonusPerLevel * level;
    }

    // 재화를 얻고 실제로 늘어난 양을 돌려준다(한계치를 넘는 양은 버림)
    public double Add(ResourceType type, double amount)
    {
        if (amount < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "재화를 줄일 때는 TrySpend를 씁니다.");
        }

        return ApplyChange(type, amount, 0d);
    }

    // 비용을 모두 낼 수 있는지 확인한다(코딩력은 최소값 아래로 내려가면 낼 수 없음)
    public bool CanAfford(IReadOnlyList<ResourceAmount> costs)
    {
        foreach (ResourceAmount cost in costs)
        {
            if (!CanAfford(cost))
            {
                return false;
            }
        }

        return true;
    }

    // 비용 하나를 낼 수 있는지 확인한다
    public bool CanAfford(ResourceAmount cost)
    {
        double remaining = GetAmount(cost.Type) - cost.Amount;
        return remaining >= _resources[cost.Type].MinimumAfterSpending - CostTolerance;
    }

    // 한계치까지 모아도 낼 수 없는 비용이 있는지 확인한다(한계치를 먼저 늘려야 함)
    public bool ExceedsLimit(IReadOnlyList<ResourceAmount> costs)
    {
        foreach (ResourceAmount cost in costs)
        {
            if (ExceedsLimit(cost))
            {
                return true;
            }
        }

        return false;
    }

    // 비용 하나가 한계치까지 모아도 낼 수 없는 양인지 확인한다
    public bool ExceedsLimit(ResourceAmount cost)
    {
        double remaining = GetLimit(cost.Type) - cost.Amount;
        return remaining < _resources[cost.Type].MinimumAfterSpending - CostTolerance;
    }

    // 비용을 모두 낼 수 있을 때만 한꺼번에 차감한다
    public bool TrySpend(IReadOnlyList<ResourceAmount> costs)
    {
        if (!CanAfford(costs))
        {
            return false;
        }

        // 소수 오차로 최소값보다 작아지지 않게 맞춤
        foreach (ResourceAmount cost in costs)
        {
            double remaining = GetAmount(cost.Type) - cost.Amount;
            _amounts[(int)cost.Type] = Math.Max(remaining, _resources[cost.Type].MinimumAfterSpending);
            UpdateLimitState(cost.Type);
            ResourceChanged?.Invoke(cost.Type);
        }

        return true;
    }

    // 냈던 비용을 돌려준다(새로 얻은 것이 아니므로 누적 코드에는 더하지 않고, 한계치까지만 돌려받음)
    public void Refund(IReadOnlyList<ResourceAmount> costs)
    {
        foreach (ResourceAmount cost in costs)
        {
            _amounts[(int)cost.Type] = Math.Min(GetAmount(cost.Type) + cost.Amount, GetLimit(cost.Type));
            UpdateLimitState(cost.Type);
            ResourceChanged?.Invoke(cost.Type);
        }
    }

    // 다음 배포 때 받을 평판을 쌓는다
    public void AddPendingReputation(double amount)
    {
        PendingReputation += amount;
    }

    // 출시 대기 평판을 모두 받는다(깎이는 평판과 합쳐 한 번에 적용하고 0 아래로는 내려가지 않음)
    public void ReceivePendingReputation(double penalty)
    {
        double gain = Math.Max(0d, PendingReputation);
        double drain = Math.Max(0d, -PendingReputation) + penalty;
        PendingReputation = 0d;
        ApplyChange(ResourceType.Reputation, gain, drain);
    }

    // 기술 부채를 갚는다(0 아래로는 내려가지 않음)
    public void PayTechnicalDebt(double amount)
    {
        ApplyChange(ResourceType.TechnicalDebt, 0d, amount);
    }

    public bool HasKnowledge(KnowledgeType type)
    {
        return _learnedKnowledge.Contains(type);
    }

    // 지식을 배운 상태로 만든다(비용은 부르는 쪽에서 냄)
    public void AddKnowledge(KnowledgeType type)
    {
        _learnedKnowledge.Add(type);
        MarkCheckpoint();
    }

    public int GetUpgradeLevel(UpgradeType type)
    {
        return _upgradeLevels.TryGetValue(type, out int level) ? level : 0;
    }

    // 업그레이드 레벨을 1 올린다(비용은 부르는 쪽에서 냄)
    public void AddUpgradeLevel(UpgradeType type)
    {
        _upgradeLevels[type] = GetUpgradeLevel(type) + 1;

        // 한계치가 올랐을 수 있으므로 닿은 상태를 다시 확인
        foreach (ResourceBalance resource in _balance.Resources)
        {
            UpdateLimitState(resource.Type);
            ResourceChanged?.Invoke(resource.Type);
        }

        MarkCheckpoint();
    }

    public bool HasFormatUpgrade(FormatUpgradeType type)
    {
        return _ownedFormatUpgrades.Contains(type);
    }

    // 포맷 업그레이드를 산 상태로 만든다(비용은 부르는 쪽에서 냄)
    public void AddFormatUpgrade(FormatUpgradeType type)
    {
        _ownedFormatUpgrades.Add(type);
        MarkCheckpoint();
    }

    // 바로 저장해야 하는 일이 생겼다고 알린다
    public void MarkCheckpoint()
    {
        CheckpointReached?.Invoke();
    }

    // README.txt를 읽었다고 기록한다
    public void MarkReadmeRead()
    {
        HasReadReadme = true;
    }

    // stats를 실행했다고 기록한다
    public void MarkStatsRun()
    {
        HasRunStats = true;
    }

    // 포맷해서 배운 지식, 권한 조각, 포맷 업그레이드만 남기고 처음으로 되돌린다(조건은 부르는 쪽에서 확인)
    public void Format()
    {
        // 진행 중이던 일을 없앰(돌려받은 재료도 아래에서 함께 초기화됨)
        Agents.Reset();
        _builds.Clear();
        Bugs.Clear();
        _upgradeLevels.Clear();

        // 권한 조각만 남기고 재화와 능력치를 시작 값으로 되돌림
        double fragments = GetAmount(ResourceType.PermissionFragment);
        ResetAmounts();
        _amounts[(int)ResourceType.PermissionFragment] = fragments;

        // 지난 기록을 지움
        PendingReputation = 0d;
        TotalCode = 0d;
        HasRunStats = false;
        Flow = 0d;
        _idleSeconds = 0d;
        BuildCount = 0;
        ReleaseCount = 0;

        FormatCount++;
        Formatted?.Invoke();
        MarkCheckpoint();
    }

    // 저장할 진행을 담아 돌려준다(몰입은 타이핑하는 동안만 유지되므로 저장하지 않음)
    public SaveData Capture()
    {
        SaveData data = new()
        {
            HasReadReadme = HasReadReadme,
            HasRunStats = HasRunStats,
            Knowledge = new List<KnowledgeType>(_learnedKnowledge),
            UpgradeLevels = new Dictionary<UpgradeType, int>(_upgradeLevels),
            FormatUpgrades = new List<FormatUpgradeType>(_ownedFormatUpgrades),
            PendingReputation = PendingReputation,
            TotalCode = TotalCode,
            BuildCount = BuildCount,
            ReleaseCount = ReleaseCount,
            FormatCount = FormatCount,
            TotalKeystrokes = TotalKeystrokes,
            TotalReleases = TotalReleases,
            Bugs = Bugs.Capture(),
            Builds = _builds.ConvertAll(job => job.Capture()),
            Agents = Agents.Capture(),
            AdminPassword = Secret.Password,
            ZipPassword = Secret.ZipPassword,
            HasExtractedNote = Secret.HasExtractedNote,
        };

        data.Agents.ReleaseProgress = AgentWork.ReleaseProgress;
        foreach (ResourceBalance resource in _balance.Resources)
        {
            data.Amounts[resource.Type] = GetAmount(resource.Type);
        }

        return data;
    }

    // 저장한 진행으로 바꾼다(저장할 때 없던 재화는 시작 값으로 둠)
    public void Restore(SaveData data)
    {
        HasReadReadme = data.HasReadReadme;
        PendingReputation = data.PendingReputation;
        TotalCode = data.TotalCode;

        // 기록이 없던 예전 저장은 코드를 얻었거나 빌드했으면 stats를 실행한 것으로 봄
        HasRunStats = data.HasRunStats ?? (data.TotalCode > 0d || data.BuildCount > 0 || data.FormatCount > 0);
        BuildCount = data.BuildCount;
        ReleaseCount = data.ReleaseCount;
        FormatCount = data.FormatCount;
        TotalKeystrokes = data.TotalKeystrokes;
        TotalReleases = data.TotalReleases;
        Flow = 0d;
        _idleSeconds = 0d;

        // 지식과 업그레이드를 먼저 되살려야 한계치가 맞음
        _learnedKnowledge.Clear();
        _learnedKnowledge.UnionWith(data.Knowledge);
        _ownedFormatUpgrades.Clear();
        _ownedFormatUpgrades.UnionWith(data.FormatUpgrades);
        _upgradeLevels.Clear();
        foreach (KeyValuePair<UpgradeType, int> upgrade in data.UpgradeLevels)
        {
            _upgradeLevels[upgrade.Key] = upgrade.Value;
        }

        // 이미 한계치에 닿아 있던 재화는 다시 경고하지 않음
        ResetAmounts();
        foreach (KeyValuePair<ResourceType, double> amount in data.Amounts)
        {
            _amounts[(int)amount.Key] = amount.Value;
            _isAtLimit[(int)amount.Key] = amount.Value >= GetLimit(amount.Key);
            ResourceChanged?.Invoke(amount.Key);
        }

        // 하던 일을 이어받음(AI 빌드는 한 번에 하나뿐임)
        Bugs.Restore(data.Bugs);
        Agents.Restore(data.Agents);
        _builds.Clear();
        _builds.AddRange(data.Builds.ConvertAll(build => BuildJob.Restore(this, build)));
        AgentWork.Restore(data.Agents.ReleaseProgress, _builds.Find(job => job.Plan.IsByAgent));

        // 암호와 단서는 포맷과 상관없이 이어받음
        Secret.Restore(data.AdminPassword, data.ZipPassword, data.HasExtractedNote);
    }

    // 재화와 능력치를 시작 값으로 채운다
    private void ResetAmounts()
    {
        foreach (ResourceBalance resource in _balance.Resources)
        {
            _amounts[(int)resource.Type] = resource.StartAmount;
            ResourceChanged?.Invoke(resource.Type);
        }

        Array.Clear(_isAtLimit, 0, ResourceCount);
    }

    // 시작한 빌드를 진행 목록에 넣는다(비용은 부르는 쪽에서 냄)
    public void AddBuild(BuildJob job)
    {
        _builds.Add(job);
    }

    // 중단한 빌드를 진행 목록에서 뺀다(이미 끝났거나 빠진 빌드면 false)
    public bool RemoveBuild(BuildJob job)
    {
        return _builds.Remove(job);
    }

    // 빌드를 하나 끝냈다고 기록한다
    public void RecordBuild()
    {
        BuildCount++;
    }

    // 배포를 한 번 했다고 기록한다
    public void RecordRelease()
    {
        ReleaseCount++;
        TotalReleases++;
        MarkCheckpoint();
    }

    // 키 1번만큼 코드를 쓰고 실제로 늘어난 코드를 돌려준다(카페인, 몰입, 기술 부채도 함께 바뀜)
    // 코드가 가득 차 있으면 아무것도 바뀌지 않고 0을 돌려준다
    public double WriteCode()
    {
        if (IsCodeFull)
        {
            return 0d;
        }

        // 지금 배율로 코드를 얻음
        double code = CodePerKey;
        double debt = GetDebtFromCode(code) * (1d + GetLevelPenalty(UpgradeType.CrunchMode));
        double gained = Add(ResourceType.Code, code);

        // 버려진 양까지 포함해 기술 부채를 쌓고 타이핑을 기록
        Add(ResourceType.TechnicalDebt, debt);
        RecordKeystroke();

        // 버그는 QA 지식을 배운 뒤부터 생김
        if (HasKnowledge(KnowledgeType.QualityAssurance))
        {
            Bugs.RollTyping();
        }

        return gained;
    }

    // 키 1번만큼 카페인을 줄이고 몰입을 채운다(code와 debug가 함께 씀)
    public void RecordKeystroke()
    {
        TotalKeystrokes++;
        ApplyChange(ResourceType.Caffeine, 0d, CaffeinePerKey);

        // 몰입은 딥 워크를 배운 뒤에만 참
        _idleSeconds = 0d;
        if (HasKnowledge(KnowledgeType.DeepWork))
        {
            Flow = Math.Min(_balance.MaxFlow, Flow + _balance.FlowPerKey);
        }
    }

    // 저절로 늘고 주는 양을 합친 초당 증감량을 돌려준다(상태는 바꾸지 않음)
    public double GetRate(ResourceType type)
    {
        CollectChanges(RateSampleSeconds);
        double rate = (_gains[(int)type] - _drains[(int)type]) / RateSampleSeconds;

        // 한계치나 0에 막혀 더 바뀌지 않으면 0
        double amount = GetAmount(type);
        bool isBlocked = rate > 0d ? amount >= GetLimit(type) : amount <= 0d;
        return isBlocked ? 0d : rate;
    }

    // 흐른 시간만큼 초당 증가와 패널티, 진행 중인 빌드, AI 업무를 적용한다
    public void Tick(double deltaTime)
    {
        if (deltaTime <= 0d)
        {
            return;
        }

        // AI가 일한 시간은 유지비를 내기 전의 돈으로 계산
        double workSeconds = Agents.GetPaidSeconds(deltaTime);
        DecayFlow(deltaTime);
        CollectChanges(deltaTime);

        // 한계치 경고가 반복되지 않도록 늘고 주는 양을 합쳐서 한 번에 적용
        for (int i = 0; i < ResourceCount; i++)
        {
            if (_gains[i] > 0d || _drains[i] > 0d)
            {
                ApplyChange((ResourceType)i, _gains[i], _drains[i]);
            }
        }

        TickBugs(deltaTime);
        TickBuilds(deltaTime, workSeconds * Agents.GetSpeed(AgentTask.Build));
        AgentWork.Tick(workSeconds);
    }

    // 진행 중인 빌드를 모두 진행하고 끝난 빌드를 목록에서 뺀다(AI 빌드는 업무 속도를 곱한 시간만큼 진행)
    private void TickBuilds(double deltaTime, double agentSeconds)
    {
        int index = 0;
        while (index < _builds.Count)
        {
            BuildJob job = _builds[index];
            job.Tick(job.Plan.IsByAgent ? agentSeconds : deltaTime);

            // 빼면 다음 빌드가 같은 자리로 오므로 남아 있을 때만 넘어감
            if (job.IsCompleted)
            {
                _builds.RemoveAt(index);
            }
            else
            {
                index++;
            }
        }
    }

    // 오픈 소스 기여자의 버그를 늘리고 QA로 경미 버그를 고친다
    private void TickBugs(double deltaTime)
    {
        if (HasKnowledge(KnowledgeType.QualityAssurance))
        {
            Bugs.AddContributed(GetLevelPenalty(UpgradeType.OpenSource) * deltaTime);
            Bugs.FixMinor(GetLevelEffect(UpgradeType.QualityAssurance) * deltaTime);
        }
    }

    // 흐른 시간 동안 저절로 늘고 줄 양을 버퍼에 모은다
    private void CollectChanges(double deltaTime)
    {
        Array.Clear(_gains, 0, ResourceCount);
        Array.Clear(_drains, 0, ResourceCount);

        // 기획력만큼 아이디어 생성
        CollectChange(
            ResourceType.Idea, GetAmount(ResourceType.PlanningPower) * _balance.IdeaPerPlanningPower * deltaTime);

        // 업그레이드 레벨만큼 생산과 패널티를 모음
        // (매 프레임 실행되므로 열거자를 할당하는 foreach 대신 for 사용)
        for (int i = 0; i < _balance.Productions.Count; i++)
        {
            CollectProduction(_balance.Productions[i], deltaTime);
        }

        CollectAgents(Agents.GetPaidSeconds(deltaTime));
    }

    // 배치된 AI Agent가 일한 시간만큼 유지비와 코딩 업무의 생산량을 버퍼에 더한다
    private void CollectAgents(double workSeconds)
    {
        if (workSeconds <= 0d)
        {
            return;
        }

        CollectChange(ResourceType.Money, -Agents.UpkeepPerSecond * workSeconds);

        // AI가 쓴 코드는 버그가 없는 대신 기술 부채가 더 쌓임
        double code = AgentCodePerSecond * workSeconds;
        CollectChange(ResourceType.Code, code);
        CollectChange(ResourceType.TechnicalDebt, GetDebtFromCode(code) * _balance.AgentDebtMultiplier);
    }

    // 업그레이드 하나의 생산량과 패널티를 버퍼에 더한다
    private void CollectProduction(ProductionBalance production, double deltaTime)
    {
        int level = GetUpgradeLevel(production.Upgrade);
        if (level == 0)
        {
            return;
        }

        double gain = GetProductionRate(production, level) * deltaTime;
        double drain = production.DrainPerLevel * level * deltaTime;

        // 재료가 있어야 돌아가는 항목은 남은 재료로 낼 수 있는 비율만큼만 생산
        if (production.StopsWithoutDrain && drain > 0d)
        {
            gain *= Math.Min(1d, GetAmount(production.Drain) / drain);
        }

        // 생산하는 동안만 붙는 패널티는 실제로 늘거나 줄어드는 비율만큼만 적용
        if (production.DrainsOnlyWhileProducing)
        {
            drain *= GetProducingRatio(production.Output, gain);
        }

        CollectChange(production.Output, gain);
        CollectChange(production.Drain, -drain);

        // 저절로 얻은 코드도 기술 부채를 쌓음
        if (production.Output == ResourceType.Code)
        {
            CollectChange(ResourceType.TechnicalDebt, GetDebtFromCode(gain));
        }
    }

    // 업그레이드가 level일 때 막히지 않으면 낼 수 있는 초당 생산량을 구한다
    public double GetProductionRate(ProductionBalance production, int level)
    {
        double rate = production.OutputPerLevel * level * GetScale(production.OutputScaling);

        // 코드 생산에만 learn 배율과 생산량 배율 적용
        return production.Output == ResourceType.Code
            ? rate * KnowledgeCodeMultiplier * ProductionMultiplier
            : rate;
    }

    // 늘어나는 양(양수)과 줄어드는 양(음수)을 버퍼에 나눠 담는다
    private void CollectChange(ResourceType type, double amount)
    {
        if (amount >= 0d)
        {
            _gains[(int)type] += amount;
        }
        else
        {
            _drains[(int)type] -= amount;
        }
    }

    // 바꾸려는 양 중에서 한계치나 0에 막히지 않고 실제로 바뀌는 비율(0~1)을 구한다
    private double GetProducingRatio(ResourceType type, double change)
    {
        if (change == 0d)
        {
            return 0d;
        }

        // 늘어날 때는 한계치까지, 줄어들 때는 0까지 남은 양
        double room = change > 0d ? GetLimit(type) - GetAmount(type) : GetAmount(type);
        return Math.Min(1d, Math.Max(0d, room) / Math.Abs(change));
    }

    // 생산량에 추가로 곱하는 현재 수치를 구한다
    private double GetScale(ProductionScaling scaling)
    {
        return scaling switch
        {
            ProductionScaling.None => 1d,
            ProductionScaling.SquareRootOfFans => Math.Sqrt(GetAmount(ResourceType.Fans)),
            ProductionScaling.MarketingPower => GetAmount(ResourceType.MarketingPower),
            ProductionScaling.Engine => GetAmount(ResourceType.Engine),
            _ => throw new ArgumentOutOfRangeException(nameof(scaling), scaling, "처리하지 않은 생산 기준입니다."),
        };
    }

    // 얻은 코드만큼 쌓일 기술 부채를 구한다(리팩터링을 배우기 전에는 0)
    private double GetDebtFromCode(double code)
    {
        return HasKnowledge(KnowledgeType.Refactoring)
            ? code / GetLimit(ResourceType.Code) * _balance.DebtPerCodeLimit
            : 0d;
    }

    // 타이핑을 쉰 시간이 기준을 넘으면 넘은 만큼 몰입을 줄인다
    private void DecayFlow(double deltaTime)
    {
        // 이번에 흐른 시간 중 기준을 넘은 부분만 계산
        _idleSeconds += deltaTime;
        double decaySeconds = Math.Min(deltaTime, _idleSeconds - _balance.FlowIdleSeconds);
        if (decaySeconds <= 0d)
        {
            return;
        }

        double decay = _balance.FlowDecayPerSecond * GetReductionMultiplier(UpgradeType.NoiseCancelingHeadphones);
        Flow = Math.Max(0d, Flow - decay * decaySeconds);
    }

    // 재화를 늘리고 줄인 뒤 0과 한계치 사이로 맞추고, 버려지지 않은 증가량을 돌려준다
    private double ApplyChange(ResourceType type, double gain, double drain)
    {
        double limit = GetLimit(type);
        double previous = GetAmount(type);
        double next = previous + gain - drain;

        // 한계치를 넘는 양은 버림
        double wasted = Math.Max(0d, next - limit);
        double gained = Math.Max(0d, gain - wasted);
        _amounts[(int)type] = Math.Max(0d, Math.Min(next, limit));

        // 누적 코드에는 실제로 얻은 양만 더함
        if (type == ResourceType.Code)
        {
            TotalCode += gained;
        }

        UpdateLimitState(type);
        if (_amounts[(int)type] != previous)
        {
            ResourceChanged?.Invoke(type);
        }

        return gained;
    }

    // 한계치에 닿은 상태를 갱신하고 새로 닿았으면 알린다
    private void UpdateLimitState(ResourceType type)
    {
        bool wasAtLimit = _isAtLimit[(int)type];
        bool isAtLimit = GetAmount(type) >= GetLimit(type);
        _isAtLimit[(int)type] = isAtLimit;

        // 기술 부채와 카페인은 저장 공간이 아니므로 한계치 경고를 하지 않음
        bool isStorage = type != ResourceType.TechnicalDebt && type != ResourceType.Caffeine;
        if (isAtLimit && !wasAtLimit && isStorage)
        {
            LimitReached?.Invoke(type);
        }
    }

    // 배웠으면 지식의 효과 배율, 아니면 1을 돌려준다
    public double GetKnowledgeMultiplier(KnowledgeType type)
    {
        return HasKnowledge(type) ? _knowledge[type].Effect : 1d;
    }

    // 레벨마다 곱해지는 감소 효과의 배율을 구한다(예: 15% 감소 2레벨 = 0.85 × 0.85)
    public double GetReductionMultiplier(UpgradeType type)
    {
        return Math.Pow(1d - _upgrades[type].EffectPerLevel, GetUpgradeLevel(type));
    }

    // 레벨마다 더해지는 효과의 합을 구한다
    public double GetLevelEffect(UpgradeType type)
    {
        return GetUpgradeLevel(type) * _upgrades[type].EffectPerLevel;
    }

    // 레벨마다 더해지는 패널티의 합을 구한다
    public double GetLevelPenalty(UpgradeType type)
    {
        return GetUpgradeLevel(type) * _upgrades[type].PenaltyPerLevel;
    }

    // 샀으면 포맷 업그레이드의 생산량 배율, 아니면 1을 돌려준다
    private double GetFormatMultiplier(FormatUpgradeType type)
    {
        return HasFormatUpgrade(type) ? _formatUpgrades[type].Effect : 1d;
    }

    // 밸런스 목록을 종류로 찾는 표에 넣고, 빠지거나 겹친 항목이 있으면 바로 알린다
    private static void FillTable<TKey, TItem>(
        Dictionary<TKey, TItem> table, IReadOnlyList<TItem> items, Func<TItem, TKey> getKey) where TKey : struct, Enum
    {
        foreach (TItem item in items)
        {
            if (!table.TryAdd(getKey(item), item))
            {
                throw new InvalidOperationException($"밸런스 데이터에 {typeof(TKey).Name}.{getKey(item)}이(가) 겹칩니다.");
            }
        }

        foreach (TKey key in Enum.GetValues(typeof(TKey)))
        {
            if (!table.ContainsKey(key))
            {
                throw new InvalidOperationException($"밸런스 데이터에 {typeof(TKey).Name}.{key}이(가) 없습니다.");
            }
        }
    }
}
