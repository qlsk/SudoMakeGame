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
        AssertCoversAll(_balance.Skills.Select(item => item.Type));
        AssertCoversAll(_balance.Scales.Select(item => item.Scale));
        AssertCoversAll(_balance.BugSeverities.Select(item => item.Severity));
    }

    [Test]
    public void EveryType_HasUniqueName()
    {
        AssertUniqueNames(_balance.Resources.Select(item => item.DisplayName));
        AssertUniqueNames(_balance.Skills.Select(item => item.DisplayName));
    }

    [Test]
    public void EveryResource_HasUnlockRule()
    {
        UnlockRules rules = new(_state);
        foreach (ResourceBalance resource in _balance.Resources)
        {
            Assert.DoesNotThrow(() => rules.IsResourceUnlocked(resource.Type), resource.Type.ToString());
        }
    }

    [Test]
    public void EverySkill_IsReachableFromFirstSkill()
    {
        // 앞 스킬이 없는 스킬은 하나뿐이고, 나머지는 앞 스킬이 목록에서 먼저 나오며 필요한 레벨까지 올릴 수 있음
        Assert.That(_balance.Skills.Count(skill => !skill.HasPrerequisite), Is.EqualTo(1));
        HashSet<SkillType> seen = new();
        foreach (SkillBalance skill in _balance.Skills)
        {
            if (skill.HasPrerequisite)
            {
                Assert.That(seen, Has.Member(skill.Prerequisite), skill.Type.ToString());
                int maxLevel = _state.GetSkill(skill.Prerequisite).MaxLevel;
                Assert.That(skill.RequiredLevel, Is.InRange(1, maxLevel), skill.Type.ToString());
            }

            seen.Add(skill.Type);
        }
    }

    [Test]
    public void EverySkill_HasEffectTextAtEveryLevel()
    {
        SkillText text = new(_state);
        foreach (SkillBalance skill in _balance.Skills)
        {
            for (int level = 0; level <= skill.MaxLevel; level++)
            {
                _state.RaiseSkill(skill.Type, level);
                Assert.That(text.GetEffect(skill), Is.Not.Empty.And.Not.Contain("{"), skill.Type.ToString());
            }
        }
    }

    [Test]
    public void BugSeverityRatios_SumToOne()
    {
        Assert.That(_balance.BugSeverities.Sum(item => item.Ratio), Is.EqualTo(1d).Within(1e-9));
    }

    private static void AssertCoversAll<T>(IEnumerable<T> types) where T : struct, Enum
    {
        Assert.That(types, Is.EquivalentTo(Enum.GetValues(typeof(T))));
    }

    private static void AssertUniqueNames(IEnumerable<string> names)
    {
        Assert.That(names, Is.Unique.And.All.Not.Empty);
    }
}
