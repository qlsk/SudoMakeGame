using System;
using UnityEngine;

// 업그레이드 레벨마다 붙는 초당 생산과 초당 패널티
[Serializable]
public class ProductionBalance
{
    // 레벨을 쌓는 업그레이드
    [SerializeField] private UpgradeType _upgrade;

    // 매초 늘어나는 재화(생산이 없으면 쓰지 않음)
    [SerializeField] private ResourceType _output;

    // 레벨당 초당 생산량(생산이 없으면 0, 코드 리뷰처럼 줄이는 효과면 음수)
    [SerializeField] private double _outputPerLevel;

    // 생산량에 추가로 곱하는 현재 수치
    [SerializeField] private ProductionScaling _outputScaling;

    // 매초 줄어드는 재화(패널티)
    [SerializeField] private ResourceType _drain;

    // 레벨당 초당 감소량(패널티가 없으면 0, 기술 부채가 늘어나는 패널티면 음수)
    [SerializeField] private double _drainPerLevel;

    // 생산하는 동안에만 패널티를 붙일지 여부(한계치에 닿거나 더 줄일 것이 없으면 멈춤)
    [SerializeField] private bool _drainsOnlyWhileProducing;

    // 줄어드는 재화가 0이면 이득도 함께 멈출지 여부
    [SerializeField] private bool _stopsWithoutDrain;

    public UpgradeType Upgrade => _upgrade;
    public ResourceType Output => _output;
    public double OutputPerLevel => _outputPerLevel;
    public ProductionScaling OutputScaling => _outputScaling;
    public ResourceType Drain => _drain;
    public double DrainPerLevel => _drainPerLevel;
    public bool DrainsOnlyWhileProducing => _drainsOnlyWhileProducing;
    public bool StopsWithoutDrain => _stopsWithoutDrain;
}
