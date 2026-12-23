using System;
using UnityEngine;

// 재화 하나의 이름과 표시 방법, 해금 조건, 시작 값, 한계치
[Serializable]
public class ResourceBalance
{
    // 재화 종류
    [SerializeField] private ResourceType _type;

    // 화면에 보일 이름
    [SerializeField] private string _displayName;

    // 칸이 좁은 stats에서 대신 쓸 짧은 이름(이름을 그대로 쓰면 비움)
    [SerializeField] private string _shortName;

    // 가진 양을 표시할 소수 자릿수(큰 수로 쌓이면 0)
    [SerializeField] private int _decimals;

    // stats에서 보일 상자
    [SerializeField] private StatsSection _statsSection;

    // 화면에 나타나는 조건
    [SerializeField] private UnlockCondition _unlockCondition;

    // 조건이 지식 습득일 때 배워야 하는 지식
    [SerializeField] private KnowledgeType _unlockKnowledge;

    // 시작 값
    [SerializeField] private double _startAmount;

    // 비용으로 쓴 뒤 남아 있어야 하는 최소값(코딩력이 0이 되어 막히는 것을 방지)
    [SerializeField] private double _minimumAfterSpending;

    // 한계치가 있는지 여부(돈, 팬, 노하우, 권한 조각은 없음)
    [SerializeField] private bool _hasLimit;

    // 기본 한계치
    [SerializeField] private double _baseLimit;

    // 한계치를 올리는 업그레이드(기술 부채, 카페인처럼 올릴 수 없으면 아래 두 값을 1과 0으로 둠)
    [SerializeField] private UpgradeType _limitUpgrade;

    // 레벨마다 한계치에 곱하는 값(곱하지 않으면 1)
    [SerializeField] private double _limitMultiplierPerLevel;

    // 레벨마다 한계치에 더하는 값(더하지 않으면 0)
    [SerializeField] private double _limitBonusPerLevel;

    public ResourceType Type => _type;
    public string DisplayName => _displayName;
    public string ShortName => string.IsNullOrEmpty(_shortName) ? _displayName : _shortName;
    public int Decimals => _decimals;
    public StatsSection StatsSection => _statsSection;
    public UnlockCondition UnlockCondition => _unlockCondition;
    public KnowledgeType UnlockKnowledge => _unlockKnowledge;
    public double StartAmount => _startAmount;
    public double MinimumAfterSpending => _minimumAfterSpending;
    public bool HasLimit => _hasLimit;
    public double BaseLimit => _baseLimit;
    public UpgradeType LimitUpgrade => _limitUpgrade;
    public double LimitMultiplierPerLevel => _limitMultiplierPerLevel;
    public double LimitBonusPerLevel => _limitBonusPerLevel;
}
