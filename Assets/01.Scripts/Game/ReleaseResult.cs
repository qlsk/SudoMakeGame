using System;

// 가진 패키지를 한 번에 모두 배포하고 그 결과를 담는 클래스(공식은 GDD 8.2)
// TODO: debug를 만들면 wontfix로 넘긴 버그의 심각도와 릴리스 노트 레벨에 따라 다음 배포의 팬 획득 줄이기
public class ReleaseResult
{
    // 배포한 패키지와 짝지어 쓴 위시리스트
    public int Packages { get; }
    public int Wishlists { get; }

    // 얻은 돈과 팬
    public double Revenue { get; }
    public double Fans { get; }

    // 배포하기 전과 후의 평판
    public double PreviousReputation { get; }
    public double CurrentReputation { get; }

    private ReleaseResult(GameState state, int packages)
    {
        // 패키지 1개당 위시리스트 1개를 짝지음
        Packages = packages;
        Wishlists = Math.Min(packages, (int)state.GetAmount(ResourceType.Wishlist));

        // 돈과 팬은 모두 배포하기 전 팬, 평판, 데이터로 계산
        Revenue = GetPackageRevenue(state) * (Packages + Wishlists * (1d + state.GetLevelEffect(UpgradeType.SaleEvent)));
        Fans = GetPackageFans(state) * (Packages + Wishlists);
        PreviousReputation = state.GetAmount(ResourceType.Reputation);

        // 패키지와 위시리스트를 내고 돈과 팬을 받음
        state.TrySpend(new[]
        {
            new ResourceAmount(ResourceType.Package, Packages),
            new ResourceAmount(ResourceType.Wishlist, Wishlists),
        });
        state.Add(ResourceType.Money, Revenue);
        state.Add(ResourceType.Fans, Fans);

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
        return result != null;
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
