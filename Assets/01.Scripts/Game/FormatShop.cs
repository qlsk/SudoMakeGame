using System.Collections.Generic;

// 포맷 업그레이드를 정해진 순서대로 권한 조각으로 사게 하는 클래스(규칙은 GDD 3.9, 8.7)
public class FormatShop
{
    private readonly GameState _state;

    // 다음에 살 업그레이드(모두 샀으면 null)
    public FormatUpgradeBalance Next
    {
        get
        {
            foreach (FormatUpgradeBalance upgrade in _state.Balance.FormatUpgrades)
            {
                if (!_state.HasFormatUpgrade(upgrade.Type))
                {
                    return upgrade;
                }
            }

            return null;
        }
    }

    public FormatShop(GameState state)
    {
        _state = state;
    }

    // 업그레이드가 열리기까지 남은 포맷 횟수를 구한다(포맷할 때마다 순서대로 하나씩 열림)
    public int GetMissingFormats(FormatUpgradeBalance upgrade)
    {
        IReadOnlyList<FormatUpgradeBalance> upgrades = _state.Balance.FormatUpgrades;
        int index = 0;
        while (upgrades[index] != upgrade)
        {
            index++;
        }

        int missing = index + 1 - _state.FormatCount;
        return missing > 0 ? missing : 0;
    }

    // 권한 조각이 충분한지 확인한다
    public bool CanAfford(FormatUpgradeBalance upgrade)
    {
        return _state.CanAfford(GetCost(upgrade));
    }

    // 다음 업그레이드를 산다(열리지 않았거나 권한 조각이 모자라면 아무것도 내지 않고 false)
    public bool TryBuyNext()
    {
        FormatUpgradeBalance upgrade = Next;
        if (upgrade == null || GetMissingFormats(upgrade) > 0 || !_state.TrySpend(new[] { GetCost(upgrade) }))
        {
            return false;
        }

        _state.AddFormatUpgrade(upgrade.Type);
        return true;
    }

    private static ResourceAmount GetCost(FormatUpgradeBalance upgrade)
    {
        return new ResourceAmount(ResourceType.PermissionFragment, upgrade.Cost);
    }
}
