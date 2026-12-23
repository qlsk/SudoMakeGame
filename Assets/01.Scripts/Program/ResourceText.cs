using System;
using System.Globalization;

// 비용에 쓰는 재화와 능력치의 이름과 양을 화면에 보일 글자로 바꾸는 클래스
public static class ResourceText
{
    // 화면에 보일 이름을 돌려준다
    public static string GetName(ResourceType type)
    {
        return type switch
        {
            ResourceType.Code => "코드",
            ResourceType.Package => "패키지",
            ResourceType.Money => "돈",
            ResourceType.Fans => "팬",
            ResourceType.Asset => "에셋",
            ResourceType.Idea => "아이디어",
            ResourceType.PermissionFragment => "권한 조각",
            ResourceType.CodingPower => "코딩력",
            ResourceType.PlanningPower => "기획력",
            ResourceType.MarketingPower => "홍보력",
            ResourceType.KnowHow => "노하우",
            ResourceType.Reputation => "평판",
            ResourceType.Module => "모듈",
            ResourceType.Wishlist => "위시리스트",
            ResourceType.TestCase => "테스트 케이스",
            ResourceType.PlayData => "데이터",
            ResourceType.Research => "연구",
            ResourceType.Engine => "엔진",
            ResourceType.TechnicalDebt => "기술 부채",
            ResourceType.Caffeine => "카페인",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "이름이 없는 재화입니다."),
        };
    }

    // 가진 양을 이름과 함께 표시한다(예: 코딩력 1.32)
    public static string FormatAmount(ResourceType type, double amount)
    {
        // 큰 수로 쌓이는 재화는 정수, 조금씩 쌓이는 재화는 소수까지 표시
        int decimals = type switch
        {
            ResourceType.Code or ResourceType.Money or ResourceType.Fans or ResourceType.Package => 0,
            ResourceType.CodingPower => 2,
            _ => 1,
        };
        return $"{GetName(type)} {TerminalFormat.Number(amount, decimals)}";
    }

    // 비용을 이름과 함께 표시한다(예: 코드 3,000)
    public static string FormatCost(ResourceAmount cost)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0} {1:#,0.##}", GetName(cost.Type), cost.Amount);
    }
}
