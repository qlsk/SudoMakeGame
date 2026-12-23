using System;
using UnityEngine;

// 재화 하나의 시작 값과 한계치
[Serializable]
public class ResourceBalance
{
    // 재화 종류
    [SerializeField] private ResourceType _type;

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
    public double StartAmount => _startAmount;
    public double MinimumAfterSpending => _minimumAfterSpending;
    public bool HasLimit => _hasLimit;
    public double BaseLimit => _baseLimit;
    public UpgradeType LimitUpgrade => _limitUpgrade;
    public double LimitMultiplierPerLevel => _limitMultiplierPerLevel;
    public double LimitBonusPerLevel => _limitBonusPerLevel;
}
