using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

// enum에 추가한 항목마다 밸런스 데이터, 이름, 문구, 해금 조건이 빠짐없이 있는지 확인하는 테스트
public class BalanceTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private BalanceData _balance;
    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        _balance = AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath);
        _state = new GameState(_balance);
    }

    [Test]
    public void EveryType_HasExactlyOneBalance()
    {
        AssertCoversAll(_balance.Resources.Select(item => item.Type));
        AssertCoversAll(_balance.Knowledge.Select(item => item.Type));
        AssertCoversAll(_balance.Upgrades.Select(item => item.Type));
        AssertCoversAll(_balance.Scales.Select(item => item.Scale));
        AssertCoversAll(_balance.BugSeverities.Select(item => item.Severity));
        AssertCoversAll(_balance.RebootUpgrades.Select(item => item.Type));
    }

    [Test]
    public void EveryType_HasUniqueName()
    {
        AssertUniqueNames(_balance.Resources.Select(item => item.DisplayName));
        AssertUniqueNames(_balance.Knowledge.Select(item => item.DisplayName));
        AssertUniqueNames(_balance.Upgrades.Select(item => item.DisplayName));
    }

    [Test]
    public void EveryKnowledge_HasEffectText()
    {
        foreach (KnowledgeBalance knowledge in _balance.Knowledge)
        {
            string effect = KnowledgeText.GetEffect(knowledge, _balance);
            Assert.That(effect, Is.Not.Empty.And.Not.Contain("{"), knowledge.Type.ToString());
        }
    }

    [Test]
    public void EveryUpgrade_HasGainAndPenaltyText()
    {
        // 패널티는 없는 항목이 있어 비어 있어도 되고, 값으로 바뀌지 않은 {표시}가 남으면 안 됨
        UpgradeText text = new(_state);
        foreach (UpgradeBalance upgrade in _balance.Upgrades)
        {
            string name = upgrade.Type.ToString();
            Assert.That(text.GetGain(upgrade), Is.Not.Empty.And.Not.Contain("{"), name);
            Assert.That(text.GetPenalty(upgrade), Does.Not.Contain("{"), name);
        }
    }

    [Test]
    public void EveryUpgrade_AppearsOnceInShop()
    {
        // 레벨이 0이면 해금된 모든 업그레이드에 번호가 붙음
        UnlockEverything();
        UpgradeScreen screen = new(_state);
        screen.Build(145, string.Empty, new List<string>());
        AssertCoversAll(screen.Choices.Select(upgrade => upgrade.Type));
    }

    [Test]
    public void EveryResource_CanBeUnlocked()
    {
        UnlockEverything();
        UnlockRules rules = new(_state);
        foreach (ResourceType type in Enum.GetValues(typeof(ResourceType)))
        {
            Assert.That(rules.IsResourceUnlocked(type), Is.True, type.ToString());
        }
    }

    // 모든 지식과 카페인, 재부팅까지 해금한 상태로 만든다
    private void UnlockEverything()
    {
        _state.MarkReadmeRead();
        _state.RecordBuild();
        _state.RecordRelease();
        foreach (KnowledgeBalance knowledge in _balance.Knowledge)
        {
            _state.AddKnowledge(knowledge.Type);
        }

        // 한계치를 넘어서도 누적 코드가 쌓이도록 쓰면서 얻음
        ResourceAmount[] code = { new(ResourceType.Code, 500d) };
        while (!_state.IsCaffeineUnlocked)
        {
            _state.Add(ResourceType.Code, 500d);
            _state.TrySpend(code);
        }

        _state.Add(ResourceType.Fans, _balance.RebootRequiredFans[0]);
    }

    // enum의 모든 값이 빠지거나 겹치지 않고 한 번씩 있는지 확인한다
    private static void AssertCoversAll<T>(IEnumerable<T> actual) where T : Enum
    {
        Assert.That(actual, Is.EquivalentTo(Enum.GetValues(typeof(T)).Cast<T>()), typeof(T).Name);
    }

    // 이름이 비어 있지 않고 서로 다른지 확인한다
    private static void AssertUniqueNames(IEnumerable<string> names)
    {
        Assert.That(names, Has.None.Null.And.None.Empty);
        Assert.That(names, Is.Unique);
    }
}
