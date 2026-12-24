using NUnit.Framework;
using UnityEditor;

// 스킬의 효과 문구가 지금 값과 다음 값을 GDD의 수치대로 보이는지 확인하는 테스트
public class SkillTextTests
{
    private const string BalancePath = "Assets/11.Data/BalanceData.asset";

    [TestCase(SkillType.BasicProgramming, 0, "코드 획득량 1 > 3")]
    [TestCase(SkillType.Intuition, 1, "코드 크리티컬 확률 10% > 20%")]
    [TestCase(SkillType.OpenSourceLibrary, 0, "코드 크리티컬 데미지 ×2.00 > ×3.00")]
    [TestCase(SkillType.DeepWork, 4, "몰입 최대 배율 ×2.30 > ×2.50")]
    [TestCase(SkillType.BuildScript, 3, "빌드 획득량 ×2.20 > ×2.60")]
    [TestCase(SkillType.MultiPlatform, 1, "배포하고 남는 패키지 10% > 20%")]
    [TestCase(SkillType.Cpu, 1, "빌드 시간 -20% > -36%")]
    [TestCase(SkillType.Tmux, 0, "동시에 띄울 수 있는 pane 1개 > 2개")]
    [TestCase(SkillType.HotReload, 0, "코드 크리티컬이 나면 빌드 시간 -0.0초 > -0.1초")]
    [TestCase(SkillType.QualityAssurance, 0, "debug 사용, pane +1 (하나만 획득 가능), 고치면 코드를 받는 버그 발생")]
    [TestCase(SkillType.QualityAssurance, 1, "debug 사용, pane +1 (하나만 획득 가능), 버그 보상 ×1.00 > ×1.45")]
    [TestCase(SkillType.AutoDebugging, 0, "버그를 대신 고치는 타수 0.0타/초 > 0.2타/초")]
    [TestCase(SkillType.IssueTracker, 0, "버그를 고치면 다음 버그의 fix 자동 실행")]
    [TestCase(SkillType.Multitasking, 0, "debug에서 고치던 버그를 code, build에서 친 키로도 수정 0% > 10%")]
    [TestCase(SkillType.LiveStream, 0, "배포하고 30초 동안 키마다 얻은 팬의 0% > 0.2%")]
    [TestCase(SkillType.FileSystem, 0, "ls -a 사용, 키당 코드 ×5")]
    public void Effect_ShowsNowAndNext(SkillType type, int level, string expected)
    {
        AssertEffect(type, level, expected);
    }

    [TestCase(SkillType.Tmux, 3, "동시에 띄울 수 있는 pane 4개")]
    [TestCase(SkillType.BasicProgramming, 10, "코드 획득량 21")]
    [TestCase(SkillType.GoldMaster, 5, "빌드 크리티컬 데미지 ×7.00")]
    [TestCase(SkillType.QualityAssurance, 5, "debug 사용, pane +1 (하나만 획득 가능), 버그 보상 ×2.80")]
    public void Effect_ShowsOnlyNowAtMaxLevel(SkillType type, int level, string expected)
    {
        AssertEffect(type, level, expected);
    }

    [Test]
    public void TmuxEffect_CountsQaPane()
    {
        GameState state = new(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        state.RaiseSkill(SkillType.QualityAssurance);
        state.RaiseSkill(SkillType.Tmux);
        Assert.That(
            new SkillText(state).GetEffect(state.GetSkill(SkillType.Tmux)),
            Is.EqualTo("동시에 띄울 수 있는 pane 3개 > 4개"));
    }

    private static void AssertEffect(SkillType type, int level, string expected)
    {
        GameState state = new(AssetDatabase.LoadAssetAtPath<BalanceData>(BalancePath));
        state.RaiseSkill(type, level);
        Assert.That(new SkillText(state).GetEffect(state.GetSkill(type)), Is.EqualTo(expected));
    }
}
