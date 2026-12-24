using System;
using System.Collections.Generic;
using System.Linq;

// 재화와 스킬 레벨을 보관하고 밸런스 데이터로 현재 수치를 계산하는 클래스(공식은 GDD 8.2)
public class GameState
{
    // 0.5 - 0.4처럼 소수 계산에서 생기는 오차로 구매가 막히지 않게 하는 허용치
    private const double CostTolerance = 1e-9;

    // 몰입 연출의 단계 수
    private const int FlowStages = 4;

    // 재화별 배열의 크기
    private static readonly int ResourceCount = Enum.GetValues(typeof(ResourceType)).Length;

    // 키당 코드를 몇 배로 키우는 이정표 스킬
    private static readonly SkillType[] Milestones =
    {
        SkillType.FileSystem,
        SkillType.Compression,
        SkillType.RegularExpression,
    };

    // 구매, 배포처럼 바로 저장해야 하는 일이 생겼을 때 알림
    public event Action CheckpointReached;

    // 재화의 양이 바뀌었을 때 알림(화면을 매 프레임 비교하지 않고 바뀔 때만 다시 그림)
    public event Action<ResourceType> ResourceChanged;

    // 크리티컬, 빌드 완료, 배포, 구매처럼 연출이 필요한 일이 생겼을 때 알림
    public event Action<GameEffect> EffectOccurred;

    // 종류로 밸런스 수치를 찾는 표
    private readonly BalanceData _balance;
    private readonly Dictionary<ResourceType, ResourceBalance> _resources = new();
    private readonly Dictionary<SkillType, SkillBalance> _skills = new();

    // 크리티컬과 버그가 생기는 확률에 씀
    private readonly Random _random;

    // 재화별 현재 양(ResourceType 순서)과 스킬 레벨
    private readonly double[] _amounts = new double[ResourceCount];
    private readonly Dictionary<SkillType, int> _skillLevels = new();

    // 마지막 타이핑 뒤로 흐른 시간(초)
    private double _idleSeconds;

    // 마지막 자동 완성 뒤로 code에서 친 키 수
    private int _autoCompletionKeys;

    // 몰입이 가득한 채로 code에서 친 키 수(몰입이 줄어도 남음)
    private int _flowBurstKeys;

    // 리팩터링 배율이 붙는 남은 시간(초)
    private double _refactoringSeconds;

    // 계산에 쓰는 밸런스 수치
    public BalanceData Balance => _balance;

    // README.txt를 읽었는지 여부(code의 해금 조건)
    public bool HasReadReadme { get; private set; }

    // stats를 실행했는지 여부(build의 해금 조건)
    public bool HasRunStats { get; private set; }

    // 끝낸 빌드와 배포 횟수(해금 조건이자 엔딩 통계)
    public int BuildCount { get; private set; }
    public int ReleaseCount { get; private set; }

    // 배포하고 남은 패키지를 바로 다시 배포하지 못하게 막았는지 여부(다음 빌드가 끝나면 풀림)
    public bool IsReleaseLocked { get; private set; }

    // 직접 타이핑한 키 수(엔딩 통계)
    public long TotalKeystrokes { get; private set; }

    // 지금까지 얻은 코드(써도 줄지 않음)
    public double TotalCode { get; private set; }

    // 직접 타이핑하는 동안 쌓이는 몰입
    public double Flow { get; private set; }

    // 고치면 코드를 받는 버그 목록
    public BugTracker Bugs { get; }

    // 버그를 대신 고치는 자동 디버깅
    private readonly AutoDebugger _autoDebugger;

    // debug에서 고치던 버그를 다른 화면에서 친 키로도 고치는 멀티태스킹
    public SideFixer SideFixer { get; }

    // 배포한 뒤 키를 칠 때마다 팬을 주는 방송
    public LiveStream LiveStream { get; }

    // 진행 중인 빌드(없으면 null, 한 번에 하나만 할 수 있음)
    public BuildJob CurrentBuild { get; private set; }

