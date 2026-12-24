using System;
using UnityEngine;

// 버그 심각도 하나의 비율과 수정 보상
[Serializable]
public class BugSeverityBalance
{
    // 심각도
    [SerializeField] private BugSeverity _severity;

    // 생길 비율(0~1)
    [SerializeField] private double _ratio;

    // 수정에 필요한 타이핑 수
    [SerializeField] private double _fixAmount;

    // 고쳤을 때 받는 코드(키당 코드의 배수)
    [SerializeField] private double _rewardKeys;

    public BugSeverity Severity => _severity;
    public double Ratio => _ratio;
    public double FixAmount => _fixAmount;
    public double RewardKeys => _rewardKeys;
}
