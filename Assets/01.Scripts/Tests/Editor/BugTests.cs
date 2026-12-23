using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

// 버그가 GDD의 조건과 비율대로 생기고 자동으로 고쳐지는지 확인하는 테스트
public class BugTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;

    [SetUp]
    public void SetUp()
    {
        // 결과가 매번 같도록 난수를 고정
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath), new Random(1));
    }

    [Test]
    public void Typing_MakesBugsOnlyAfterQualityAssurance()
    {
        Type(2000);
        Assert.That(_state.Bugs.Items, Is.Empty);

        // 키당 2%이므로 2,000타면 40개 근처
        _state.AddKnowledge(KnowledgeType.QualityAssurance);
        Type(2000);
        Assert.That(_state.Bugs.Items.Count, Is.InRange(20, 65));
        Assert.That(_state.Bugs.Items.Select(bug => bug.Id), Is.Ordered.And.Unique);
    }

    [Test]
    public void Create_StopsAtMaxBugs()
    {
        for (int i = 0; i < 100; i++)
        {
            Assert.That(_state.Bugs.Create(false), Is.Not.Null);
        }

        Assert.That(_state.Bugs.Create(false), Is.Null);
        Assert.That(_state.Bugs.Items.Count, Is.EqualTo(100));
    }

    [Test]
    public void Create_FollowsSeverityAndHiddenFileRatio()
    {
        const int count = 10000;
        int minor = 0;
        int normal = 0;
        int hidden = 0;
        for (int i = 0; i < count; i++)
        {
            Bug bug = _state.Bugs.Create(false);
            minor += bug.Severity == BugSeverity.Minor ? 1 : 0;
            normal += bug.Severity == BugSeverity.Normal ? 1 : 0;
            hidden += bug.Location.StartsWith("sudomakegame.c:") ? 1 : 0;
            _state.Bugs.Remove(bug, BugState.Fixed);
        }

        Assert.That((double)minor / count, Is.EqualTo(0.7d).Within(0.03d));
        Assert.That((double)normal / count, Is.EqualTo(0.25d).Within(0.03d));
        Assert.That((double)hidden / count, Is.EqualTo(0.02d).Within(0.01d));
    }

    private void Type(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _state.WriteCode();
        }
    }
}