    // CI를 배웠을 때 다음 빌드를 자동으로 시작할지 여부(build에서 켜고 끔)
    public bool IsCiEnabled { get; private set; } = true;

    // 세이브마다 다른 관리자 암호와 단서
    public AdminSecret Secret { get; }

    // 모든 키가 크리티컬이 되는 몰입 폭발의 남은 시간(초)
    public double FlowBurstSeconds { get; private set; }
    public bool IsFlowBursting => FlowBurstSeconds > 0d;

    // 스킬로 정해지는 키 1번의 코드(몰입처럼 잠깐 붙는 배율은 뺌)
    public double BaseCode =>
        (_balance.BaseCodePerKey + GetSkillEffect(SkillType.BasicProgramming))
        * (1d + GetSkillEffect(SkillType.AdvancedProgramming))
        * MilestoneMultiplier;

    // 배운 이정표 스킬의 배율을 모두 곱한 값
    public double MilestoneMultiplier
    {
        get
        {
            double multiplier = 1d;
            foreach (SkillType milestone in Milestones)
            {
                multiplier *= HasSkill(milestone) ? _skills[milestone].EffectPerLevel : 1d;
            }

            return multiplier;
        }
    }

    // 몰입이 찬 만큼 키당 코드에 붙는 배율
    public double FlowMultiplier =>
        1d + Flow / _balance.MaxFlow * (_balance.MaxFlowBonus + GetSkillEffect(SkillType.DeepWork));

    // 버그를 고친 뒤 잠깐 붙는 리팩터링 배율
    public double RefactoringMultiplier =>
        _refactoringSeconds > 0d ? 1d + GetSkillEffect(SkillType.Refactoring) : 1d;

    // 몰입 폭발 동안 붙는 무아지경 배율
    public double TranceMultiplier => IsFlowBursting ? 1d + GetSkillEffect(SkillType.Trance) : 1d;

    // 키 1번에 얻는 코드(크리티컬은 뺀 값)
    public double CodePerKey => BaseCode * FlowMultiplier * RefactoringMultiplier * TranceMultiplier;

    // 코드 크리티컬의 확률과 데미지, 데미지를 키운 만큼 커지는 연출의 세기(0~1), 확률까지 반영한 평균 배율
    public double CodeCriticalChance => GetSkillEffect(SkillType.Intuition);
    public double CodeCriticalDamage => _balance.BaseCriticalDamage + GetSkillEffect(SkillType.OpenSourceLibrary);
    public float CodeCriticalStrength => GetLevelRatio(SkillType.OpenSourceLibrary);
    public double CodeCriticalAverage => 1d + CodeCriticalChance * (CodeCriticalDamage - 1d);

    // 몰입이 가득한지 여부(페어 프로그래밍과 몰입 폭발의 조건)
    public bool IsFlowFull => Flow >= _balance.MaxFlow;

    // 몰입이 찬 만큼 올라가는 연출 단계(25, 50, 75, 100에서 1~4)
    public int FlowStage => (int)(Flow / _balance.MaxFlow * FlowStages + CostTolerance);

    // 몰입이 가득한 동안 AI의 타수에 붙는 페어 프로그래밍 배율
    public double PairMultiplier => IsFlowFull ? 1d + GetSkillEffect(SkillType.PairProgramming) : 1d;

    // AI가 대신 치는 초당 키 수와 그것으로 얻는 초당 코드(몰입 배율과 크리티컬은 받지 않음)
    public double AutoKeysPerSecond => GetSkillEffect(SkillType.ArtificialIntelligence) * PairMultiplier;
    public double CodePerSecond => AutoKeysPerSecond * BaseCode;

    // 자동 디버깅이 버그를 고치는 초당 키 수
    public double AutoFixKeysPerSecond => GetSkillEffect(SkillType.AutoDebugging);

    // 멀티태스킹으로 code나 build의 키 1번이 버그에 더해지는 키 수
    public double SideFixKeysPerKey => GetSkillEffect(SkillType.Multitasking);

