using System.Collections.Generic;

// learn과 upgrade에서 비용과 부족한 재화를 보일 글자로 만드는 클래스
public class CostText
{
    // 살 수 없는 항목과 부족한 재화의 색
    public const string DimColor = "#6E7681";
    public const string ShortageColor = "#F85149";

    // 비용 사이에 넣는 구분 글자
    public const string Separator = " + ";

    private readonly GameState _state;

    public CostText(GameState state)
    {
        _state = state;
    }

    // 비용을 재화별 조각으로 만든다(살 수 없으면 흐리게, 부족한 재화는 빨간색)
    public List<ColoredText> CreateCosts(IReadOnlyList<ResourceAmount> costs)
    {
        bool canAfford = _state.CanAfford(costs);
        List<ColoredText> parts = new();
        foreach (ResourceAmount cost in costs)
        {
            string color = canAfford ? string.Empty : _state.CanAfford(cost) ? DimColor : ShortageColor;
            parts.Add(new ColoredText(ResourceText.FormatCost(_state.GetResource(cost.Type), cost.Amount), color));
        }

        return parts;
    }

    // 모자란 재화의 이름을 쉼표로 이어 돌려준다
    public string GetShortage(IReadOnlyList<ResourceAmount> costs)
    {
        List<string> names = new();
        foreach (ResourceAmount cost in costs)
        {
            if (!_state.CanAfford(cost))
            {
                names.Add(_state.GetResource(cost.Type).DisplayName);
            }
        }

        return string.Join(", ", names);
    }

    // 비용이 한계치보다 큰 재화의 이름을 쉼표로 이어 돌려준다
    public string GetOverLimit(IReadOnlyList<ResourceAmount> costs)
    {
        List<string> names = new();
        foreach (ResourceAmount cost in costs)
        {
            if (_state.ExceedsLimit(cost))
            {
                names.Add(_state.GetResource(cost.Type).DisplayName);
            }
        }

        return string.Join(", ", names);
    }
}
