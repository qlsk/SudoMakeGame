using System;
using UnityEngine;

// 재부팅 업그레이드 하나의 비용과 보너스
[Serializable]
public class RebootUpgradeBalance
{
    // 재부팅 업그레이드 종류
    [SerializeField] private RebootUpgradeType _type;

    // 비용(권한 조각)
    [SerializeField] private int _cost;

    // 보너스 수치(ls -a와 unzip은 생산량에 곱하는 배율, grep은 할루시네이션 확률)
    [SerializeField] private double _effect;

    public RebootUpgradeType Type => _type;
    public int Cost => _cost;
    public double Effect => _effect;
}