    // 버그 보상에 곱하는 QA 배율(1레벨은 debug만 열고 2레벨부터 늘어남)
    public double BugRewardMultiplier =>
        1d + Math.Max(0, GetSkillLevel(SkillType.QualityAssurance) - 1)
            * _skills[SkillType.QualityAssurance].EffectPerLevel;

    // 빌드로 얻는 패키지의 획득량 배율
    public double PackageAmountMultiplier => 1d + GetSkillEffect(SkillType.BuildScript);

    // 배포한 패키지 중 멀티 플랫폼으로 남는 비율
    public double PackageKeepRate => GetSkillEffect(SkillType.MultiPlatform);

    // 빌드가 끝날 때 한 번 판정하는 크리티컬의 확률과 데미지, 데미지를 키운 만큼 커지는 연출의 세기(0~1)
    public double BuildCriticalChance => GetSkillEffect(SkillType.CompilerOptimization);
    public double BuildCriticalDamage => _balance.BaseCriticalDamage + GetSkillEffect(SkillType.GoldMaster);

    public float BuildCriticalStrength => GetLevelRatio(SkillType.GoldMaster);

    // CPU 레벨마다 곱해지는 빌드 시간 배율
    public double BuildTimeMultiplier =>
        Math.Pow(1d - _skills[SkillType.Cpu].EffectPerLevel, GetSkillLevel(SkillType.Cpu));

    // 판매액에 곱하는 스토어 배율과 누적 팬 배율, 팬 획득에 곱하는 마케팅 배율
    public double SalesMultiplier => 1d + GetSkillEffect(SkillType.StoreListing);
    public double FanRevenueMultiplier =>
        1d + Math.Sqrt(GetAmount(ResourceType.Fans)) / _balance.FanRevenueDivisor;
    public double MarketingMultiplier => 1d + GetSkillEffect(SkillType.Marketing);

    // 라이브 방송 중에 키 1번으로 더 얻는 팬의 비율(배포로 얻은 팬 기준)
    public double LiveStreamFanRate => GetSkillEffect(SkillType.LiveStream);

    // 띄울 수 있는 pane 수
    public int PaneCapacity => GetPaneCapacity(GetSkillLevel(SkillType.Tmux));

    // 클릭으로 활성 pane을 바꾸고 휠로 스크롤할 수 있는지 여부
    public bool HasMouse => HasSkill(SkillType.Mouse);

    // random은 크리티컬과 버그가 생기는 확률에 쓴다(테스트에서 결과를 고정할 때만 넣음)
    public GameState(BalanceData balance, Random random = null)
    {
        _balance = balance;
        _random = random ?? new Random();
        Bugs = new BugTracker(balance, _random);
        LiveStream = new LiveStream(this);
        _autoDebugger = new AutoDebugger(this);
        SideFixer = new SideFixer(this);

        // 암호는 따로 만들어 버그와 크리티컬의 무작위 순서를 바꾸지 않음
        Secret = AdminSecret.Create(balance, new Random());

        // 밸런스 데이터를 종류로 찾을 수 있게 정리
        FillTable(_resources, balance.Resources, item => item.Type);
        FillTable(_skills, balance.Skills, item => item.Type);
    }

    // 재화의 현재 양을 돌려준다
    public double GetAmount(ResourceType type)
    {
        return _amounts[(int)type];
    }

    // 재화의 이름이 담긴 밸런스 데이터를 돌려준다
    public ResourceBalance GetResource(ResourceType type)
    {
        return _resources[type];
    }

    // 스킬의 비용과 효과가 담긴 밸런스 데이터를 돌려준다
    public SkillBalance GetSkill(SkillType type)
    {
        return _skills[type];
    }

    // 재화를 얻는다
    public void Add(ResourceType type, double amount)
    {
        if (amount < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "재화를 줄일 때는 TrySpend를 씁니다.");
        }

        if (type == ResourceType.Code)
        {
            TotalCode += amount;
        }

