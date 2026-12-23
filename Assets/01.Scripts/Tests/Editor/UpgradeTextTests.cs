using System.Linq;
using NUnit.Framework;
using UnityEditor;

// upgrade에 보일 이득과 패널티 문구가 GDD의 수치와 맞는지 확인하는 테스트
public class UpgradeTextTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    private GameState _state;
    private UpgradeText _text;

    [SetUp]
    public void SetUp()
    {
        _state = new GameState(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        _text = new UpgradeText(_state);
    }

    [TestCase(UpgradeType.Planning, 3, "기획력 +54/시간", "돈 -0.03/초")]
    [TestCase(UpgradeType.CodingPractice, 2, "코딩력 +7.2/시간", "코드 -0.2/초")]
    [TestCase(UpgradeType.Cpu, 1, "빌드 시간 -15%", "돈 -0.02/초")]
    [TestCase(UpgradeType.Cpu, 2, "빌드 시간 -27.8%", "돈 -0.04/초")]
    [TestCase(UpgradeType.Ram, 1, "pane +1", "카페인 소모 +5%")]
    [TestCase(UpgradeType.Hdd, 2, "코드 2,000 > 4,000", "")]
    [TestCase(UpgradeType.MechanicalKeyboard, 0, "코딩력 1.5 > 1.75", "")]
    [TestCase(UpgradeType.CodeReview, 1, "기술 부채 -3.6/시간", "코드 -0.2/초")]
    [TestCase(UpgradeType.EngineLicense, 1, "돈 0/초", "기술 부채 +1.8/시간")]
    [TestCase(UpgradeType.SaleEvent, 2, "위시리스트 수익 +100%", "배포마다 평판 -2")]
    [TestCase(UpgradeType.ModelOptimization, 1, "AI 유지비 -10%", "할루시네이션 +1%p")]
    [TestCase(UpgradeType.QualityAssurance, 1, "경미 버그 -54/시간", "빌드 시간 +5%")]
    [TestCase(UpgradeType.ReleaseNotes, 2, "wontfix 팬 감소 -36%", "돈 -2/초")]
    [TestCase(UpgradeType.BugTriage, 1, "wontfix 보통까지", "보통당 팬 -5%")]
    [TestCase(UpgradeType.BugTriage, 2, "wontfix 치명까지", "치명당 팬 -15%")]
    public void GainAndPenalty_MatchGdd(UpgradeType type, int level, string gain, string penalty)
    {
        for (int i = 0; i < level; i++)
        {
            _state.AddUpgradeLevel(type);
        }

        Assert.That(_text.GetGain(Find(type)), Is.EqualTo(gain));
        Assert.That(_text.GetPenalty(Find(type)), Is.EqualTo(penalty));
    }

    [Test]
    public void Gain_BeforeBuying_ShowsFirstLevel()
    {
        Assert.That(_text.GetGain(Find(UpgradeType.Outsourcing)), Is.EqualTo("에셋 +3.6/시간"));
        Assert.That(_text.GetPenalty(Find(UpgradeType.Outsourcing)), Is.EqualTo("돈 -0.01/초"));
    }

    [Test]
    public void Gain_UsesCurrentMultipliers()
    {
        // 오픈 소스 기여자는 learn 배율, 굿즈 스토어는 √팬을 곱함
        _state.AddKnowledge(KnowledgeType.CodingSkill);
        _state.Add(ResourceType.Fans, 400d);
        Assert.That(_text.GetGain(Find(UpgradeType.OpenSource)), Is.EqualTo("코드 +1/초"));
        Assert.That(_text.GetGain(Find(UpgradeType.MerchandiseStore)), Is.EqualTo("돈 +0.4/초"));
    }

    [Test]
    public void OpenSource_ShowsBugPenaltyAfterQualityAssurance()
    {
        Assert.That(_text.GetPenalty(Find(UpgradeType.OpenSource)), Is.Empty);
        _state.AddKnowledge(KnowledgeType.QualityAssurance);
        Assert.That(_text.GetPenalty(Find(UpgradeType.OpenSource)), Is.EqualTo("버그 +1.8/시간"));
    }

    [Test]
    public void EveryUpgrade_HasNameAndGain()
    {
        foreach (UpgradeBalance upgrade in _state.Balance.Upgrades)
        {
            Assert.That(UpgradeText.GetName(upgrade.Type), Is.Not.Empty);
            Assert.That(_text.GetGain(upgrade), Is.Not.Empty);
            Assert.That(() => _text.GetPenalty(upgrade), Throws.Nothing);
        }
    }

    private UpgradeBalance Find(UpgradeType type)
    {
        return _state.Balance.Upgrades.First(upgrade => upgrade.Type == type);
    }
}
