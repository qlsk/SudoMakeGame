using System;

// 가진 패키지를 한 번에 모두 배포하고 그 결과를 담는 클래스(공식은 GDD 8.2)
// 배포하지 않고 지금 배포하면 받을 값만 계산할 수도 있음(release 화면의 미리보기)
public class ReleaseResult
{
    // 배포한 패키지와 짝지어 쓴 위시리스트
    public int Packages { get; }
    public int Wishlists { get; }

    // 얻은 돈과 팬
    public double Revenue { get; }
    public double Fans { get; }

    // wontfix로 넘긴 버그 때문에 팬에 곱한 배율(없으면 1)
    public double WontfixMultiplier { get; }

    // 배포하기 전과 후의 평판
    public double PreviousReputation { get; }
    public double CurrentReputation { get; private set; }

    // 상태는 바꾸지 않고 packages개를 배포했을 때의 값만 계산한다
    private ReleaseResult(GameState state, int packages)
    {
        // 패키지 1개당 위시리스트 1개를 짝지음
        Packages = packages;
        Wishlists = Math.Min(packages, (int)state.GetAmount(ResourceType.Wishlist));

        // 돈과 팬은 모두 배포하기 전 팬, 평판, 데이터로 계산
        Revenue = GetPackageRevenue(state) * (Packages + Wishlists * (1d + state.GetLevelEffect(UpgradeType.SaleEvent)));
        WontfixMultiplier = state.WontfixFanMultiplier;
        Fans = GetPackageFans(state) * (Packages + Wishlists) * WontfixMultiplier;
        PreviousReputation = state.GetAmount(ResourceType.Reputation);
        CurrentReputation = PreviousReputation;
    }

    // 계산한 대로 패키지와 위시리스트를 내고 돈, 팬, 평판을 받는다
    private void Apply(GameState state)
    {
        // 패키지와 위시리스트를 내고 돈과 팬을 받음
        state.TrySpend(new[]
        {
            new ResourceAmount(ResourceType.Package, Packages),
            new ResourceAmount(ResourceType.Wishlist, Wishlists),
        });
        state.Add(ResourceType.Money, Revenue);
        state.Add(ResourceType.Fans, Fans);

        // wontfix는 배포 한 번에만 영향을 줌
        state.Bugs.ClearWontfixes();

        // 출시 대기 평판은 팬을 계산한 뒤에 받고, 위시리스트를 썼으면 잦은 세일만큼 깎임
        state.ReceivePendingReputation(Wishlists > 0 ? state.GetLevelPenalty(UpgradeType.SaleEvent) : 0d);
        CurrentReputation = state.GetAmount(ResourceType.Reputation);
        state.RecordRelease();
    }

    // 가진 패키지를 모두 배포한다(1개도 없으면 아무것도 하지 않고 false)
    public static bool TryRelease(GameState state, out ReleaseResult result)
    {
        int packages = (int)state.GetAmount(ResourceType.Package);
        result = packages > 0 ? new ReleaseResult(state, packages) : null;
        result?.Apply(state);
        return result != null;
    }

    // 지금 가진 패키지를 모두 배포하면 받을 값을 계산한다(상태는 바꾸지 않음)
    public static ReleaseResult Preview(GameState state)
    {
        return new ReleaseResult(state, (int)state.GetAmount(ResourceType.Package));
    }

    // 패키지 1개를 팔아 얻는 돈을 구한다
    private static double GetPackageRevenue(GameState state)
    {
        // A/B 테스트는 데이터가 0이면 효과가 멈춤
        BalanceData balance = state.Balance;
        double abTest = state.GetAmount(ResourceType.PlayData) > 0d ? state.GetLevelEffect(UpgradeType.AbTest) : 0d;
        return balance.MoneyPerPackage
            * state.MarketingMultiplier
            * state.GetKnowledgeMultiplier(KnowledgeType.Network)
            * (1d + abTest)
            * (1d + state.GetLevelEffect(UpgradeType.Patent))
            * (1d + Math.Sqrt(state.GetAmount(ResourceType.Fans)) / balance.FanRevenueDivisor);
    }

    // 패키지 1개로 얻는 팬을 구한다
    private static double GetPackageFans(GameState state)
    {
        BalanceData balance = state.Balance;
        return balance.FansPerPackage
            * state.MarketingMultiplier
            * (1d + state.GetAmount(ResourceType.Reputation) / balance.ReputationPerBonus)
            * state.GetKnowledgeMultiplier(KnowledgeType.CommunityManagement);
    }
}
