using System;
using System.Collections.Generic;
using System.Globalization;

// upgrade에서 보일 이름, 이득, 패널티를 현재 게임 상태로 만드는 클래스(문구 기준은 GDD 3.6, 8.4)
public class UpgradeText
{
    private const double SecondsPerHour = 3600d;

    private readonly GameState _state;

    public UpgradeText(GameState state)
    {
        _state = state;
    }

    // 화면에 보일 이름을 돌려준다
    public static string GetName(UpgradeType type)
    {
        return type switch
        {
            UpgradeType.Planning => "기획",
            UpgradeType.Marketing => "홍보",
            UpgradeType.CodingPractice => "코딩 연습",
            UpgradeType.Outsourcing => "외주",
            UpgradeType.QualityAssurance => "QA",
            UpgradeType.OpenSource => "오픈 소스 기여자",
            UpgradeType.Cpu => "CPU",
            UpgradeType.Ram => "RAM",
            UpgradeType.Gpu => "GPU",
            UpgradeType.ErgonomicChair => "인체공학 의자",
            UpgradeType.ModelOptimization => "모델 경량화",
            UpgradeType.Hdd => "HDD",
            UpgradeType.Whiteboard => "화이트보드",
            UpgradeType.Nas => "NAS",
            UpgradeType.CloudStorage => "클라우드 스토리지",
            UpgradeType.MechanicalKeyboard => "기계식 키보드",
            UpgradeType.MeetingRoom => "회의실 확장",
            UpgradeType.AdChannel => "광고 채널",
            UpgradeType.StudyGroup => "사내 스터디",
            UpgradeType.PrivateStudio => "1인 작업실",
            UpgradeType.EspressoMachine => "에스프레소 머신",
            UpgradeType.NoiseCancelingHeadphones => "노이즈 캔슬링 헤드폰",
            UpgradeType.Modularization => "모듈화",
            UpgradeType.TestAutomation => "테스트 자동화",
            UpgradeType.CommunityManager => "커뮤니티 매니저",
            UpgradeType.MerchandiseStore => "굿즈 스토어",
            UpgradeType.TrailerProduction => "트레일러 제작",
            UpgradeType.SaleEvent => "세일 이벤트",
            UpgradeType.CodeReview => "코드 리뷰",
            UpgradeType.CrunchMode => "크런치 모드",
            UpgradeType.BuildCache => "빌드 캐시",
            UpgradeType.LogCollection => "로그 수집",
            UpgradeType.AbTest => "A/B 테스트",
            UpgradeType.ResearchLab => "연구소",
            UpgradeType.Patent => "특허",
            UpgradeType.CompilerOptimization => "컴파일러 최적화",
            UpgradeType.EngineDevelopment => "엔진 개발",
            UpgradeType.EngineLicense => "엔진 라이선스",
            UpgradeType.PackageRegistry => "사설 패키지 저장소",
            UpgradeType.FanForum => "팬 포럼",
            UpgradeType.PreorderPage => "사전 예약 페이지",
            UpgradeType.TestServer => "테스트 서버",
            UpgradeType.DataWarehouse => "데이터 웨어하우스",
            UpgradeType.ResearchWing => "연구동",
            UpgradeType.EngineRepository => "엔진 저장소",
            UpgradeType.ReleaseNotes => "릴리스 노트",
            UpgradeType.BugTriage => "버그 분류",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "이름이 없는 업그레이드입니다."),
        };
    }

    // 지금 레벨에서 얻는 이득을 돌려준다(아직 사지 않았으면 1레벨 기준, 한계치는 다음 레벨과 비교)
    public string GetGain(UpgradeBalance upgrade)
    {
        int level = GetShownLevel(upgrade.Type);
        double added = upgrade.EffectPerLevel * level;
        double reduced = 1d - Math.Pow(1d - upgrade.EffectPerLevel, level);
        return upgrade.Type switch
        {
            UpgradeType.StudyGroup => $"빌드 노하우 {FormatPercent(added)}",
            UpgradeType.PrivateStudio => $"몰입 최대 배율 {FormatSigned(added)}",
            UpgradeType.Cpu or UpgradeType.BuildCache => $"빌드 시간 {FormatPercent(-reduced)}",
            UpgradeType.Ram => $"pane {FormatSigned(added)}",
            UpgradeType.Gpu => $"연산력 {FormatSigned(added)}",
            UpgradeType.ErgonomicChair => $"카페인 소모 {FormatPercent(-reduced)}",
            UpgradeType.NoiseCancelingHeadphones => $"몰입 감소 속도 {FormatPercent(-reduced)}",
            UpgradeType.CommunityManager => $"오르는 평판 {FormatPercent(added)}",
            UpgradeType.SaleEvent => $"위시리스트 수익 {FormatPercent(added)}",
            UpgradeType.QualityAssurance => $"경미 버그 {FormatPerHour(-added)}",
            UpgradeType.CrunchMode => $"키당 코드 {FormatPercent(added)}",
            UpgradeType.AbTest or UpgradeType.Patent => $"배포 판매액 {FormatPercent(added)}",
            UpgradeType.CompilerOptimization => $"필요 코드 {FormatPercent(-reduced)}",
            UpgradeType.ModelOptimization => $"AI 유지비 {FormatPercent(-reduced)}",
            UpgradeType.ReleaseNotes => $"wontfix 팬 감소 {FormatPercent(-reduced)}",
            UpgradeType.BugTriage => $"wontfix {GetSeverityName(GetTriageSeverity(level))}까지",
            _ => GetProductionGain(upgrade.Type, level) ?? GetLimitGain(upgrade.Type),
        };
    }

    // 지금 레벨에서 붙는 패널티를 돌려준다(아직 사지 않았으면 1레벨 기준, 없으면 빈 글자)
    public string GetPenalty(UpgradeBalance upgrade)
    {
        int level = GetShownLevel(upgrade.Type);
        double penalty = upgrade.PenaltyPerLevel * level;
        return upgrade.Type switch
        {
            UpgradeType.StudyGroup or UpgradeType.QualityAssurance or UpgradeType.CompilerOptimization =>
                $"빌드 시간 {FormatPercent(penalty)}",
            UpgradeType.Ram => $"카페인 소모 {FormatPercent(penalty)}",
            UpgradeType.SaleEvent => $"배포마다 평판 {FormatSigned(-penalty)}",
            UpgradeType.CrunchMode => $"타이핑 부채 {FormatPercent(penalty)}",
            UpgradeType.BuildCache => $"빌드마다 부채 {FormatSigned(penalty)}",
            UpgradeType.ModelOptimization => $"할루시네이션 {FormatSigned(penalty * 100d)}%p",

            // 버그는 QA 지식을 배운 뒤부터 생김
            UpgradeType.OpenSource => _state.HasKnowledge(KnowledgeType.QualityAssurance)
                ? $"버그 {FormatPerHour(penalty)}"
                : string.Empty,
            UpgradeType.BugTriage => GetTriagePenalty(level),
            _ => GetProductionPenalty(upgrade.Type, level),
        };
    }

    // 버그 분류 레벨에서 wontfix를 쓸 수 있는 가장 높은 심각도를 구한다(1레벨 보통, 2레벨 치명)
    private static BugSeverity GetTriageSeverity(int level)
    {
        return level >= 2 ? BugSeverity.Critical : BugSeverity.Normal;
    }

    private static string GetSeverityName(BugSeverity severity)
    {
        return severity == BugSeverity.Critical ? "치명" : "보통";
    }

    // 새로 쓸 수 있는 심각도의 개당 팬 감소를 릴리스 노트까지 반영해 만든다
    private string GetTriagePenalty(int level)
    {
        BugSeverity severity = GetTriageSeverity(level);
        foreach (BugSeverityBalance bug in _state.Balance.BugSeverities)
        {
            if (bug.Severity == severity)
            {
                double penalty = bug.WontfixFanPenalty * _state.GetReductionMultiplier(UpgradeType.ReleaseNotes);
                return $"{GetSeverityName(severity)}당 팬 {FormatPercent(-penalty)}";
            }
        }

        return string.Empty;
    }

    // 이득과 패널티를 계산할 레벨을 구한다
    private int GetShownLevel(UpgradeType type)
    {
        return Math.Max(1, _state.GetUpgradeLevel(type));
    }

    // 초당 생산하는 업그레이드의 이득을 만든다(생산하지 않으면 null)
    private string GetProductionGain(UpgradeType type, int level)
    {
        ProductionBalance production = FindProduction(type);
        return production == null || production.OutputPerLevel == 0d
            ? null
            : FormatRate(production.Output, _state.GetProductionRate(production, level));
    }

    // 초당 재화가 줄어드는 패널티를 만든다(없으면 빈 글자)
    private string GetProductionPenalty(UpgradeType type, int level)
    {
        ProductionBalance production = FindProduction(type);
        return production == null || production.DrainPerLevel == 0d
            ? string.Empty
            : FormatRate(production.Drain, -production.DrainPerLevel * level);
    }

    // 한계치 업그레이드의 지금 한계치와 다음 레벨의 한계치를 만든다
    private string GetLimitGain(UpgradeType type)
    {
        foreach (ResourceBalance resource in _state.Balance.Resources)
        {
            // 올릴 수 없는 한계치는 업그레이드 칸을 쓰지 않으므로 다음 레벨과 값이 같음
            int level = _state.GetUpgradeLevel(type);
            double current = _state.GetLimitAtLevel(resource.Type, level);
            double next = _state.GetLimitAtLevel(resource.Type, level + 1);
            if (resource.LimitUpgrade == type && next > current)
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} {1:#,0.##} > {2:#,0.##}",
                    ResourceText.GetName(resource.Type),
                    current,
                    next);
            }
        }

        throw new ArgumentOutOfRangeException(nameof(type), type, "이득 설명이 없는 업그레이드입니다.");
    }

    private ProductionBalance FindProduction(UpgradeType type)
    {
        IReadOnlyList<ProductionBalance> productions = _state.Balance.Productions;
        foreach (ProductionBalance production in productions)
        {
            if (production.Upgrade == type)
            {
                return production;
            }
        }

        return null;
    }

    // 초당 증감량을 만든다(돈과 코드는 초당, 천천히 쌓이는 나머지는 시간당)
    private static string FormatRate(ResourceType type, double perSecond)
    {
        string rate = type is ResourceType.Money or ResourceType.Code
            ? string.Format(CultureInfo.InvariantCulture, "{0:+#,0.###;-#,0.###;0}/초", perSecond)
            : FormatPerHour(perSecond);
        return $"{ResourceText.GetName(type)} {rate}";
    }

    private static string FormatPerHour(double perSecond)
    {
        return $"{FormatSigned(perSecond * SecondsPerHour)}/시간";
    }

    private static string FormatPercent(double ratio)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0:+#,0.#;-#,0.#;0}%", ratio * 100d);
    }

    private static string FormatSigned(double value)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0:+#,0.##;-#,0.##;0}", value);
    }
}
