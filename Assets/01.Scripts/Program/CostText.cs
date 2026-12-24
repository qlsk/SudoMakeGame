// 비용과 보유량을 화면에 보일 글자로 만드는 클래스
public static class CostText
{
    // 살 수 없는 항목과 부족한 재화의 색
    public const string DimColor = "#6E7681";
    public const string ShortageColor = "#F85149";

    // 비용을 보유량과 함께 표시한다(예: 패키지 256 (보유 310), 모자라면 빨간색)
    public static string Format(GameState state, ResourceAmount cost)
    {
        // 비용은 올리고 보유량은 버려서 살 수 있는 것처럼 보이지 않게 함
        string text = $"{state.GetResource(cost.Type).DisplayName} {TerminalFormat.Compact(cost.Amount, roundUp: true)}"
            + $" (보유 {TerminalFormat.Number(state.GetAmount(cost.Type))})";
        return state.CanAfford(cost) ? text : ScreenFrame.Colorize(text, ShortageColor);
    }
}
