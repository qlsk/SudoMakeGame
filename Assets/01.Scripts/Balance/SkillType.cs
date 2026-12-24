// upgrade의 스킬트리에서 배우는 스킬의 종류
// 에셋에 숫자로 저장되므로 이미 쓴 값은 바꾸지 않는다
public enum SkillType
{
    BasicProgramming = 0, // 기초 프로그래밍
    AdvancedProgramming = 1, // 심화 프로그래밍
    Intuition = 2, // 직감(코드 크리티컬 확률)
    OpenSourceLibrary = 3, // 오픈 소스 라이브러리(코드 크리티컬 데미지)
    DeepWork = 4, // 딥 워크(몰입 최대 배율)
    BuildScript = 5, // 빌드 스크립트(빌드 획득량)
    MultiPlatform = 6, // 멀티 플랫폼(배포하고 남는 패키지)
    CompilerOptimization = 7, // 컴파일러 최적화(빌드 크리티컬 확률)
    GoldMaster = 8, // 골드 마스터(빌드 크리티컬 데미지)
    Cpu = 9, // CPU(빌드 시간)
    StoreListing = 10, // 스토어 입점(판매액)
    Marketing = 11, // 마케팅(팬 획득)
    Tmux = 12, // tmux(pane 수)
    Mouse = 13, // 마우스(클릭으로 활성 pane 전환, 휠로 스크롤)
    FileSystem = 14, // 이정표 파일 시스템(ls -a)
    AutoCompletion = 15, // 자동 완성
    HotReload = 16, // 핫 리로드
    QualityAssurance = 17, // QA(debug, 버그)
    Refactoring = 18, // 리팩터링
    ArtificialIntelligence = 19, // AI(자동 타이핑)
    PairProgramming = 20, // 페어 프로그래밍
    Compression = 21, // 이정표 압축(unzip)
    FlowBurst = 22, // 몰입 폭발
    Trance = 23, // 무아지경
    LiveStream = 24, // 라이브 방송
    ContinuousIntegration = 25, // CI
    RegularExpression = 26, // 이정표 정규표현식(grep)
    AutoDebugging = 27, // 자동 디버깅(버그 자동 수정)
    IssueTracker = 28, // 이슈 트래커(다음 버그의 fix 자동 실행)
    Multitasking = 29, // 멀티태스킹(code, build에서 친 키로도 버그 수정)
}
