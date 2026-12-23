using System;
using System.Collections.Generic;
using UnityEngine;

// 업그레이드 하나의 이름과 문구, 해금 조건, 비용, 레벨당 효과(초당 생산과 한계치 상승은 따로 둠)
[Serializable]
public class UpgradeBalance
{
    // 업그레이드 종류
    [SerializeField] private UpgradeType _type;

    // 화면에 보일 이름
    [SerializeField] private string _displayName;

    // 상점 표에서 들어갈 상자(상자 안에서는 데이터에 적힌 순서대로 표시)
    [SerializeField] private UpgradeSection _section;

    // 이득과 패널티 문구({percent} 같은 표시는 UpgradeText가 현재 레벨의 값으로 바꿈, 생산과 한계치는 자동으로 만들므로 비움)
    [SerializeField] private string _gainText;
    [SerializeField] private string _penaltyText;

    // 목록에 나타나는 조건
    [SerializeField] private UnlockCondition _unlockCondition;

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
    public string DisplayName => _displayName;
    public UpgradeSection Section => _section;
    public string GainText => _gainText;
    public string PenaltyText => _penaltyText;
    public UnlockCondition UnlockCondition => _unlockCondition;
    public KnowledgeType UnlockKnowledge => _unlockKnowledge;
    public IReadOnlyList<ResourceAmount> Costs => _costs;
    public double CostGrowth => _costGrowth;
    public int MaxLevel => _maxLevel;
    public double EffectPerLevel => _effectPerLevel;
    public double PenaltyPerLevel => _penaltyPerLevel;
}
