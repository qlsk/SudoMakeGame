using System;
using UnityEngine;

// 이정표 하나의 달성 조건과 보너스
[Serializable]
public class MilestoneBalance
{
    // 이정표 종류
    [SerializeField] private MilestoneType _type;

    // 필요한 누적 팬
    [SerializeField] private double _requiredFans;

    // 보너스 수치(파일 시스템과 압축은 생산량에 곱하는 배율, 정규표현식은 할루시네이션 확률)
    [SerializeField] private double _effect;

    public MilestoneType Type => _type;
    public double RequiredFans => _requiredFans;
    public double Effect => _effect;
}
