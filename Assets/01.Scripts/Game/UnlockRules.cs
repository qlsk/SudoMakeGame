using System;

// 게임 상태로 프로그램, 규모, 스킬이 해금되었는지 판단하는 클래스(조건은 GDD 3장, 8장)
public class UnlockRules
{
    private readonly GameState _state;

    public UnlockRules(GameState state)
    {
        _state = state;
    }

    // 프로그램의 실행 파일이 나타나야 하는지 확인한다
    public bool IsProgramUnlocked(string name)
    {
        return name switch
        {
            ProgramNames.Option => true,
            ProgramNames.Code => _state.HasReadReadme && _state.HasReadGuide,
            ProgramNames.Stats => _state.TotalCode > 0d,
            ProgramNames.Build => _state.HasRunStats,
            ProgramNames.Release => _state.BuildCount > 0,
            ProgramNames.Upgrade => _state.ReleaseCount > 0,
            ProgramNames.Debug => _state.HasSkill(SkillType.QualityAssurance),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "해금 조건이 없는 프로그램입니다."),
        };
    }

    // 빌드에서 고를 수 있는 규모인지 확인한다
    public bool IsScaleUnlocked(GameScaleBalance scale)
    {
        return _state.GetAmount(ResourceType.Fans) >= scale.RequiredFans;
    }

    // 앞 스킬이 필요한 레벨에 닿아 열린 스킬인지 확인한다
    public bool IsSkillUnlocked(SkillBalance skill)
    {
        return !skill.HasPrerequisite || _state.GetSkillLevel(skill.Prerequisite) >= skill.RequiredLevel;
    }

    // upgrade의 트리에 보일 스킬인지 확인한다(앞 스킬을 1레벨이라도 배웠으면 잠겨 있어도 ???로 보임)
    public bool IsSkillVisible(SkillBalance skill)
    {
        return !skill.HasPrerequisite || _state.HasSkill(skill.Prerequisite);
    }

    // 재화를 화면에 보여 줘도 되는지 확인한다
    public bool IsResourceUnlocked(ResourceType type)
    {
        return type switch
        {
            ResourceType.Code => true,
            ResourceType.Package => _state.BuildCount > 0,
            _ => _state.ReleaseCount > 0,
        };
    }
}
