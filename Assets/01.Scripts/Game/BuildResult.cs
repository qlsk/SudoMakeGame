using System;

// 규모와 지금 스킬로 빌드하면 나오는 패키지 수와 계산에 쓴 배율을 담는 클래스(공식은 GDD 8.2)
public class BuildResult
{
    // 소수 오차로 반올림 결과가 1만큼 달라지지 않게 하는 허용치
    private const double RoundingTolerance = 1e-6;

    public GameScaleBalance Scale { get; }

    // 기본 생산 개수에 곱한 획득량, 획득률, 크리티컬 배율
    public double AmountMultiplier { get; }
    public double RateMultiplier { get; }
    public double CriticalMultiplier { get; }

    // 크리티컬이 터졌는지 여부
    public bool IsCritical { get; }

    // 얻는 패키지
    public int Packages { get; }

    public BuildResult(GameState state, GameScaleBalance scale, bool isCritical = false)
    {
        Scale = scale;
        AmountMultiplier = state.PackageAmountMultiplier;
        RateMultiplier = state.PackageRateMultiplier;
        IsCritical = isCritical;
        CriticalMultiplier = isCritical ? state.BuildCriticalDamage : 1d;

        // 0.5는 올리고 최소 1개
        double packages = scale.BasePackages * AmountMultiplier * RateMultiplier * CriticalMultiplier;
        Packages = Math.Max(1, (int)Math.Floor(packages + 0.5d + RoundingTolerance));
    }
}
