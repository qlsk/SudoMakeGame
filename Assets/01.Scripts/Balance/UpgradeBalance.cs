using System;
using System.Collections.Generic;
using UnityEngine;

// 업그레이드 하나의 비용과 레벨당 효과(초당 생산과 한계치 상승은 따로 둠)
[Serializable]
public class UpgradeBalance
{
    // 업그레이드 종류
    [SerializeField] private UpgradeType _type;

    // 속한 단계(분류용, 해금에는 영향 없음)
    [SerializeField] private GamePhase _phase;

    // 목록에 나타나는 조건
    [SerializeField] private UpgradeUnlockCondition _unlockCondition;

    // 조건이 지식 습득일 때 배워야 하는 지식
    [SerializeField] private KnowledgeType _unlockKnowledge;

    // 첫 레벨 비용
    [SerializeField] private ResourceAmount[] _costs;

    // 레벨마다 비용에 곱하는 값(능력치 비용은 오르지 않음)
    [SerializeField] private double _costGrowth;

    // 최대 레벨(제한이 없으면 0)
    [SerializeField] private int _maxLevel;

    // 레벨당 효과(감소 효과는 줄어드는 비율, 초당 생산이나 한계치 상승뿐이면 0)
    [SerializeField] private double _effectPerLevel;

    // 레벨당 패널티(늘어나는 비율이나 양, 초당 감소뿐이거나 없으면 0)
    [SerializeField] private double _penaltyPerLevel;

    public UpgradeType Type => _type;
    public GamePhase Phase => _phase;
    public UpgradeUnlockCondition UnlockCondition => _unlockCondition;
    public KnowledgeType UnlockKnowledge => _unlockKnowledge;
    public IReadOnlyList<ResourceAmount> Costs => _costs;
    public double CostGrowth => _costGrowth;
    public int MaxLevel => _maxLevel;
    public double EffectPerLevel => _effectPerLevel;
    public double PenaltyPerLevel => _penaltyPerLevel;
}
