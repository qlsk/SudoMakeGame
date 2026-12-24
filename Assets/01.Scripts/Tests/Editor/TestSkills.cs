// 테스트에서 비용과 해금 조건 없이 스킬 레벨을 맞추는 클래스
public static class TestSkills
{
    // 스킬을 level까지 올린다
    public static void RaiseSkill(this GameState state, SkillType type, int level = 1)
    {
        while (state.GetSkillLevel(type) < level)
        {
            state.AddSkillLevel(type);
        }
    }
}
