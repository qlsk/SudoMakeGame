using System;
using System.Collections.Generic;
using UnityEngine;

// 스킬 하나의 이름, 여는 조건, 비용, 레벨당 효과
[Serializable]
public class SkillBalance
{
    // 스킬 종류
    [SerializeField] private SkillType _type;

    // 화면에 보일 이름
    [SerializeField] private string _displayName;

    // 앞 스킬이 있는지 여부(맨 처음 스킬만 없음)와 앞 스킬, 앞 스킬에 필요한 레벨
    [SerializeField] private bool _hasPrerequisite;
    [SerializeField] private SkillType _prerequisite;
    [SerializeField] private int _requiredLevel;

    // 살 때 필요한 누적 팬(쓰지는 않음, 이정표가 아니면 0)
    [SerializeField] private double _requiredFans;

    // 첫 레벨 비용
    [SerializeField] private ResourceAmount _cost;

    // 첫 레벨에 함께 내는 다른 재화(재화 하나만 쓰는 스킬은 비어 있음)
    [SerializeField] private ResourceAmount[] _extraCosts = Array.Empty<ResourceAmount>();

    // 레벨마다 모든 비용에 곱하는 값
    [SerializeField] private double _costGrowth;

    // 최대 레벨
    [SerializeField][Min(1)] private int _maxLevel = 1;

    // 레벨당 효과(비율, 배율, 초처럼 스킬마다 뜻이 다름. 해금만 하는 스킬은 0)
    [SerializeField] private double _effectPerLevel;

    public SkillType Type => _type;
    public string DisplayName => _displayName;
    public bool HasPrerequisite => _hasPrerequisite;
    public SkillType Prerequisite => _prerequisite;
    public int RequiredLevel => _requiredLevel;
    public double RequiredFans => _requiredFans;
    public ResourceAmount Cost => _cost;
    public IReadOnlyList<ResourceAmount> ExtraCosts => _extraCosts;
    public double CostGrowth => _costGrowth;
    public int MaxLevel => _maxLevel;
    public double EffectPerLevel => _effectPerLevel;
}
