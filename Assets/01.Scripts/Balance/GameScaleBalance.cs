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

    // 해금에 필요한 누적 팬
    [SerializeField] private int _requiredFans;

    public GameScale Scale => _scale;
    public int RequiredCode => _requiredCode;
    public double BuildSeconds => _buildSeconds;
    public int BasePackages => _basePackages;
    public int RequiredFans => _requiredFans;
}
