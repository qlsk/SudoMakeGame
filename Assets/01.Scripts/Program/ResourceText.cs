using System.Globalization;

// 재화와 능력치의 양을 이름과 함께 화면에 보일 글자로 바꾸는 클래스
public static class ResourceText
{
    // 가진 양을 이름과 함께 표시한다(예: 코딩력 1.32)
    public static string FormatAmount(ResourceBalance resource, double amount)
    {
        return $"{resource.DisplayName} {TerminalFormat.Number(amount, resource.Decimals)}";
    }

    // 비용을 이름과 함께 표시한다(예: 코드 3,000)
    public static string FormatCost(ResourceBalance resource, double amount)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0} {1:#,0.##}", resource.DisplayName, amount);
    }

    // 받은 양을 이름과 함께 표시한다(예: 노하우 +3)
    public static string FormatReward(ResourceBalance resource, double amount)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0} +{1:#,0.##}", resource.DisplayName, amount);
    }
}
