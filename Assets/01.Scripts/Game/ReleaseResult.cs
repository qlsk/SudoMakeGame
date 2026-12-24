using System;

// 가진 패키지를 한 번에 모두 배포하고 그 결과를 담는 클래스(공식은 GDD 8.2)
// 배포하지 않고 지금 배포하면 받을 값만 계산할 수도 있음(release 화면의 미리보기)
public class ReleaseResult
{
    // 소수 오차로 남는 패키지가 1개 줄지 않게 하는 허용치
    private const double RoundingTolerance = 1e-6;

    // 배포한 패키지
    public int Packages { get; }

    // 배포하고도 남는 패키지(멀티 플랫폼, 소수는 버림)
    public int KeptPackages { get; }

    // 얻은 돈과 팬
    public double Revenue { get; }
    public double Fans { get; }

    // 상태는 바꾸지 않고 packages개를 배포했을 때의 값만 계산한다(팬 배율은 배포하기 전 팬으로 계산)
    private ReleaseResult(GameState state, int packages)
    {
        Packages = packages;
        KeptPackages = (int)Math.Floor(packages * state.PackageKeepRate + RoundingTolerance);
        Revenue = packages * state.Balance.MoneyPerPackage * state.SalesMultiplier * state.FanRevenueMultiplier;
        Fans = packages * state.Balance.FansPerPackage * state.MarketingMultiplier;
    }

    // 가진 패키지를 모두 배포한다(1개도 없거나 남은 패키지가 다음 빌드를 기다리면 아무것도 하지 않고 false)
    public static bool TryRelease(GameState state, out ReleaseResult result)
    {
        int packages = (int)state.GetAmount(ResourceType.Package);
        result = packages > 0 && !state.IsReleaseLocked ? new ReleaseResult(state, packages) : null;
        result?.Apply(state);
        return result != null;
    }

    // 지금 가진 패키지를 모두 배포하면 받을 값을 계산한다(상태는 바꾸지 않음)
    public static ReleaseResult Preview(GameState state)
    {
        return new ReleaseResult(state, (int)state.GetAmount(ResourceType.Package));
    }

    // 계산한 대로 남는 것을 뺀 패키지를 내고 돈과 팬을 받는다
    private void Apply(GameState state)
    {
        state.TrySpend(new ResourceAmount(ResourceType.Package, Packages - KeptPackages));
        state.Add(ResourceType.Money, Revenue);
        state.Add(ResourceType.Fans, Fans);
        state.LiveStream.Start(Fans);
        state.RecordRelease(KeptPackages > 0);
        state.RaiseEffect(GameEffect.Release);
    }
}
