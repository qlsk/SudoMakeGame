using System.Globalization;

// 재화와 능력치의 양을 이름과 함께 화면에 보일 글자로 바꾸는 클래스
public static class ResourceText
{
    // 가진 양을 이름과 함께 표시한다(예: 코딩력 1.32)
    public static string FormatAmount(ResourceBalance resource, double amount)
    {
        return $"{resource.DisplayName} {TerminalFormat.Number(amount, resource.Decimals)}";
    }

    // 비용을 이름과 함께 표시한다(예: 코드 3.00k, 줄일 때는 올려서 실제보다 적어 보이지 않게 함)
    public static string FormatCost(ResourceBalance resource, double amount)
    {
        return $"{resource.DisplayName} {TerminalFormat.Compact(amount, roundUp: true)}";
    }

    // 받은 양을 이름과 함께 표시한다(예: 노하우 +3)
    public static string FormatReward(ResourceBalance resource, double amount)
    {
        return $"{resource.DisplayName} +{TerminalFormat.Compact(amount)}";
    }
}