        SetAmount(type, GetAmount(type) + amount);
    }

    // 비용을 낼 수 있는지 확인한다
    public bool CanAfford(ResourceAmount cost)
    {
        return GetAmount(cost.Type) - cost.Amount >= -CostTolerance;
    }

    // 비용을 낼 수 있을 때만 차감한다
    public bool TrySpend(ResourceAmount cost)
    {
        if (!CanAfford(cost))
        {
            return false;
        }

        // 소수 오차로 0보다 작아지지 않게 맞춤
        SetAmount(cost.Type, Math.Max(0d, GetAmount(cost.Type) - cost.Amount));
        return true;
    }

    // 냈던 비용을 돌려준다(새로 얻은 것이 아니므로 누적 코드에는 더하지 않음)
    public void Refund(ResourceAmount cost)
    {
        SetAmount(cost.Type, GetAmount(cost.Type) + cost.Amount);
    }

    public int GetSkillLevel(SkillType type)
    {
        return _skillLevels.TryGetValue(type, out int level) ? level : 0;
    }

    public bool HasSkill(SkillType type)
    {
        return GetSkillLevel(type) > 0;
    }

    // tmux가 tmuxLevel일 때 띄울 수 있는 pane 수를 구한다(QA를 배웠으면 더 늘어남)
    public int GetPaneCapacity(int tmuxLevel)
    {
        int bonus = HasSkill(SkillType.QualityAssurance) ? _balance.QualityAssurancePanes : 0;
        int panes = _balance.BasePanes + bonus + (int)(tmuxLevel * _skills[SkillType.Tmux].EffectPerLevel);
        return Math.Min(panes, _balance.MaxPanes);
    }

    // 스킬 레벨을 1 올린다(비용은 부르는 쪽에서 냄)
    public void AddSkillLevel(SkillType type)
    {
        _skillLevels[type] = GetSkillLevel(type) + 1;
        MarkCheckpoint();
    }

    // 바로 저장해야 하는 일이 생겼다고 알린다
    public void MarkCheckpoint()
    {
        CheckpointReached?.Invoke();
    }

    // 연출이 필요한 일이 생겼다고 알린다
    public void RaiseEffect(GameEffect effect)
    {
        EffectOccurred?.Invoke(effect);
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

    // 시작한 빌드를 진행 중인 빌드로 둔다(비용은 부르는 쪽에서 냄)
    public void SetBuild(BuildJob job)
    {
        CurrentBuild = job;
    }

    // 끝났거나 중단한 빌드를 비운다(이미 빠진 빌드면 false)
    public bool RemoveBuild(BuildJob job)
    {
        if (CurrentBuild != job)
        {
            return false;
        }

        CurrentBuild = null;
        return true;
    }

    // CI를 켜거나 끈다
    public void ToggleCi()
    {
        IsCiEnabled = !IsCiEnabled;
        MarkCheckpoint();
    }

    // 빌드를 하나 끝냈다고 기록하고, 남은 패키지도 다시 배포할 수 있게 한다
    public void RecordBuild()
    {
        BuildCount++;
        IsReleaseLocked = false;
    }

    // 배포를 한 번 했다고 기록한다(패키지가 남았으면 다음 빌드까지 배포를 막음)
    public void RecordRelease(bool hasKeptPackages = false)
    {
        ReleaseCount++;
        IsReleaseLocked = hasKeptPackages;
        MarkCheckpoint();
    }

    // 끝난 빌드에 크리티컬이 터졌는지 판정한다
    public bool RollBuildCritical()
    {
        return Roll(BuildCriticalChance);
    }

    // code에서 키 1번만큼 코드를 쓰고 얻은 코드를 돌려준다
    public CodeGain WriteCode()
    {
        // 지금 배율로 코드를 얻은 뒤 몰입을 채움
        bool isCritical = IsFlowBursting || Roll(CodeCriticalChance);
        double amount = CodePerKey * (isCritical ? CodeCriticalDamage : 1d);
        double bonus = CountAutoCompletion() ? CodePerKey * GetSkillEffect(SkillType.AutoCompletion) : 0d;
        Add(ResourceType.Code, amount + bonus);
        CountFlowBurst();
        RecordKeystroke();

        // 크리티컬이 터지면 핫 리로드 레벨만큼 진행 중인 빌드를 앞당김
        if (isCritical && HasSkill(SkillType.HotReload))
        {
            CurrentBuild?.Advance(GetSkillEffect(SkillType.HotReload));
        }

        if (isCritical)
        {
            RaiseEffect(GameEffect.Critical);
        }

        // 버그는 QA를 배운 뒤부터 생김
        if (HasSkill(SkillType.QualityAssurance))
        {
            Bugs.RollTyping();
        }

        SideFixer.Type();
        return new CodeGain(amount, isCritical, bonus);
    }

    // 버그를 고쳐 리팩터링 시간을 처음부터 다시 센다
    public void StartRefactoring()
    {
        if (HasSkill(SkillType.Refactoring))
        {
            _refactoringSeconds = _balance.RefactoringSeconds;
        }
    }

    // 키 1번을 기록하고 몰입과 방송의 팬을 채운다(code, build, debug가 함께 씀)
    public void RecordKeystroke()
    {
        TotalKeystrokes++;
        _idleSeconds = 0d;
        Flow = Math.Min(_balance.MaxFlow, Flow + _balance.FlowPerKey);
        LiveStream.Type();
    }

    // 흐른 시간만큼 자동 타이핑, 자동 디버깅, 몰입 감소, 잠깐 붙는 배율, 방송, 진행 중인 빌드를 적용한다
    public void Tick(double deltaTime)
    {
        if (deltaTime <= 0d)
        {
            return;
        }

        double autoCode = CodePerSecond * deltaTime;
        if (autoCode > 0d)
        {
            Add(ResourceType.Code, autoCode);
        }

        _autoDebugger.Tick(deltaTime);
        DecayFlow(deltaTime);
        _refactoringSeconds = Math.Max(0d, _refactoringSeconds - deltaTime);
        FlowBurstSeconds = Math.Max(0d, FlowBurstSeconds - deltaTime);
        LiveStream.Tick(deltaTime);
        CurrentBuild?.Advance(deltaTime);
    }

    // 저장할 진행을 담아 돌려준다(진행 중인 빌드는 저장하지 않음. 몰입, 잠깐 붙는 배율, 방송은 타이핑하는 동안만 유지되므로 저장하지 않음)
    public SaveData Capture()
    {
        SaveData data = new()
        {
            HasReadReadme = HasReadReadme,
            HasRunStats = HasRunStats,
            SkillLevels = new Dictionary<SkillType, int>(_skillLevels),
            TotalCode = TotalCode,
            BuildCount = BuildCount,
            ReleaseCount = ReleaseCount,
            IsReleaseLocked = IsReleaseLocked,
            TotalKeystrokes = TotalKeystrokes,
            Bugs = Bugs.Capture(),
            IsCiEnabled = IsCiEnabled,
            AdminPassword = Secret.Password,
            ZipPassword = Secret.ZipPassword,
            HasExtractedNote = Secret.HasExtractedNote,
        };

        foreach (ResourceBalance resource in _balance.Resources)
        {
            data.Amounts[resource.Type] = GetAmount(resource.Type);
        }

        // 다시 켜면 빌드가 없으므로 이미 낸 코드를 돌려받은 것으로 저장
        if (CurrentBuild != null)
        {
            ResourceAmount cost = BuildJob.GetCost(CurrentBuild.Scale);
            data.Amounts[cost.Type] += cost.Amount;
        }

        return data;
    }

    // 저장한 진행으로 바꾼다
    public void Restore(SaveData data)
    {
        // 기록을 되살리고 타이핑 상태는 처음으로 되돌림
        HasReadReadme = data.HasReadReadme;
        HasRunStats = data.HasRunStats;
        TotalCode = data.TotalCode;
        BuildCount = data.BuildCount;
        ReleaseCount = data.ReleaseCount;
        IsReleaseLocked = data.IsReleaseLocked;
        TotalKeystrokes = data.TotalKeystrokes;
        IsCiEnabled = data.IsCiEnabled;
        Flow = 0d;
        _idleSeconds = 0d;
        _autoCompletionKeys = 0;
        _flowBurstKeys = 0;
        _refactoringSeconds = 0d;
        FlowBurstSeconds = 0d;
        LiveStream.Stop();
        _autoDebugger.Reset();
        SideFixer.Reset();

        // 스킬을 되살림
        _skillLevels.Clear();
        foreach (KeyValuePair<SkillType, int> skill in data.SkillLevels)
        {
            _skillLevels[skill.Key] = skill.Value;
        }

        // 저장에 없는 재화는 0으로 둠
        foreach (ResourceBalance resource in _balance.Resources)
        {
            data.Amounts.TryGetValue(resource.Type, out double amount);
            SetAmount(resource.Type, amount);
        }

        // 빌드는 이어서 하지 않음(예전 저장에 남은 빌드는 낸 코드를 돌려줌)
        CurrentBuild = null;
        if (data.Build != null)
        {
            Refund(BuildJob.GetCost(_balance.Scales.First(item => item.Scale == data.Build.Scale)));
        }

        // 버그와 암호, 단서를 이어받음
        Bugs.Restore(data.Bugs);
        Secret.Restore(data.AdminPassword, data.ZipPassword, data.HasExtractedNote);
    }

    // 스킬 레벨만큼 더해지는 효과의 합을 구한다
    private double GetSkillEffect(SkillType type)
    {
        return GetSkillLevel(type) * _skills[type].EffectPerLevel;
    }

    // 스킬을 최대 레벨까지 얼마나 올렸는지 구한다(0~1)
    private float GetLevelRatio(SkillType type)
    {
        return (float)GetSkillLevel(type) / _skills[type].MaxLevel;
    }

    // 확률에 맞게 성공했는지 판정한다(확률이 0이면 무작위 순서를 쓰지 않음)
    private bool Roll(double chance)
    {
        return chance > 0d && _random.NextDouble() < chance;
    }

    // 자동 완성에 필요한 타수를 세고, 이번 키로 채웠는지 확인한다
    private bool CountAutoCompletion()
    {
        if (!HasSkill(SkillType.AutoCompletion) || ++_autoCompletionKeys < _balance.AutoCompletionKeys)
        {
            return false;
        }

        _autoCompletionKeys = 0;
        return true;
    }

    // 몰입이 가득할 때 친 키를 세고, 다 채우면 몰입 폭발을 시작한다(폭발 중에 채우면 시간을 처음부터 다시 셈)
    private void CountFlowBurst()
    {
        if (!HasSkill(SkillType.FlowBurst) || !IsFlowFull || ++_flowBurstKeys < _balance.FlowBurstKeys)
        {
            return;
        }

        _flowBurstKeys = 0;
        FlowBurstSeconds = GetSkillEffect(SkillType.FlowBurst);
    }

    // 타이핑을 쉰 시간이 기준을 넘으면 넘은 만큼 몰입을 줄인다
    private void DecayFlow(double deltaTime)
    {
        // 이번에 흐른 시간 중 기준을 넘은 부분만 계산
        _idleSeconds += deltaTime;
        double decaySeconds = Math.Min(deltaTime, _idleSeconds - _balance.FlowIdleSeconds);
        if (decaySeconds > 0d)
        {
            Flow = Math.Max(0d, Flow - _balance.FlowDecayPerSecond * decaySeconds);
        }
    }

    // 재화의 양을 바꾸고 달라졌으면 알린다
    private void SetAmount(ResourceType type, double amount)
    {
        if (_amounts[(int)type] != amount)
        {
            _amounts[(int)type] = amount;
            ResourceChanged?.Invoke(type);
        }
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

        foreach (TKey key in Enum.GetValues(typeof(TKey)).Cast<TKey>())
        {
            if (!table.ContainsKey(key))
            {
                throw new InvalidOperationException($"밸런스 데이터에 {typeof(TKey).Name}.{key}이(가) 없습니다.");
            }
        }
    }
}
