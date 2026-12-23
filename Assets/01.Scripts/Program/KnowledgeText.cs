using System;
using System.Globalization;

// learn에서 보일 지식의 이름과 효과 설명(GDD 3.5, 8.3)
public static class KnowledgeText
{
    // 화면에 보일 이름을 돌려준다
    public static string GetName(KnowledgeType type)
    {
        return type switch
        {
            KnowledgeType.Terminal => "터미널 지식",
            KnowledgeType.CodingSkill => "코딩 능력",
            KnowledgeType.GameDesign => "게임 디자인",
            KnowledgeType.DataStructure => "자료구조",
            KnowledgeType.Algorithm => "알고리즘",
            KnowledgeType.DesignPattern => "디자인패턴",
            KnowledgeType.ComputerArchitecture => "컴퓨터 구조",
            KnowledgeType.OperatingSystem => "운영체제",
            KnowledgeType.Network => "네트워크",
            KnowledgeType.Marketing => "마케팅",
            KnowledgeType.QualityAssurance => "QA 지식",
            KnowledgeType.Git => "Git",
            KnowledgeType.MachineLearning => "머신러닝 지식",
            KnowledgeType.ArtificialIntelligence => "AI",
            KnowledgeType.DeepWork => "딥 워크",
            KnowledgeType.Graphics => "그래픽스",
            KnowledgeType.Refactoring => "리팩터링",
            KnowledgeType.CommunityManagement => "커뮤니티 운영",
            KnowledgeType.StoreListing => "스토어 입점",
            KnowledgeType.TestDrivenDevelopment => "테스트 주도 개발",
            KnowledgeType.ContinuousIntegration => "CI/CD",
            KnowledgeType.Database => "데이터베이스",
            KnowledgeType.DataAnalysis => "데이터 분석",
            KnowledgeType.ResearchAndDevelopment => "연구개발",
            KnowledgeType.GameEngine => "게임 엔진",
            KnowledgeType.IssueTracker => "이슈 트래커",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "이름이 없는 지식입니다."),
        };
    }

    // 배우면 얻는 효과를 밸런스 수치와 함께 돌려준다
    public static string GetEffect(KnowledgeBalance knowledge, BalanceData balance)
    {
        double effect = knowledge.Effect;
        return knowledge.Type switch
        {
            KnowledgeType.Terminal => Format("pane {0:0}개, upgrade RAM 해금", balance.BasePanes + effect),
            KnowledgeType.CodingSkill => Format("키당 코드 ×{0:0.##}", effect),
            KnowledgeType.GameDesign => "upgrade 기획·사내 스터디 해금",
            KnowledgeType.DataStructure => Format("빌드 필요 코드 -{0:0.##}%", (1d - effect) * 100d),
            KnowledgeType.Algorithm => Format("키당 코드 ×{0:0.##}", effect),
            KnowledgeType.DesignPattern => Format("아이디어의 품질 효과 {0:0.##}배", effect),
            KnowledgeType.ComputerArchitecture => "upgrade CPU 해금",
            KnowledgeType.OperatingSystem => "upgrade GPU(연산력) 해금",
            KnowledgeType.Network => Format("배포 판매액 +{0:0.##}%", (effect - 1d) * 100d),
            KnowledgeType.Marketing => "upgrade 홍보 해금",
            KnowledgeType.QualityAssurance => "debug, upgrade QA 해금",
            KnowledgeType.Git => "upgrade 오픈 소스 기여자 해금",
            KnowledgeType.MachineLearning => "learn AI 해금",
            KnowledgeType.ArtificialIntelligence => "ai, upgrade 모델 경량화 해금",
            KnowledgeType.DeepWork => "몰입 버프, upgrade 노이즈 캔슬링 헤드폰·1인 작업실 해금",
            KnowledgeType.Graphics => Format("에셋의 품질 효과 {0:0.##}배", effect),
            KnowledgeType.Refactoring =>
                Format("키당 코드 ×{0:0.##}, upgrade 모듈화·코드 리뷰·크런치 모드 해금, 기술 부채 시작", effect),
            KnowledgeType.CommunityManagement =>
                Format("팬 획득 ×{0:0.##}, upgrade 커뮤니티 매니저·굿즈 스토어 해금", effect),
            KnowledgeType.StoreListing => "upgrade 트레일러 제작·세일 이벤트 해금",
            KnowledgeType.TestDrivenDevelopment => "upgrade 테스트 자동화 해금",
            KnowledgeType.ContinuousIntegration => "upgrade 빌드 캐시 해금",
            KnowledgeType.Database => "upgrade 로그 수집 해금",
            KnowledgeType.DataAnalysis => "upgrade A/B 테스트 해금",
            KnowledgeType.ResearchAndDevelopment => "upgrade 연구소·특허·컴파일러 최적화 해금",
            KnowledgeType.GameEngine => "upgrade 엔진 개발·엔진 라이선스 해금",
            KnowledgeType.IssueTracker => "debug wontfix, upgrade 릴리스 노트·버그 분류 해금",
            _ => throw new ArgumentOutOfRangeException(nameof(knowledge), knowledge.Type, "효과 설명이 없는 지식입니다."),
        };
    }

    private static string Format(string format, double value)
    {
        return string.Format(CultureInfo.InvariantCulture, format, value);
    }
}
