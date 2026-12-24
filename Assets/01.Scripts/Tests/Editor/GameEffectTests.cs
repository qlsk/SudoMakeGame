using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 크리티컬, 빌드 완료, 배포, 구매가 일어났을 때만 연출을 알리는지 확인하는 테스트
public class GameEffectTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private List<GameEffect> _effects;

    [SetUp]
    public void SetUp()
    {
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _effects = new List<GameEffect>();
        _state.EffectOccurred += _effects.Add;
    }

    [Test]
    public void WriteCode_RaisesOnlyOnCritical()
    {
        _state.WriteCode();
        Assert.That(_effects, Is.Empty);

        // 확률 50%에서 크리티컬이 터진 만큼만 알림
        _state.RaiseSkill(SkillType.Intuition, 5);
        int criticals = 0;
        for (int i = 0; i < 100; i++)
        {
            criticals += _state.WriteCode().IsCritical ? 1 : 0;
        }

        Assert.That(criticals, Is.GreaterThan(0));
        Assert.That(_effects, Is.EqualTo(Enumerable.Repeat(GameEffect.Critical, criticals)));
    }

    [Test]
    public void Build_RaisesWhenCompletedButNotWhenCanceled()
    {
        GameScaleBalance scale = _state.Balance.Scales[0];
        _state.Add(ResourceType.Code, scale.RequiredCode * 2);
        BuildJob.TryStart(_state, scale, out BuildJob canceled);
        canceled.Cancel();
        BuildJob.TryStart(_state, scale, out BuildJob job);
        Assert.That(_effects, Is.Empty);
        job.Advance(job.Seconds);
        Assert.That(_effects, Is.EqualTo(new[] { GameEffect.BuildComplete }));

        // 크리티컬이 터지면 완료 대신 크리티컬만 알림
        _state.RaiseSkill(SkillType.CompilerOptimization, 5);
        bool isCritical = false;
        for (int i = 0; i < 300 && !isCritical; i++)
        {
            _effects.Clear();
            _state.Add(ResourceType.Code, scale.RequiredCode);
            BuildJob.TryStart(_state, scale, out BuildJob next);
            next.Advance(next.Seconds);
            isCritical = next.Result.IsCritical;
        }

        Assert.That(_effects, Is.EqualTo(new[] { GameEffect.BuildCritical }));
    }

    [Test]
    public void Release_RaisesOnlyWithPackages()
    {
        ReleaseResult.TryRelease(_state, out _);
        Assert.That(_effects, Is.Empty);
        _state.Add(ResourceType.Package, 1d);
        ReleaseResult.TryRelease(_state, out _);
        Assert.That(_effects, Is.EqualTo(new[] { GameEffect.Release }));
    }

    [Test]
    public void Purchase_RaisesOnlyWhenBought()
    {
        SkillShop shop = new(_state);
        SkillBalance skill = _state.GetSkill(SkillType.BasicProgramming);
        shop.TryBuy(skill);
        Assert.That(_effects, Is.Empty);
        _state.Add(ResourceType.Code, 100d);
        Assert.That(shop.TryBuy(skill), Is.True);
        Assert.That(_effects, Is.EqualTo(new[] { GameEffect.Purchase }));
    }
}
