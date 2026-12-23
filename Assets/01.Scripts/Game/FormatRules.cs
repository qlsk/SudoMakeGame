using System;
using System.Collections.Generic;

// 포맷 조건과 권한 조각을 계산하고 포맷을 실행하는 클래스(규칙은 GDD 3.9, 8.7)
public class FormatRules
{
    // 소수 오차로 권한 조각이 1개 줄지 않게 하는 허용치
    private const double RoundingTolerance = 1e-9;

    private readonly GameState _state;

    // 이번 포맷에 필요한 누적 팬(정해진 차례를 넘으면 마지막 값)
    public double RequiredFans
    {
        get
        {
            IReadOnlyList<double> fans = _state.Balance.FormatRequiredFans;
            return fans[Math.Min(_state.FormatCount, fans.Count - 1)];
        }
    }

    // 조건을 채우기까지 남은 팬
    public double MissingFans => Math.Max(0d, RequiredFans - _state.GetAmount(ResourceType.Fans));

    public bool CanFormat => MissingFans <= 0d;

    public FormatRules(GameState state)
    {
        _state = state;
    }

    // 지금 포맷하면 받을 권한 조각을 구한다(조건을 채우지 못했으면 0)
    public int GetFragments()
    {
        if (!CanFormat)
        {
            return 0;
        }

        // 필요한 팬의 3배가 될 때마다 1개씩 늘어남
        double ratio = _state.GetAmount(ResourceType.Fans) / RequiredFans;
        double bonus = Math.Log(ratio) / Math.Log(_state.Balance.FragmentFanGrowth);
        return _state.Balance.BaseFragments + (int)Math.Floor(bonus + RoundingTolerance);
    }

    // 포맷하고 받은 권한 조각을 알려 준다(조건을 채우지 못했으면 아무것도 하지 않고 false)
    public bool TryFormat(out int fragments)
    {
        fragments = GetFragments();
        if (!CanFormat)
        {
            return false;
        }

        _state.Format();
        _state.Add(ResourceType.PermissionFragment, fragments);
        return true;
    }
}
