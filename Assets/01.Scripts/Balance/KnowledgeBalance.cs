using System;
using System.Collections.Generic;
using UnityEngine;

// 지식 하나의 선행 조건, 비용, 효과
[Serializable]
public class KnowledgeBalance
{
    // 지식 종류
    [SerializeField] private KnowledgeType _type;

    // 먼저 배워야 하는 지식
    [SerializeField] private KnowledgeType[] _prerequisites;

    // 배우는 비용
    [SerializeField] private ResourceAmount[] _costs;

    // 효과 수치(배율 또는 늘어나는 양, 해금만 하는 지식은 0)
    [SerializeField] private double _effect;

    public KnowledgeType Type => _type;
    public IReadOnlyList<KnowledgeType> Prerequisites => _prerequisites;
    public IReadOnlyList<ResourceAmount> Costs => _costs;
    public double Effect => _effect;
}
