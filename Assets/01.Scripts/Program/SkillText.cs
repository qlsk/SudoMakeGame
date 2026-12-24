using System;
using System.Globalization;

// upgrade의 상세 내용에 보일 스킬의 효과 문구를 만드는 클래스(효과 기준은 GDD 8.3)
public class SkillText
{
    // 지금 값과 다음 레벨 값 사이에 넣는 글자
    private const string Arrow = " > ";

    private readonly GameState _state;

    public SkillText(GameState state)
    {
        _state = state;
    }

    // 지금 값과 다음 레벨 값을 함께 보이는 효과 문구를 만든다(최대 레벨이면 지금 값만)
    public string GetEffect(SkillBalance skill)
    {
        // 배우면 켜지기만 하는 스킬은 값이 없음
        int level = _state.GetSkillLevel(skill.Type);
        string description = GetDescription(skill, level);
        if (skill.MaxLevel == 1 || (skill.Type == SkillType.QualityAssurance && level == 0))
        {
            return description;
        }

        string value = FormatValue(skill, level);
        return level >= skill.MaxLevel
            ? $"{description} {value}"
            : $"{description} {value}{Arrow}{FormatValue(skill, level + 1)}";
    }

    // 배운 뒤에 쓰는 단축키를 알려 준다(없으면 빈 문자열)
    public static string GetControls(SkillBalance skill)
    {
        return skill.Type == SkillType.Tmux ? PaneShortcuts.Current.Summary : string.Empty;
    }

    // 무엇이 좋아지는지 알려 주는 문구를 만든다
    private string GetDescription(SkillBalance skill, int level)
    {
        BalanceData balance = _state.Balance;
        return skill.Type switch
        {
            SkillType.BasicProgramming => "코드 획득량",
            SkillType.AdvancedProgramming => "코드 획득률",
            SkillType.Intuition => "코드 크리티컬 확률",
            SkillType.OpenSourceLibrary => "코드 크리티컬 데미지",
            SkillType.DeepWork => "몰입 최대 배율",
            SkillType.BuildScript => "빌드 획득량",
            SkillType.MultiPlatform => "배포하고 남는 패키지",
            SkillType.CompilerOptimization => "빌드 크리티컬 확률",
            SkillType.GoldMaster => "빌드 크리티컬 데미지",
            SkillType.Cpu => "빌드 시간",
            SkillType.StoreListing => "판매액",
            SkillType.Marketing => "팬 획득",
            SkillType.Tmux => "동시에 띄울 수 있는 pane",
            SkillType.Mouse => "클릭으로 pane 전환, 휠로 스크롤",
            SkillType.FileSystem => $"ls -a 사용, 키당 코드 {Multiplier(skill)}",
            SkillType.AutoCompletion => $"code에서 {balance.AutoCompletionKeys}타마다 보너스 키당 코드",
            SkillType.HotReload => "코드 크리티컬이 나면 빌드 시간",
            SkillType.QualityAssurance => $"debug 사용, pane +{balance.QualityAssurancePanes} (하나만 획득 가능), "
                + (level == 0 ? "고치면 코드를 받는 버그 발생" : "버그 보상"),
            SkillType.IssueTracker => "버그를 고치면 다음 버그의 fix 자동 실행",
            SkillType.Multitasking => "debug에서 고치던 버그를 code, build에서 친 키로도 수정",
            SkillType.Refactoring => $"버그를 고치고 {balance.RefactoringSeconds:0}초 동안 키당 코드",
            SkillType.AutoDebugging => "버그를 대신 고치는 타수",
            SkillType.ArtificialIntelligence => "코드를 대신 치는 자동 타수",
            SkillType.PairProgramming => $"몰입이 {balance.MaxFlow:0}이면 자동 타수",
            SkillType.Compression => $"unzip 사용, 키당 코드 {Multiplier(skill)}",
            SkillType.FlowBurst =>
                $"몰입 {balance.MaxFlow:0}에서 code {balance.FlowBurstKeys}타마다 크리티컬 확정",
            SkillType.Trance => "몰입 폭발 동안 키당 코드",
            SkillType.LiveStream => $"배포하고 {balance.LiveStreamSeconds:0}초 동안 키마다 얻은 팬의",
            SkillType.ContinuousIntegration => "빌드가 끝나면 같은 규모로 다시 시작",
            SkillType.RegularExpression => $"grep 사용, 키당 코드 {Multiplier(skill)}",
            _ => throw new ArgumentOutOfRangeException(nameof(skill), skill.Type, "효과 설명이 없는 스킬입니다."),
        };
    }

    // 스킬이 level일 때의 값을 만든다
    private string FormatValue(SkillBalance skill, int level)
    {
        double effect = skill.EffectPerLevel * level;
        BalanceData balance = _state.Balance;
        switch (skill.Type)
        {
            case SkillType.BasicProgramming:
                return Format("{0:0.##}", balance.BaseCodePerKey + effect);
            case SkillType.Intuition:
            case SkillType.CompilerOptimization:
            case SkillType.LiveStream:
            case SkillType.Multitasking:
            case SkillType.MultiPlatform:
                return Format("{0:0.##}%", effect * 100d);
            case SkillType.OpenSourceLibrary:
            case SkillType.GoldMaster:
                return Format("×{0:0.00}", balance.BaseCriticalDamage + effect);
            case SkillType.DeepWork:
                return Format("×{0:0.00}", 1d + balance.MaxFlowBonus + effect);
            case SkillType.Cpu:
                // 레벨마다 곱해서 줄어듦
                return Format("-{0:0}%", (1d - Math.Pow(1d - skill.EffectPerLevel, level)) * 100d);
            case SkillType.Tmux:
                return Format("{0:0}개", _state.GetPaneCapacity(level));
            case SkillType.AutoCompletion:
                return Format("×{0:0}", effect);
            case SkillType.HotReload:
                return Format("-{0:0.0}초", effect);
            case SkillType.QualityAssurance:
                // 1레벨은 debug만 열고 2레벨부터 늘어남
                return Format("×{0:0.00}", 1d + skill.EffectPerLevel * (level - 1));
            case SkillType.ArtificialIntelligence:
                return Format("{0:0}타/초", effect);
            case SkillType.AutoDebugging:
                return Format("{0:0.0}타/초", effect);
            case SkillType.FlowBurst:
                return Format("{0:0}초", effect);
            default:
                return Format("×{0:0.00}", 1d + effect);
        }
    }

    private static string Multiplier(SkillBalance skill)
    {
        return Format("×{0:0}", skill.EffectPerLevel);
    }

    private static string Format(string format, double value)
    {
        return string.Format(CultureInfo.InvariantCulture, format, value);
    }
}
