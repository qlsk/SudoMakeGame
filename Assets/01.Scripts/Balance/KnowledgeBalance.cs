using System;
using System.Collections.Generic;
using UnityEngine;

// 지식 하나의 이름과 문구, 선행 조건, 비용, 효과
[Serializable]
public class KnowledgeBalance
{
    // 지식 종류
    [SerializeField] private KnowledgeType _type;

    // 화면에 보일 이름
    [SerializeField] private string _displayName;

    // 효과 문구({value} 같은 표시는 KnowledgeText가 효과 수치로 바꿈, 해금만 하는 지식은 비움)
    [SerializeField] private string _effectText;

    // 업그레이드 말고 해금되는 것(프로그램이나 명령어, 없으면 비움). 업그레이드는 해금 조건에서 찾아 자동으로 표시
    [SerializeField] private string _unlockText;

    // 먼저 배워야 하는 지식
    [SerializeField] private KnowledgeType[] _prerequisites;

    // 배우는 비용
    [SerializeField] private ResourceAmount[] _costs;

    // 효과 수치(배율 또는 늘어나는 양, 해금만 하는 지식은 0)
    [SerializeField] private double _effect;

    public KnowledgeType Type => _type;
    public string DisplayName => _displayName;
    public string EffectText => _effectText;
    public string UnlockText => _unlockText;
    public IReadOnlyList<KnowledgeType> Prerequisites => _prerequisites;
    public IReadOnlyList<ResourceAmount> Costs => _costs;
    public double Effect => _effect;
}
