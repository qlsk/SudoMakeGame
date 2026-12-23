using System;
using System.Collections.Generic;
using UnityEngine;

// 버그 심각도 하나의 비율, 영향, 수정 보상
[Serializable]
public class BugSeverityBalance
{
    // 심각도
    [SerializeField] private BugSeverity _severity;

    // 생길 비율(0~1)
    [SerializeField] private double _ratio;

    // 개당 품질 감소
    [SerializeField] private double _qualityPenalty;

    // 개당 빌드 시간 증가 비율
    [SerializeField] private double _buildTimePenalty;

    // 하나라도 있으면 생산 개수에 곱하는 값(영향이 없으면 1)
    [SerializeField] private double _packageMultiplier;

    // 수정에 필요한 진행량
    [SerializeField] private double _fixAmount;

    // 고쳤을 때 돌려받는 코드(키당 코드의 배수, 없으면 0)
    [SerializeField] private double _fixCodeKeys;

    // 고쳤을 때 받는 보상(품질 복구만이면 비움)
    [SerializeField] private ResourceAmount[] _fixRewards;

    // wontfix로 넘겼을 때 개당 다음 배포의 팬 감소 비율
    [SerializeField] private double _wontfixFanPenalty;

    public BugSeverity Severity => _severity;
    public double Ratio => _ratio;
    public double QualityPenalty => _qualityPenalty;
    public double BuildTimePenalty => _buildTimePenalty;
    public double PackageMultiplier => _packageMultiplier;
    public double FixAmount => _fixAmount;
    public double FixCodeKeys => _fixCodeKeys;
    public IReadOnlyList<ResourceAmount> FixRewards => _fixRewards;
    public double WontfixFanPenalty => _wontfixFanPenalty;
}
