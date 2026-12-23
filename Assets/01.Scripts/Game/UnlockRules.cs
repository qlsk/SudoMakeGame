using System;

// 게임 상태로 프로그램과 재화가 해금되었는지 판단하는 클래스(조건은 GDD 3장, 4장)
public class UnlockRules
{
    private readonly GameState _state;

    // reboot는 첫 재부팅 조건을 채우면 나타나고, 한 번 재부팅한 뒤에는 항상 남음
    private bool IsRebootUnlocked =>
        _state.RebootCount > 0
        || _state.GetAmount(ResourceType.Fans) >= _state.Balance.RebootRequiredFans[0];

    public UnlockRules(GameState state)
    {
        _state = state;
    }

    // 프로그램이 루트에 나타나야 하는지 확인한다
    public bool IsProgramUnlocked(string name)
    {
        return name switch
        {
            ProgramNames.Code => _state.HasReadReadme,
            ProgramNames.Stats => _state.TotalCode > 0d || _state.RebootCount > 0,
            ProgramNames.Build => _state.TotalCode >= _state.Balance.BuildUnlockTotalCode,
            ProgramNames.Release => _state.BuildCount > 0,
            ProgramNames.Learn or ProgramNames.Upgrade => _state.ReleaseCount > 0,
            ProgramNames.Debug => _state.HasKnowledge(KnowledgeType.QualityAssurance),
            ProgramNames.Ai => _state.HasKnowledge(KnowledgeType.ArtificialIntelligence),
            ProgramNames.Reboot => IsRebootUnlocked,
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "해금 조건이 없는 프로그램입니다."),
        };
    }

    // 빌드에서 고를 수 있는 규모인지 확인한다
    public bool IsScaleUnlocked(GameScaleBalance scale)
    {
        return _state.GetAmount(ResourceType.Fans) >= scale.RequiredFans
            && (!scale.RequiresQualityAssurance || _state.HasKnowledge(KnowledgeType.QualityAssurance));
    }

    // 선행 지식을 모두 배워 learn에 보일 수 있는 지식인지 확인한다
    public bool IsKnowledgeUnlocked(KnowledgeBalance knowledge)
    {
        foreach (KnowledgeType prerequisite in knowledge.Prerequisites)
        {
            if (!_state.HasKnowledge(prerequisite))
            {
                return false;
            }
        }

        return true;
    }

    // upgrade에 보일 수 있는 업그레이드인지 확인한다
    public bool IsUpgradeUnlocked(UpgradeBalance upgrade)
    {
        return upgrade.UnlockCondition switch
        {
            UpgradeUnlockCondition.FirstRelease => _state.ReleaseCount > 0,
            UpgradeUnlockCondition.Caffeine => _state.IsCaffeineUnlocked,
            UpgradeUnlockCondition.Knowledge => _state.HasKnowledge(upgrade.UnlockKnowledge),
            _ => throw new ArgumentOutOfRangeException(
                nameof(upgrade), upgrade.UnlockCondition, "처리하지 않은 해금 조건입니다."),
        };
    }

    // 재화나 능력치를 화면에 보여 줘도 되는지 확인한다
    public bool IsResourceUnlocked(ResourceType type)
    {
        return type switch
        {
            ResourceType.Code or ResourceType.CodingPower => IsProgramUnlocked(ProgramNames.Code),
            ResourceType.Package or ResourceType.KnowHow or ResourceType.Reputation => _state.BuildCount > 0,
            ResourceType.Money or ResourceType.Fans or ResourceType.Asset => _state.ReleaseCount > 0,
            ResourceType.Idea or ResourceType.PlanningPower => _state.HasKnowledge(KnowledgeType.GameDesign),
            ResourceType.MarketingPower => _state.HasKnowledge(KnowledgeType.Marketing),
            ResourceType.Module or ResourceType.TechnicalDebt => _state.HasKnowledge(KnowledgeType.Refactoring),
            ResourceType.Wishlist => _state.HasKnowledge(KnowledgeType.StoreListing),
            ResourceType.TestCase => _state.HasKnowledge(KnowledgeType.TestDrivenDevelopment),
            ResourceType.PlayData => _state.HasKnowledge(KnowledgeType.Database),
            ResourceType.Research => _state.HasKnowledge(KnowledgeType.ResearchAndDevelopment),
            ResourceType.Engine => _state.HasKnowledge(KnowledgeType.GameEngine),
            ResourceType.Caffeine => _state.IsCaffeineUnlocked,
            ResourceType.PermissionFragment => IsRebootUnlocked,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "해금 조건이 없는 재화입니다."),
        };
    }
}
