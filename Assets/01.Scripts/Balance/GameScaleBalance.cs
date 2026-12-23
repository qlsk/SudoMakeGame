using System;
using UnityEngine;

// 게임 규모 하나의 빌드 조건과 결과
[Serializable]
public class GameScaleBalance
{
    // 게임 규모
    [SerializeField] private GameScale _scale;

    // 필요한 코드
    [SerializeField] private int _requiredCode;

    // 빌드 시간(초)
    [SerializeField] private double _buildSeconds;

    // 기본 생산 개수
    [SerializeField] private int _basePackages;

    // 빌드를 끝내면 얻는 노하우
    [SerializeField] private double _knowHow;

    // 품질 1당 출시 대기 평판
    [SerializeField] private double _reputationPerQuality;

    // 해금에 필요한 누적 팬
    [SerializeField] private int _requiredFans;

    // QA 지식이 필요한지 여부
    [SerializeField] private bool _requiresQualityAssurance;

    public GameScale Scale => _scale;
    public int RequiredCode => _requiredCode;
    public double BuildSeconds => _buildSeconds;
    public int BasePackages => _basePackages;
    public double KnowHow => _knowHow;
    public double ReputationPerQuality => _reputationPerQuality;
    public int RequiredFans => _requiredFans;
    public bool RequiresQualityAssurance => _requiresQualityAssurance;
}
